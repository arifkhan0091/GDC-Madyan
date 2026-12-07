using System.Diagnostics;
using System.Security.Claims;
using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Controllers;

public record DepartmentPublicStats(int CourseCount, int ActiveTeacherCount, int ActiveStudentCount);
public record PublicStatItem(string Label, int Count, string Icon);

public class SiteVm
{
    public WebsitePage? Page { get; set; }
    public List<WebsiteSection> Sections { get; set; } = new();
    public List<Department> Departments { get; set; } = new();
    public Dictionary<int, DepartmentPublicStats> DepartmentStats { get; set; } = new();
    public int? SelectedDepartmentId { get; set; }
    public List<Course> Courses { get; set; } = new();
    public List<Course> FeaturedCourses { get; set; } = new();
    public string AcademicCatalogBadge { get; set; } = "Live Academic Catalog";
    public string AcademicCatalogTitle { get; set; } = "Our Academic Programs";
    public List<AcademicSession> AcademicSessions { get; set; } = new();
    public int? SelectedCourseId { get; set; }
    public List<Teacher> Teachers { get; set; } = new();
    public Dictionary<int, HashSet<int>> TeacherDepartmentIds { get; set; } = new();
    public Dictionary<int, List<string>> TeacherDepartmentNames { get; set; } = new();
    public List<Notice> Notices { get; set; } = new();
    public List<Event> Events { get; set; } = new();
    public List<MediaFile> Gallery { get; set; } = new();
    public Dictionary<string, string> Tokens { get; set; } = new();
    public List<PublicStatItem> PublicStats { get; set; } = new();
    public bool AdmissionsOpen { get; set; } = true;
    public string? CurrentSessionName { get; set; }
    public string AdmissionAnnouncementText { get; set; } = "Admissions Open 2026-2028";
    public bool ShowSessionSuffixOnBanner { get; set; } = false;
    public Admission? Application { get; set; }
    public PublicAdmissionInputVm? AdmissionInput { get; set; }
    public List<AdmissionSessionCycle> AdmissionSessionCycles { get; set; } = new();
    public List<AdmissionCategory> AdmissionCategories { get; set; } = new();
    public List<DepartmentProgramSeatSummaryVm> SeatSummaries { get; set; } = new();
    public HashSet<int> OpenAdmissionDepartmentIds { get; set; } = new();
}

public class HomeController : Controller
{
    private readonly AppDbContext _db;
    public HomeController(AppDbContext db) { _db = db; }

    public static async Task<SiteVm> BuildAsync(AppDbContext db, WebsitePage? page, int? selectedDepartmentId = null, int? selectedCourseId = null)
    {
        var vm = new SiteVm { Page = page, SelectedDepartmentId = selectedDepartmentId, SelectedCourseId = selectedCourseId };
        var pid = page?.Id;
        vm.Sections = await db.WebsiteSections.AsNoTracking().Where(s => s.IsEnabled && s.WebsitePageId == pid).OrderBy(s => s.SortOrder).ThenBy(s => s.Id).ToListAsync();
        vm.Departments = await db.Departments.AsNoTracking().Include(d => d.HodTeacher).Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync();
        vm.Courses = await db.Courses.AsNoTracking().Include(c => c.Department).Where(c => c.IsActive && c.Department != null && c.Department.IsActive).OrderBy(c => c.Department!.Name).ThenBy(c => c.Name).ToListAsync();
        var today = DateOnly.FromDateTime(DateTime.Today);
        vm.Notices = await db.Notices.AsNoTracking()
            .Where(n => n.IsPublished && n.PublishedOn <= today && (n.ExpiresOn == null || n.ExpiresOn >= today)
                && n.Audience == Audience.Everyone && n.DepartmentId == null
                && (n.CreatedByName == null || (!n.CreatedByName.EndsWith("(Teacher)") && !n.CreatedByName.EndsWith("(HOD)"))))
            .OrderByDescending(n => n.PublishedOn).ThenByDescending(n => n.Id).Take(page == null ? 6 : 50).ToListAsync();
        vm.Events = await db.Events.AsNoTracking().Where(e => e.IsPublished && (e.EndDate ?? e.StartDate) >= today).OrderBy(e => e.StartDate).Take(page == null ? 4 : 50).ToListAsync();
        vm.Gallery = await db.MediaFiles.AsNoTracking().Where(m => m.ShowInGallery).OrderByDescending(m => m.Id).Take(page == null ? 8 : 60).ToListAsync();
        vm.Teachers = await db.Teachers.AsNoTracking().Include(t => t.Department).Where(t => t.Status == PersonStatus.Active && t.ShowInGallery).OrderBy(t => t.FullName).ToListAsync();
        vm.TeacherDepartmentIds = await TeacherDepartmentHelper.BuildAllTeacherDepartmentsMapAsync(db);
        var deptNameLookup = vm.Departments.ToDictionary(d => d.Id, d => d.Name);
        foreach (var kv in vm.TeacherDepartmentIds)
        {
            vm.TeacherDepartmentNames[kv.Key] = kv.Value
                .Where(id => deptNameLookup.ContainsKey(id))
                .Select(id => deptNameLookup[id])
                .OrderBy(n => n)
                .ToList();
        }
        var activeStudents = await db.Students.CountAsync(s => s.Status == PersonStatus.Active);
        var activeTeachers = await db.Teachers.CountAsync(t => t.Status == PersonStatus.Active);
        var activeDepts = vm.Departments.Count;
        var activeCourses = vm.Courses.Count;

        var courseCounts = await db.Courses.AsNoTracking().GroupBy(c => c.DepartmentId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        var activeTeacherIds = (await db.Teachers.AsNoTracking().Where(t => t.Status == PersonStatus.Active).Select(t => t.Id).ToListAsync()).ToHashSet();
        var studentCounts = await db.Students.AsNoTracking().Where(s => s.Status == PersonStatus.Active).GroupBy(s => s.DepartmentId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        foreach (var d in vm.Departments)
        {
            var deptTeacherCount = vm.TeacherDepartmentIds.Count(kv => activeTeacherIds.Contains(kv.Key) && kv.Value.Contains(d.Id));
            vm.DepartmentStats[d.Id] = new DepartmentPublicStats(
                courseCounts.GetValueOrDefault(d.Id),
                deptTeacherCount,
                studentCounts.GetValueOrDefault(d.Id));
        }

        var pubSettings = await db.WebsiteSettings.AsNoTracking()
            .Where(s => s.Group == "PublicAdmissions")
            .ToDictionaryAsync(s => s.Key, s => s.Value ?? "");
        bool IsOn(string key) => !pubSettings.TryGetValue(key, out var val) || string.Equals(val, "true", StringComparison.OrdinalIgnoreCase);

        vm.CurrentSessionName = await db.AcademicSessions.AsNoTracking()
            .Where(s => s.IsCurrent)
            .OrderByDescending(s => s.StartDate)
            .Select(s => s.Name)
            .FirstOrDefaultAsync();
        vm.AdmissionsOpen = IsOn("AdmissionsOpen");
        vm.ShowSessionSuffixOnBanner = pubSettings.TryGetValue("ShowSessionSuffixOnBanner", out var suf) && string.Equals(suf, "true", StringComparison.OrdinalIgnoreCase);
        vm.AdmissionAnnouncementText = !vm.AdmissionsOpen
            ? "Admissions Closed"
            : (pubSettings.TryGetValue("AdmissionAnnouncementText", out var ann) && !string.IsNullOrWhiteSpace(ann)
                ? ann
                : $"Admissions Open {(string.IsNullOrEmpty(vm.CurrentSessionName) ? DateTime.Today.Year.ToString() : vm.CurrentSessionName)}");

        vm.AcademicCatalogBadge = pubSettings.TryGetValue("AcademicCatalogBadge", out var acBadge) && !string.IsNullOrWhiteSpace(acBadge)
            ? acBadge
            : "Live Academic Catalog";
        vm.AcademicCatalogTitle = pubSettings.TryGetValue("AcademicCatalogTitle", out var acTitle) && !string.IsNullOrWhiteSpace(acTitle)
            ? acTitle
            : "Our Academic Programs";
        vm.FeaturedCourses = vm.Courses
            .Where(c => c.IsActive)
            .OrderBy(c => c.HomepageOrder)
            .ThenBy(c => c.Name)
            .Take(4)
            .ToList();

        if (IsOn("ShowStatStudents")) vm.PublicStats.Add(new PublicStatItem("Active Students", activeStudents, "bi-mortarboard-fill"));
        if (IsOn("ShowStatTeachers")) vm.PublicStats.Add(new PublicStatItem("Faculty Members", activeTeachers, "bi-person-workspace"));
        if (IsOn("ShowStatDepartments")) vm.PublicStats.Add(new PublicStatItem("Departments", activeDepts, "bi-buildings-fill"));
        if (IsOn("ShowStatPrograms")) vm.PublicStats.Add(new PublicStatItem("Academic Programs", activeCourses, "bi-journal-bookmark-fill"));

        vm.Tokens = new()
        {
            ["{students}"] = activeStudents.ToString(),
            ["{teachers}"] = activeTeachers.ToString(),
            ["{departments}"] = activeDepts.ToString(),
            ["{courses}"] = activeCourses.ToString()
        };
        if (page != null)
        {
            switch (page.PageType)
            {
                case PageType.Programs: vm.Courses = vm.Courses.OrderBy(c => c.Name).ToList(); break;
                case PageType.Faculty: vm.Teachers = await db.Teachers.AsNoTracking().Include(t => t.Department).Where(t => t.Status == PersonStatus.Active).OrderBy(t => t.FullName).ToListAsync(); break;
                case PageType.Gallery:
                    if (selectedDepartmentId is int departmentId && departmentId > 0)
                    {
                        vm.Teachers = vm.Teachers
                            .Where(t => t.DepartmentId == departmentId || (vm.TeacherDepartmentIds.TryGetValue(t.Id, out var dset) && dset.Contains(departmentId)))
                            .DistinctBy(t => t.Id)
                            .ToList();
                    }
                    break;
                case PageType.Admission:
                    vm.AcademicSessions = await db.AcademicSessions.AsNoTracking().Where(s => s.IsActive).OrderByDescending(s => s.IsCurrent).ThenByDescending(s => s.StartDate).ToListAsync();
                    vm.AdmissionSessionCycles = await db.AdmissionSessionCycles.AsNoTracking()
                        .Where(c => c.Status == AdmissionSessionStatus.Open && c.IsApplicationsOpen)
                        .OrderByDescending(c => c.Id)
                        .ToListAsync();
                    if (vm.AdmissionSessionCycles.Count == 0)
                        vm.AdmissionSessionCycles = await db.AdmissionSessionCycles.AsNoTracking().OrderByDescending(c => c.Id).Take(3).ToListAsync();
                    vm.AdmissionCategories = await db.AdmissionCategories.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.DisplayOrder).ToListAsync();
                    var defaultCycleId = vm.AdmissionSessionCycles.FirstOrDefault()?.Id;
                    var seatSvc = new AdmissionSeatService(db);
                    vm.SeatSummaries = await seatSvc.GetSeatSummariesAsync(defaultCycleId, onlyOpenPrograms: true);
                    vm.OpenAdmissionDepartmentIds = vm.SeatSummaries
                        .Where(s => s.IsEnabledForAdmission)
                        .Select(s => s.DepartmentId)
                        .ToHashSet();
                    vm.Application = new Admission();
                    var requestedCourse = selectedCourseId.HasValue
                        ? vm.Courses.FirstOrDefault(c => c.Id == selectedCourseId.Value && c.IsAdmissionOpen && (c.Department?.IsAdmissionOpen ?? false))
                        : null;
                    var resolvedDeptId = selectedDepartmentId
                        ?? requestedCourse?.DepartmentId ?? 0;
                    vm.AdmissionInput = new PublicAdmissionInputVm
                    {
                        DepartmentId = resolvedDeptId,
                        CourseId = requestedCourse?.Id,
                        SelectedCourseIds = requestedCourse != null ? new List<int> { requestedCourse.Id } : new List<int>(),
                        AdmissionSessionCycleId = defaultCycleId,
                        AdmissionCategoryId = vm.AdmissionCategories.FirstOrDefault(c => c.Code == "OPEN")?.Id ?? vm.AdmissionCategories.FirstOrDefault()?.Id,
                        AcademicSessionId = vm.AdmissionSessionCycles.FirstOrDefault()?.AcademicSessionId
                                         ?? vm.AcademicSessions.FirstOrDefault(s => s.IsCurrent)?.Id
                                         ?? vm.AcademicSessions.FirstOrDefault()?.Id
                    };
                    break;
            }
        }
        return vm;
    }

    public async Task<IActionResult> Index() => View(await BuildAsync(_db, null));

    [HttpGet("Home/Contact")]
    public async Task<IActionResult> Contact()
    {
        var page = await _db.WebsitePages.AsNoTracking().FirstOrDefaultAsync(p => (p.Slug == "contact" || p.PageType == PageType.Contact) && p.IsPublished);
        if (page == null)
        {
            page = new WebsitePage { Title = "Contact & Location", Slug = "contact", PageType = PageType.Contact, IsPublished = true };
        }
        return View("~/Views/Site/Page.cshtml", await BuildAsync(_db, page));
    }

    [Route("Home/Error")]
    public IActionResult Error() => View(new ErrorVm { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });

    [Route("Home/StatusCode")]
    public IActionResult StatusCodePage(int code)
    {
        Response.StatusCode = code;
        return View("StatusCode", code);
    }
}

public class ErrorVm { public string? RequestId { get; set; } }

public class SiteController : Controller
{
    private readonly AppDbContext _db;
    private readonly AdmissionService _admissions;
    public SiteController(AppDbContext db, AdmissionService admissions) { _db = db; _admissions = admissions; }

    public async Task<IActionResult> Page(string slug)
    {
        var page = await _db.WebsitePages.AsNoTracking().FirstOrDefaultAsync(p => p.Slug == slug && p.IsPublished);
        if (page == null) return NotFound();
        int? departmentId = int.TryParse(Request.Query["departmentId"], out var parsedDepartmentId) ? parsedDepartmentId : null;
        int? courseId = int.TryParse(Request.Query["courseId"], out var parsedCourseId) ? parsedCourseId : null;
        return View("Page", await HomeController.BuildAsync(_db, page, departmentId, courseId));
    }

    [HttpPost]
    public async Task<IActionResult> Apply(PublicAdmissionInputVm model, string? website)
    {
        if (!string.IsNullOrEmpty(website)) return RedirectToAction("Index", "Home"); // honeypot
        var page = await _db.WebsitePages.AsNoTracking().FirstOrDefaultAsync(p => p.PageType == PageType.Admission && p.IsPublished);
        if (page == null) return NotFound();
        if (!ModelState.IsValid)
        {
            var vm = await HomeController.BuildAsync(_db, page, selectedDepartmentId: model.DepartmentId, selectedCourseId: model.CourseId);
            vm.AdmissionInput = model;
            return View("Page", vm);
        }
        var res = await _admissions.SubmitApplicationAsync(model, model.ApplicantName, "Applicant");
        if (!res.Ok || res.Admission == null)
        {
            ModelState.AddModelError("", res.Error ?? "Application submission failed.");
            var vm = await HomeController.BuildAsync(_db, page, selectedDepartmentId: model.DepartmentId, selectedCourseId: model.CourseId);
            vm.AdmissionInput = model;
            return View("Page", vm);
        }
        return RedirectToAction("Confirmation", "Admissions", new { appNo = res.Admission.ApplicationNo, token = res.Admission.TrackingToken });
    }

    [HttpPost]
    public async Task<IActionResult> Contact(string name, string email, string? phone, string message, string? website, string? subject = null)
    {
        if (!string.IsNullOrEmpty(website)) return RedirectToAction("Index", "Home");
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(message) || string.IsNullOrWhiteSpace(email))
        { TempData["Error"] = "Name, email and message are required."; return Redirect(Request.Headers.Referer.ToString() is { Length: > 0 } r ? r : "/"); }
        var contactMsg = new ContactMessage
        {
            Name = name.Trim(),
            Email = email.Trim(),
            Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim(),
            Subject = !string.IsNullOrWhiteSpace(subject) ? subject.Trim() : $"Website Inquiry from {name.Trim()}",
            Message = message.Trim(),
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        };
        _db.ContactMessages.Add(contactMsg);
        await _db.SaveChangesAsync();

        _db.Notifications.Add(new Notification
        {
            Role = Roles.Admin,
            Category = "Contact",
            Title = $"Contact message from {contactMsg.Name}",
            Message = $"{contactMsg.Message}\nEmail: {contactMsg.Email}  Phone: {contactMsg.Phone ?? "-"}\nSubject: {contactMsg.Subject}".Truncate(1000),
            Url = $"/Admin/ContactMessages/Details/{contactMsg.Id}"
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = "Thank you! Your official inquiry has been submitted successfully to the College Administration.";
        return Redirect(Request.Headers.Referer.ToString() is { Length: > 0 } r2 ? r2 : "/");
    }
}

public static class StringExt
{
    public static string Truncate(this string s, int n) => s.Length <= n ? s : s[..n];
}

public class LoginVm
{
    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Email or phone number is required.")]
    [System.ComponentModel.DataAnnotations.Display(Name = "Email or Phone Number")]
    public string UserName { get; set; } = "";
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.DataType(System.ComponentModel.DataAnnotations.DataType.Password)] public string Password { get; set; } = "";
    public bool RememberMe { get; set; }
    public string? ReturnUrl { get; set; }
}

public class ActivateAccountVm
{
    [System.ComponentModel.DataAnnotations.Required]
    public string Token { get; set; } = "";
    public string? ApplicationNo { get; set; }
    public string? ApplicantName { get; set; }
    public string? Email { get; set; }
    public string? ProgramName { get; set; }

    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Password is required.")]
    [System.ComponentModel.DataAnnotations.DataType(System.ComponentModel.DataAnnotations.DataType.Password)]
    [System.ComponentModel.DataAnnotations.StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters long.")]
    public string Password { get; set; } = "";

    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Please confirm your password.")]
    [System.ComponentModel.DataAnnotations.DataType(System.ComponentModel.DataAnnotations.DataType.Password)]
    [System.ComponentModel.DataAnnotations.Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; set; } = "";
}
public class ChangePasswordVm
{
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.DataType(System.ComponentModel.DataAnnotations.DataType.Password)] public string CurrentPassword { get; set; } = "";
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.DataType(System.ComponentModel.DataAnnotations.DataType.Password), System.ComponentModel.DataAnnotations.StringLength(100, MinimumLength = 8)] public string NewPassword { get; set; } = "";
    [System.ComponentModel.DataAnnotations.Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")] [System.ComponentModel.DataAnnotations.DataType(System.ComponentModel.DataAnnotations.DataType.Password)] public string ConfirmPassword { get; set; } = "";
}

public class RegisterVm
{
    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Please select the role you want to sign up for.")]
    public string Role { get; set; } = Roles.Student; // Student, Teacher, HOD, Accountant

    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Full name is required."), System.ComponentModel.DataAnnotations.StringLength(120)]
    public string FullName { get; set; } = "";

    [System.ComponentModel.DataAnnotations.StringLength(120)]
    public string? FatherName { get; set; }

    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Email is required."), System.ComponentModel.DataAnnotations.EmailAddress, System.ComponentModel.DataAnnotations.StringLength(120)]
    public string Email { get; set; } = "";

    [System.ComponentModel.DataAnnotations.StringLength(60)]
    public string? UserName { get; set; }

    [System.ComponentModel.DataAnnotations.StringLength(30)]
    public string? Phone { get; set; }

    public Gender Gender { get; set; } = Gender.Male;

    public int? DepartmentId { get; set; }

    public int? CourseId { get; set; }

    [System.ComponentModel.DataAnnotations.StringLength(80)]
    public string? Designation { get; set; }

    [System.ComponentModel.DataAnnotations.StringLength(200)]
    public string? Qualification { get; set; }

    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Password is required."), System.ComponentModel.DataAnnotations.DataType(System.ComponentModel.DataAnnotations.DataType.Password), System.ComponentModel.DataAnnotations.StringLength(100, MinimumLength = 8)]
    public string Password { get; set; } = "";

    [System.ComponentModel.DataAnnotations.Compare(nameof(Password), ErrorMessage = "Passwords do not match."), System.ComponentModel.DataAnnotations.DataType(System.ComponentModel.DataAnnotations.DataType.Password)]
    public string ConfirmPassword { get; set; } = "";
}

public class AccountController : Controller
{
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly UserManager<ApplicationUser> _users;
    private readonly AppDbContext _db;
    private readonly AuditService _audit;
    private readonly NumberService _nums;
    private readonly EmailService _email;
    private readonly WhatsAppService _whatsapp;
    private readonly SiteService _site;
    public AccountController(SignInManager<ApplicationUser> s, UserManager<ApplicationUser> u, AppDbContext db, AuditService a, NumberService nums, EmailService email, WhatsAppService whatsapp, SiteService site)
    {
        _signIn = s; _users = u; _db = db; _audit = a; _nums = nums; _email = email; _whatsapp = whatsapp; _site = site;
    }

    public static string DashboardArea(IEnumerable<string> roles)
    {
        var r = roles.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (r.Contains(Roles.Admin)) return "Admin";
        if (r.Contains(Roles.Accountant)) return "Accountant";
        if (r.Contains(Roles.HOD)) return "HOD";
        if (r.Contains(Roles.Teacher)) return "Teacher";
        if (r.Contains(Roles.Student)) return "Student";
        return "";
    }

    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            await _signIn.SignOutAsync();
        return View(new LoginVm { ReturnUrl = returnUrl });
    }

    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> Login(LoginVm vm)
    {
        if (!ModelState.IsValid) return View(vm);
        if (User.Identity?.IsAuthenticated == true)
            await _signIn.SignOutAsync();
        var input = vm.UserName.Trim();
        ApplicationUser? user = null;

        // 1. Email lookup (normalized lowercase)
        if (input.Contains('@'))
        {
            var normEmail = input.ToLowerInvariant();
            user = await _users.FindByEmailAsync(normEmail);
        }
        else
        {
            // 2. Phone lookup (normalized digits)
            var digitsOnly = new string(input.Where(char.IsDigit).ToArray());
            if (digitsOnly.Length >= 7)
            {
                var localPhone = digitsOnly.StartsWith("92") ? "0" + digitsOnly[2..] : (digitsOnly.StartsWith("0") ? digitsOnly : "0" + digitsOnly);
                var e164Phone = digitsOnly.StartsWith("92") ? "+" + digitsOnly : (digitsOnly.StartsWith("0") ? "+92" + digitsOnly[1..] : "+92" + digitsOnly);

                user = await _users.Users.FirstOrDefaultAsync(u => u.PhoneNumber == localPhone || u.PhoneNumber == e164Phone || u.PhoneNumber == digitsOnly);
                if (user == null)
                {
                    var stuUserId = await _db.Students
                        .Where(s => s.UserId != null && (s.Phone == localPhone || s.Phone == e164Phone || s.Phone == digitsOnly))
                        .Select(s => s.UserId)
                        .FirstOrDefaultAsync();
                    if (stuUserId != null) user = await _users.FindByIdAsync(stuUserId);
                }
                if (user == null)
                {
                    var tchUserId = await _db.Teachers
                        .Where(t => t.UserId != null && (t.Phone == localPhone || t.Phone == e164Phone || t.Phone == digitsOnly))
                        .Select(t => t.UserId)
                        .FirstOrDefaultAsync();
                    if (tchUserId != null) user = await _users.FindByIdAsync(tchUserId);
                }
            }
        }

        // 3. Roll Number or Registration Number Login (Available for already enrolled students up to this month)
        if (user == null)
        {
            var trimmedInput = input.Trim();
            var student = await _db.Students.Include(s => s.User).FirstOrDefaultAsync(s => !s.IsDeleted && (s.RollNo == trimmedInput || s.RegistrationNo == trimmedInput));
            if (student != null)
            {
                // Already enrolled students (enrolled up to November 2026 or legacy) can log in via RollNo or RegNo.
                // New enrolled students added from this month forward must log in using their registered Email or Phone number.
                bool isAlreadyEnrolled = student.IsLegacyStudent 
                    || student.AdmissionDate < new DateOnly(2026, 12, 1) 
                    || student.CreatedAt < new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

                if (isAlreadyEnrolled)
                {
                    user = student.User ?? (student.UserId != null ? await _users.FindByIdAsync(student.UserId) : null);
                    if (user == null && !string.IsNullOrEmpty(student.Email))
                    {
                        user = await _users.FindByEmailAsync(student.Email);
                        if (user != null && student.UserId == null)
                        {
                            student.UserId = user.Id;
                            await _db.SaveChangesAsync();
                        }
                    }
                }
                else
                {
                    ModelState.AddModelError("", "Newly enrolled students must sign in using their registered Email address or Phone number.");
                    return View(vm);
                }
            }
        }

        // 4. Staff and System Administrator Username Login Fallback
        if (user == null)
        {
            var candidateUser = await _users.FindByNameAsync(input);
            if (candidateUser != null)
            {
                user = candidateUser;
            }
        }

        if (user == null)
        {
            await _audit.LogAsync("LoginFailed", "Account", $"User identifier '{input}' not found", input);
            ModelState.AddModelError("", "Invalid email/phone or password.");
            return View(vm);
        }

        // Auto-synchronize status for active students/teachers to prevent erroneous deactivation blocks
        var linkedStudent = await _db.Students.FirstOrDefaultAsync(s => s.UserId == user.Id && !s.IsDeleted);
        if (linkedStudent != null)
        {
            if (linkedStudent.Status == PersonStatus.Active)
            {
                if (!user.IsActive || !user.IsApproved)
                {
                    user.IsActive = true;
                    user.IsApproved = true;
                    await _users.UpdateAsync(user);
                }
            }
            else if (linkedStudent.Status != PersonStatus.Active && user.IsActive)
            {
                user.IsActive = false;
                await _users.UpdateAsync(user);
            }
        }
        else
        {
            var linkedTeacher = await _db.Teachers.FirstOrDefaultAsync(t => t.UserId == user.Id && !t.IsDeleted);
            if (linkedTeacher != null && linkedTeacher.Status == PersonStatus.Active && (!user.IsActive || !user.IsApproved))
            {
                user.IsActive = true;
                user.IsApproved = true;
                await _users.UpdateAsync(user);
            }
        }

        if (!user.IsApproved)
        {
            await _audit.LogAsync("LoginBlocked", "Account", $"User '{input}' is pending administrator verification and approval", input);
            if (!string.IsNullOrWhiteSpace(user.RejectionReason))
            {
                ModelState.AddModelError("", $"Your registration was not approved. Reason: {user.RejectionReason}");
            }
            else
            {
                ModelState.AddModelError("", "Your account is pending verification and approval by the Administrator. You will be able to log in once an administrator approves your account.");
            }
            return View(vm);
        }
        if (!user.IsActive)
        {
            await _audit.LogAsync("LoginFailed", "Account", $"User '{input}' is deactivated", input);
            ModelState.AddModelError("", "This account has been deactivated. Please contact the administrator.");
            return View(vm);
        }
        var res = await _signIn.PasswordSignInAsync(user, vm.Password, vm.RememberMe, lockoutOnFailure: true);
        if (res.Succeeded)
        {
            user.LastLoginAt = DateTime.UtcNow;
            await _users.UpdateAsync(user);
            await _audit.LogAsync("Login", "Account", "Signed in", user.UserName);
            // Record first portal login for Student (starts 3-day password-change card window)
            // and immediately remove initial credentials from Applicant Tracker + invalidate share link
            var nowUtc = DateTime.UtcNow;
            bool touched = false;
            var stu = await _db.Students.FirstOrDefaultAsync(s => s.UserId == user.Id);
            if (stu != null && stu.FirstPortalLoginAt == null)
            {
                stu.FirstPortalLoginAt = nowUtc;
                touched = true;
            }
            var linkedAdmissions = await _db.Admissions
                .Where(a => a.Student != null && a.Student.UserId == user.Id
                         && (a.FirstPortalLoginAt == null || a.InitialPortalPassword != null || a.CredentialShareToken != null))
                .ToListAsync();
            foreach (var adm in linkedAdmissions)
            {
                adm.FirstPortalLoginAt ??= nowUtc;
                adm.InitialPortalPassword = null;
                adm.CredentialShareToken = null;
                adm.CredentialShareExpiresAt = null;
                adm.UpdatedAt = nowUtc;
                touched = true;
            }
            if (touched) await _db.SaveChangesAsync();
            var area = DashboardArea(await _users.GetRolesAsync(user));
            if (area == "") return RedirectToAction(nameof(AccessDenied));
            return RedirectToAction("Index", "Dashboard", new { area });
        }
        await _audit.LogAsync("LoginFailed", "Account", "Bad password or locked out", user.UserName);
        ModelState.AddModelError("", res.IsLockedOut ? "Account locked for 10 minutes due to repeated failures." : "Invalid username or password.");
        return View(vm);
    }

    private async Task PopulateRegisterListsAsync()
    {
        ViewBag.Departments = await _db.Departments.AsNoTracking().OrderBy(d => d.Name).ToListAsync();
        ViewBag.Courses = await _db.Courses.AsNoTracking().Include(c => c.Department).OrderBy(c => c.Name).ToListAsync();
    }

    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> Register()
    {
        await PopulateRegisterListsAsync();
        return View(new RegisterVm());
    }

    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> Register(RegisterVm vm)
    {
        if (!Roles.SignUpRoles.Contains(vm.Role))
        {
            ModelState.AddModelError(nameof(vm.Role), "Please select a valid role (HOD, Teacher, Student, or Accountant).");
        }

        if (vm.Role == Roles.Student)
        {
            if (string.IsNullOrWhiteSpace(vm.FatherName))
                ModelState.AddModelError(nameof(vm.FatherName), "Father Name is required for Student registration.");
            if (vm.CourseId == null && vm.DepartmentId == null)
                ModelState.AddModelError(nameof(vm.DepartmentId), "Please select a department / course for the student.");
        }
        else if (vm.Role is Roles.Teacher or Roles.HOD)
        {
            if (vm.DepartmentId == null || vm.DepartmentId == 0)
                ModelState.AddModelError(nameof(vm.DepartmentId), "Please select your department.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateRegisterListsAsync();
            return View(vm);
        }

        var email = vm.Email.Trim().ToLowerInvariant();
        var uname = string.IsNullOrWhiteSpace(vm.UserName) ? email : vm.UserName.Trim();
        if (await _users.FindByNameAsync(uname) != null)
        {
            ModelState.AddModelError(nameof(vm.UserName), "This username is already taken.");
            await PopulateRegisterListsAsync();
            return View(vm);
        }
        if (await _users.FindByEmailAsync(email) != null)
        {
            ModelState.AddModelError(nameof(vm.Email), "An account with this email already exists.");
            await PopulateRegisterListsAsync();
            return View(vm);
        }

        if (User.Identity?.IsAuthenticated == true)
            await _signIn.SignOutAsync();

        var user = new ApplicationUser
        {
            UserName = uname,
            Email = email,
            FullName = vm.FullName.Trim(),
            PhoneNumber = vm.Phone?.Trim(),
            IsActive = false,
            IsApproved = false,
            RequestedRole = vm.Role,
            EmailConfirmed = true,
            CreatedAt = DateTime.UtcNow
        };
        var res = await _users.CreateAsync(user, vm.Password);
        if (!res.Succeeded)
        {
            foreach (var e in res.Errors) ModelState.AddModelError("", e.Description);
            await PopulateRegisterListsAsync();
            return View(vm);
        }

        await _users.AddToRoleAsync(user, vm.Role);

        // Provision linked profile in inactive / pending state
        if (vm.Role == Roles.Student)
        {
            var regNo = await _nums.NextRegistrationNoAsync();
            var course = vm.CourseId != null
                ? await _db.Courses.FirstOrDefaultAsync(c => c.Id == vm.CourseId)
                : await _db.Courses.Where(c => vm.DepartmentId == null || c.DepartmentId == vm.DepartmentId).OrderBy(c => c.Id).FirstOrDefaultAsync();
            var deptId = course?.DepartmentId ?? vm.DepartmentId ?? await _db.Departments.OrderBy(d => d.Id).Select(d => d.Id).FirstOrDefaultAsync();
            var semId = await _db.Semesters.OrderBy(s => s.Number).Select(s => (int?)s.Id).FirstOrDefaultAsync();
            var sesId = await _db.AcademicSessions.Where(s => s.IsCurrent).Select(s => (int?)s.Id).FirstOrDefaultAsync();

            _db.Students.Add(new Student
            {
                UserId = user.Id,
                RegistrationNo = regNo,
                FullName = vm.FullName.Trim(),
                FatherName = (vm.FatherName ?? "-").Trim(),
                Gender = vm.Gender,
                Phone = vm.Phone?.Trim(),
                Email = email,
                DepartmentId = deptId,
                CourseId = course?.Id ?? 0,
                SemesterId = semId,
                AcademicSessionId = sesId,
                AdmissionDate = DateOnly.FromDateTime(DateTime.Today),
                Status = PersonStatus.Inactive
            });
            await _db.SaveChangesAsync();
        }
        else if (vm.Role is Roles.Teacher or Roles.HOD)
        {
            var deptId = vm.DepartmentId ?? await _db.Departments.OrderBy(d => d.Id).Select(d => d.Id).FirstOrDefaultAsync();
            var tCode = await _nums.NextTeacherCodeAsync();
            _db.Teachers.Add(new Teacher
            {
                UserId = user.Id,
                TeacherCode = tCode,
                FullName = vm.FullName.Trim(),
                Email = email,
                Phone = vm.Phone?.Trim(),
                Gender = vm.Gender,
                DepartmentId = deptId,
                Designation = vm.Role == Roles.HOD ? "Head of Department" : (string.IsNullOrWhiteSpace(vm.Designation) ? "Lecturer" : vm.Designation.Trim()),
                Qualification = vm.Qualification?.Trim(),
                JoinDate = DateOnly.FromDateTime(DateTime.Today),
                Status = PersonStatus.Inactive
            });
            await _db.SaveChangesAsync();
        }

        await _audit.LogAsync("Register", "Account", $"Signed up as {vm.Role} (Pending Admin Approval): {user.UserName} ({user.FullName})", user.UserName);

        TempData["RegisteredName"] = user.FullName;
        TempData["RegisteredRole"] = vm.Role;
        TempData["RegisteredEmail"] = user.Email;
        TempData["RegisteredUserName"] = user.UserName;
        return RedirectToAction(nameof(RegisterSuccess));
    }

    [HttpGet, AllowAnonymous]
    public IActionResult RegisterSuccess()
    {
        var name = TempData["RegisteredName"] as string;
        var role = TempData["RegisteredRole"] as string;
        var email = TempData["RegisteredEmail"] as string;
        var uname = TempData["RegisteredUserName"] as string;
        if (string.IsNullOrEmpty(name))
            return RedirectToAction(nameof(Login));

        ViewBag.Name = name;
        ViewBag.Role = role;
        ViewBag.Email = email;
        ViewBag.UserName = uname;
        return View();
    }

    [Authorize]
    public async Task<IActionResult> Dashboard()
    {
        var user = await _users.GetUserAsync(User);
        if (user == null) return RedirectToAction(nameof(Login));
        var area = DashboardArea(await _users.GetRolesAsync(user));
        if (area == "") return RedirectToAction(nameof(AccessDenied));
        return RedirectToAction("Index", "Dashboard", new { area });
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> Logout()
    {
        await _audit.LogAsync("Logout", "Account", "Signed out");
        await _signIn.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous] public IActionResult AccessDenied() => View();

    [HttpGet, Authorize] public IActionResult ChangePassword() => View(new ChangePasswordVm());

    [HttpPost, Authorize]
    public async Task<IActionResult> ChangePassword(ChangePasswordVm vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var user = await _users.GetUserAsync(User);
        var r = await _users.ChangePasswordAsync(user!, vm.CurrentPassword, vm.NewPassword);
        if (!r.Succeeded) { foreach (var e in r.Errors) ModelState.AddModelError("", e.Description); return View(vm); }
        var linkedApps = await _db.Admissions
            .Include(a => a.Student)
            .Where(a => a.Student != null && a.Student.UserId == user!.Id && a.InitialPortalPassword != null)
            .ToListAsync();
        foreach (var app in linkedApps) app.InitialPortalPassword = null;
        // Record password change for student (removes 3-day warning card)
        var studentRecord = await _db.Students.FirstOrDefaultAsync(s => s.UserId == user!.Id);
        if (studentRecord != null && studentRecord.PasswordChangedByStudentAt == null)
            studentRecord.PasswordChangedByStudentAt = DateTime.UtcNow;
        if (linkedApps.Count > 0 || studentRecord != null) await _db.SaveChangesAsync();
        await _signIn.RefreshSignInAsync(user!);
        await _audit.LogAsync("ChangePassword", "Account", "Password changed");
        TempData["Success"] = "Password changed successfully.";
        return RedirectToAction(nameof(Dashboard));
    }

    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> ActivateAccount(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            TempData["Error"] = "Invalid or missing activation link.";
            return RedirectToAction(nameof(Login));
        }

        var app = await _db.Admissions.Include(a => a.Student).Include(a => a.Course).Include(a => a.Department)
            .FirstOrDefaultAsync(a => a.CredentialShareToken == token.Trim());

        if (app == null)
        {
            TempData["Error"] = "This activation link is invalid or has already been used.";
            return RedirectToAction(nameof(Login));
        }

        if (app.CredentialShareExpiresAt.HasValue && DateTime.UtcNow > app.CredentialShareExpiresAt.Value)
        {
            TempData["Error"] = "This activation link has expired. Please contact the admission office for assistance.";
            return RedirectToAction(nameof(Login));
        }

        var vm = new ActivateAccountVm
        {
            Token = token.Trim(),
            ApplicationNo = app.ApplicationNo,
            ApplicantName = app.ApplicantName,
            Email = app.Email,
            ProgramName = app.Course?.Name ?? "College Program"
        };
        return View(vm);
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> ActivateAccount(ActivateAccountVm vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var app = await _db.Admissions.Include(a => a.Student).Include(a => a.Course)
            .FirstOrDefaultAsync(a => a.CredentialShareToken == vm.Token.Trim());

        if (app == null)
        {
            TempData["Error"] = "This activation link is invalid or has already been used.";
            return RedirectToAction(nameof(Login));
        }

        if (app.CredentialShareExpiresAt.HasValue && DateTime.UtcNow > app.CredentialShareExpiresAt.Value)
        {
            TempData["Error"] = "This activation link has expired. Please contact the admission office for assistance.";
            return RedirectToAction(nameof(Login));
        }

        ApplicationUser? user = null;
        if (app.Student?.UserId != null)
        {
            user = await _users.FindByIdAsync(app.Student.UserId);
        }
        if (user == null && !string.IsNullOrWhiteSpace(app.Email))
        {
            user = await _users.FindByEmailAsync(app.Email.Trim().ToLowerInvariant());
        }

        if (user == null)
        {
            ModelState.AddModelError("", "Associated user account was not found. Please contact administration.");
            return View(vm);
        }

        var removePass = await _users.RemovePasswordAsync(user);
        var addPass = await _users.AddPasswordAsync(user, vm.Password);
        if (!addPass.Succeeded)
        {
            foreach (var err in addPass.Errors)
                ModelState.AddModelError("", err.Description);
            return View(vm);
        }

        user.EmailConfirmed = true;
        user.IsActive = true;
        user.IsApproved = true;
        await _users.UpdateAsync(user);

        // Invalidate single-use activation token
        app.CredentialShareToken = null;
        app.CredentialShareExpiresAt = null;
        app.FirstPortalLoginAt = DateTime.UtcNow;
        app.InitialPortalPassword = null;
        if (app.Student != null && app.Student.FirstPortalLoginAt == null)
        {
            app.Student.FirstPortalLoginAt = DateTime.UtcNow;
            app.Student.PasswordChangedByStudentAt = DateTime.UtcNow;
        }
        await _db.SaveChangesAsync();

        await _audit.LogAsync("AccountActivated", "Account", $"Student account activated for {app.ApplicationNo} ({user.Email})", user.UserName);
        TempData["Success"] = "Your account has been activated successfully! You can now log in using your registered email or phone number.";
        return RedirectToAction(nameof(Login));
    }

    // ===== Forgot Password (5-Step Secure OTP Workflow -> Email/WhatsApp Delivery -> OTP Verification -> New Password -> PostgreSQL Update) =====
    private const int MaxOtpAttempts = 5;

    private static string HashOtp(string userId, string otp)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes($"CMS-OTP-v2:{userId}:{otp.Trim()}");
        // Base64 of 32-byte SHA-256 is 44 chars; fits easily within varchar(64)/varchar(128)
        return Convert.ToBase64String(System.Security.Cryptography.SHA256.HashData(bytes));
    }

    private static bool VerifyHashedOtp(string userId, string? storedToken, string enteredOtp, out int attempts, out bool isVerifiedFlag)
    {
        attempts = 0;
        isVerifiedFlag = false;
        if (string.IsNullOrWhiteSpace(storedToken) || string.IsNullOrWhiteSpace(enteredOtp))
            return false;

        // Format: "SHA256:{hash}:{attempts}:{verified(0|1)}"
        if (storedToken.StartsWith("SHA256:", StringComparison.OrdinalIgnoreCase))
        {
            var parts = storedToken.Split(':');
            if (parts.Length >= 3)
            {
                var storedHash = parts[1];
                int.TryParse(parts[2], out attempts);
                if (parts.Length >= 4) isVerifiedFlag = parts[3] == "1";
                var expectedHash = HashOtp(userId, enteredOtp);
                var ba = System.Text.Encoding.UTF8.GetBytes(storedHash);
                var bb = System.Text.Encoding.UTF8.GetBytes(expectedHash);
                return ba.Length == bb.Length && System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(ba, bb);
            }
        }
        return false;
    }

    private static string MaskEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@')) return "";
        var parts = email.Split('@');
        var local = parts[0];
        var maskedLocal = local.Length <= 2 ? local[..1] + "***" : local[..2] + "***" + local[^1];
        return $"{maskedLocal}@{parts[1]}";
    }

    private static string MaskPhone(string? phone)
    {
        var digits = new string((phone ?? "").Where(char.IsDigit).ToArray());
        if (digits.Length < 6) return "";
        return digits[..3] + "****" + digits[^3..];
    }

    [HttpGet, AllowAnonymous]
    public IActionResult ForgotPassword() => View();

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(string? contact, string? identifier, string? username, string? cnicOrPhone, string? channel = "auto")
    {
        var primaryInput = !string.IsNullOrWhiteSpace(contact) ? contact.Trim()
                         : (!string.IsNullOrWhiteSpace(identifier) ? identifier.Trim() : (username ?? "").Trim());
        if (string.IsNullOrWhiteSpace(primaryInput))
            primaryInput = (cnicOrPhone ?? "").Trim();

        if (string.IsNullOrWhiteSpace(primaryInput))
        {
            ViewBag.Error = "Please enter your registered email address or phone number.";
            return View();
        }

        static bool PhoneMatches(string? a, string bDigits)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(bDigits) || bDigits.Length < 7) return false;
            var aDigits = new string(a.Where(char.IsDigit).ToArray());
            if (string.IsNullOrEmpty(aDigits)) return false;
            if (aDigits == bDigits) return true;
            var aTail = aDigits.Length >= 10 ? aDigits[^10..] : aDigits;
            var bTail = bDigits.Length >= 10 ? bDigits[^10..] : bDigits;
            return aTail == bTail;
        }

        var isEmail = primaryInput.Contains('@');
        var pLower = primaryInput.ToLowerInvariant();
        var pDigits = new string(primaryInput.Where(char.IsDigit).ToArray());

        ApplicationUser? targetUser = null;
        string? contactPhone = null;
        string? contactEmail = null;

        if (isEmail)
        {
            // Email submitted -> search ApplicationUser, Student, or Teacher by Email
            targetUser = await _users.FindByEmailAsync(pLower);
            if (targetUser == null)
            {
                var stuUserId = await _db.Students.Where(s => s.Email != null && s.Email.ToLower() == pLower && s.UserId != null).Select(s => s.UserId).FirstOrDefaultAsync();
                if (stuUserId != null) targetUser = await _users.FindByIdAsync(stuUserId);
            }
            if (targetUser == null)
            {
                var tchUserId = await _db.Teachers.Where(t => t.Email != null && t.Email.ToLower() == pLower && t.UserId != null).Select(t => t.UserId).FirstOrDefaultAsync();
                if (tchUserId != null) targetUser = await _users.FindByIdAsync(tchUserId);
            }
            if (targetUser != null)
            {
                contactEmail = !string.IsNullOrWhiteSpace(targetUser.Email) ? targetUser.Email : primaryInput;
                contactPhone = targetUser.PhoneNumber;
            }
        }
        else if (pDigits.Length >= 7)
        {
            // Phone submitted -> search ApplicationUser, Student, or Teacher by Phone
            var localPhone = pDigits.StartsWith("92") ? "0" + pDigits[2..] : (pDigits.StartsWith("0") ? pDigits : "0" + pDigits);
            var e164Phone = pDigits.StartsWith("92") ? "+" + pDigits : (pDigits.StartsWith("0") ? "+92" + pDigits[1..] : "+92" + pDigits);

            targetUser = await _users.Users.FirstOrDefaultAsync(u => u.PhoneNumber == localPhone || u.PhoneNumber == e164Phone || u.PhoneNumber == pDigits || u.PhoneNumber == primaryInput);
            if (targetUser == null)
            {
                var allStus = await _db.Students.Where(s => s.UserId != null && s.Phone != null && s.Phone != "").ToListAsync();
                var stu = allStus.FirstOrDefault(s => PhoneMatches(s.Phone, pDigits));
                if (stu?.UserId != null) targetUser = await _users.FindByIdAsync(stu.UserId);
            }
            if (targetUser == null)
            {
                var allTchs = await _db.Teachers.Where(t => t.UserId != null && t.Phone != null && t.Phone != "").ToListAsync();
                var tch = allTchs.FirstOrDefault(t => PhoneMatches(t.Phone, pDigits));
                if (tch?.UserId != null) targetUser = await _users.FindByIdAsync(tch.UserId);
            }
            if (targetUser != null)
            {
                contactPhone = !string.IsNullOrWhiteSpace(targetUser.PhoneNumber) ? targetUser.PhoneNumber : localPhone;
                contactEmail = targetUser.Email;
            }
        }
        else
        {
            // Fallback lookup by username if provided
            targetUser = await _users.FindByNameAsync(primaryInput);
            if (targetUser != null)
            {
                contactEmail = targetUser.Email;
                contactPhone = targetUser.PhoneNumber;
            }
        }

        if (targetUser == null)
        {
            ViewBag.Error = "No registered account was found matching the entered email address or phone number.";
            return View();
        }

        if (!targetUser.IsActive)
        {
            ViewBag.Error = "This account is inactive. Please contact the college administration.";
            return View();
        }

        // Generate cryptographically secure 6-digit OTP and store SHA-256 hash in PostgreSQL
        var otp = System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        var hashedToken = $"SHA256:{HashOtp(targetUser.Id, otp)}:0:0:{DateTime.UtcNow.Ticks}";
        targetUser.PasswordResetToken = hashedToken;
        targetUser.PasswordResetTokenExpiry = DateTime.UtcNow.AddMinutes(10);
        await _db.SaveChangesAsync();

        bool emailSent = false;
        bool whatsappSent = false;
        string? emailStatus = null;
        string? whatsappStatus = null;

        if (isEmail && !string.IsNullOrWhiteSpace(contactEmail))
        {
            if (_email.IsConfigured)
            {
                var (sent, note) = await _email.SendEmailAsync(
                    contactEmail,
                    targetUser.FullName,
                    "Password Reset OTP — GDC Madyan Portal",
                    $"Dear {targetUser.FullName},\n\nYour 6-digit One-Time Password (OTP) to reset your portal password is:\n\n    {otp}\n\nThis OTP is valid for 10 minutes. Enter this code on the OTP Verification screen to set your new password.\n\nIf you did not request this, please ignore this email.");
                emailSent = sent;
                emailStatus = note;
            }
            else
            {
                emailStatus = "Email (SMTP) service is not configured on the server.";
            }
        }
        else if (!isEmail && !string.IsNullOrWhiteSpace(contactPhone))
        {
            var (sent, note) = await _whatsapp.SendOtpAsync(contactPhone, targetUser.FullName, otp);
            whatsappSent = sent;
            whatsappStatus = note;
        }
        else
        {
            // If contact could not be directly routed, attempt email or WhatsApp
            if (!string.IsNullOrWhiteSpace(contactEmail) && _email.IsConfigured)
            {
                var (sent, note) = await _email.SendEmailAsync(contactEmail, targetUser.FullName, "Password Reset OTP", $"Your OTP is: {otp} (valid for 10 minutes).");
                emailSent = sent;
                emailStatus = note;
            }
            else if (!string.IsNullOrWhiteSpace(contactPhone))
            {
                var (sent, note) = await _whatsapp.SendOtpAsync(contactPhone, targetUser.FullName, otp);
                whatsappSent = sent;
                whatsappStatus = note;
            }
        }

        await _audit.LogAsync("ForgotPasswordOtpIssued", "Account",
            $"Hashed 6-digit OTP issued for {targetUser.UserName} (EmailSent={emailSent}, WhatsAppSent={whatsappSent})",
            targetUser.UserName);

        TempData["OtpMaskedPhone"] = MaskPhone(contactPhone);
        TempData["OtpMaskedEmail"] = MaskEmail(contactEmail);
        TempData["OtpSentTo"] = isEmail ? MaskEmail(contactEmail) : MaskPhone(contactPhone);
        TempData["OtpChannel"] = isEmail ? "email" : "whatsapp";
        TempData["OtpEmailSent"] = emailSent ? "1" : "0";
        TempData["OtpWhatsAppSent"] = whatsappSent ? "1" : "0";
        TempData["OtpEmailNote"] = emailStatus ?? "";
        TempData["OtpWhatsAppNote"] = whatsappStatus ?? "";
        return RedirectToAction(nameof(VerifyOtp), new { u = targetUser.UserName });
    }

    [HttpGet, AllowAnonymous]
    public IActionResult VerifyOtp(string? u)
    {
        if (string.IsNullOrWhiteSpace(u)) return RedirectToAction(nameof(ForgotPassword));
        ViewBag.UserName = u;
        ViewBag.MaskedPhone = TempData.Peek("OtpMaskedPhone") as string ?? "";
        ViewBag.MaskedEmail = TempData.Peek("OtpMaskedEmail") as string ?? "";
        ViewBag.SentTo = TempData.Peek("OtpSentTo") as string ?? "";
        ViewBag.Channel = TempData.Peek("OtpChannel") as string ?? "";
        ViewBag.EmailSent = (TempData.Peek("OtpEmailSent") as string) == "1";
        ViewBag.WhatsAppSent = (TempData.Peek("OtpWhatsAppSent") as string) == "1";
        ViewBag.EmailNote = TempData.Peek("OtpEmailNote") as string ?? "";
        ViewBag.WhatsAppNote = TempData.Peek("OtpWhatsAppNote") as string ?? "";
        ViewBag.OtpVerified = false;
        return View();
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResendOtp(string username)
    {
        var clean = (username ?? "").Trim();
        var user = await _users.FindByNameAsync(clean) ?? await _users.FindByEmailAsync(clean);
        if (user == null) return Json(new { ok = false, message = "Registered account not found." });

        if (!user.IsActive) return Json(new { ok = false, message = "Account is inactive." });

        // Cooldown check (60 seconds)
        if (!string.IsNullOrEmpty(user.PasswordResetToken) && user.PasswordResetTokenExpiry != null)
        {
            var parts = user.PasswordResetToken.Split(':');
            if (parts.Length >= 5 && long.TryParse(parts[4], out var lastTicks))
            {
                var elapsedSec = (DateTime.UtcNow.Ticks - lastTicks) / TimeSpan.TicksPerSecond;
                if (elapsedSec < 60)
                {
                    return Json(new { ok = false, message = $"Please wait {60 - elapsedSec} seconds before requesting a new OTP." });
                }
            }
        }

        var otp = System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        var hashedToken = $"SHA256:{HashOtp(user.Id, otp)}:0:0:{DateTime.UtcNow.Ticks}";
        user.PasswordResetToken = hashedToken;
        user.PasswordResetTokenExpiry = DateTime.UtcNow.AddMinutes(10);
        await _db.SaveChangesAsync();

        bool sent = false;
        string? note = null;
        if (!string.IsNullOrWhiteSpace(user.Email) && _email.IsConfigured)
        {
            var (s, n) = await _email.SendEmailAsync(user.Email, user.FullName, "Password Reset OTP", $"Your new 6-digit OTP is: {otp} (valid for 10 minutes).");
            sent = s;
            note = n;
        }
        else if (!string.IsNullOrWhiteSpace(user.PhoneNumber))
        {
            var (s, n) = await _whatsapp.SendOtpAsync(user.PhoneNumber, user.FullName, otp);
            sent = s;
            note = n;
        }

        await _audit.LogAsync("ForgotPasswordOtpResent", "Account", $"New OTP issued for {user.UserName} (sent={sent})", user.UserName);
        return Json(new { ok = true, message = sent ? "A new 6-digit OTP has been dispatched to your contact." : (note ?? "OTP generated.") });
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyOtp(string username, string otp, string? newPassword = null, string? confirmPassword = null, string? step = null)
    {
        void KeepMeta()
        {
            ViewBag.UserName = username;
            ViewBag.MaskedPhone = TempData.Peek("OtpMaskedPhone") as string ?? "";
            ViewBag.MaskedEmail = TempData.Peek("OtpMaskedEmail") as string ?? "";
            ViewBag.EmailSent = (TempData.Peek("OtpEmailSent") as string) == "1";
            ViewBag.WhatsAppSent = (TempData.Peek("OtpWhatsAppSent") as string) == "1";
            ViewBag.EmailNote = TempData.Peek("OtpEmailNote") as string ?? "";
            ViewBag.WhatsAppNote = TempData.Peek("OtpWhatsAppNote") as string ?? "";
        }

        var cleanUser = (username ?? "").Trim();
        var cleanOtp = (otp ?? "").Trim();
        var user = await _users.FindByNameAsync(cleanUser) ?? await _users.FindByEmailAsync(cleanUser);
        if (user == null || string.IsNullOrEmpty(user.PasswordResetToken) || user.PasswordResetTokenExpiry == null || user.PasswordResetTokenExpiry < DateTime.UtcNow)
        {
            if (user != null && user.PasswordResetTokenExpiry < DateTime.UtcNow)
            {
                user.PasswordResetToken = null;
                user.PasswordResetTokenExpiry = null;
                await _db.SaveChangesAsync();
            }
            KeepMeta();
            ViewBag.OtpVerified = false;
            ViewBag.Error = "Your OTP has expired or is invalid. Please request a new OTP.";
            return View();
        }

        bool isMatch = VerifyHashedOtp(user.Id, user.PasswordResetToken, cleanOtp, out int attempts, out bool alreadyVerified);
        if (!isMatch)
        {
            attempts++;
            if (attempts >= MaxOtpAttempts)
            {
                user.PasswordResetToken = null;
                user.PasswordResetTokenExpiry = null;
                await _db.SaveChangesAsync();
                await _audit.LogAsync("OtpLockout", "Account", $"OTP invalidated after {attempts} failed attempts for {user.UserName}", user.UserName);
                KeepMeta();
                ViewBag.OtpVerified = false;
                ViewBag.Error = $"Maximum OTP verification attempts ({MaxOtpAttempts}) exceeded. For security, this OTP has been invalidated. Please request a new OTP.";
                return View();
            }
            else
            {
                var parts = user.PasswordResetToken.Split(':');
                if (parts.Length >= 2)
                {
                    user.PasswordResetToken = $"SHA256:{parts[1]}:{attempts}:0";
                    await _db.SaveChangesAsync();
                }
                KeepMeta();
                ViewBag.OtpVerified = false;
                ViewBag.Error = $"Incorrect OTP entered ({MaxOtpAttempts - attempts} attempt(s) remaining). Please check the 6-digit OTP and try again.";
                return View();
            }
        }

        // Step 3 -> OTP verified! Mark verified in token and show New Password + Confirm New Password fields (Step 4)
        if (step == "verify" || string.IsNullOrWhiteSpace(newPassword))
        {
            var parts = user.PasswordResetToken.Split(':');
            if (parts.Length >= 2)
            {
                user.PasswordResetToken = $"SHA256:{parts[1]}:{attempts}:1";
                await _db.SaveChangesAsync();
            }
            KeepMeta();
            ViewBag.OtpVerified = true;
            ViewBag.EnteredOtp = cleanOtp;
            return View();
        }

        // Step 4 & 5 -> Validate New Password & Confirm New Password, hash & update password in PostgreSQL
        if (newPassword != confirmPassword)
        {
            KeepMeta();
            ViewBag.OtpVerified = true;
            ViewBag.EnteredOtp = cleanOtp;
            ViewBag.Error = "New Password and Confirm New Password do not match.";
            return View();
        }
        if (newPassword.Length < 8 || !newPassword.Any(char.IsUpper) || !newPassword.Any(char.IsLower) || !newPassword.Any(char.IsDigit))
        {
            KeepMeta();
            ViewBag.OtpVerified = true;
            ViewBag.EnteredOtp = cleanOtp;
            ViewBag.Error = "Password must be at least 8 characters long and include an uppercase letter, a lowercase letter, and a number.";
            return View();
        }

        var resetToken = await _users.GeneratePasswordResetTokenAsync(user);
        var result = await _users.ResetPasswordAsync(user, resetToken, newPassword);
        if (!result.Succeeded)
        {
            KeepMeta();
            ViewBag.OtpVerified = true;
            ViewBag.EnteredOtp = cleanOtp;
            ViewBag.Error = string.Join(" ", result.Errors.Select(e => e.Description));
            return View();
        }

        // Invalidate the used OTP / reset token immediately
        user.PasswordResetToken = null;
        user.PasswordResetTokenExpiry = null;
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;
        user.IsActive = true;
        await _users.UpdateAsync(user);
        await _users.UpdateSecurityStampAsync(user);

        var student = await _db.Students.FirstOrDefaultAsync(s => s.UserId == user.Id);
        if (student != null) student.PasswordChangedByStudentAt = DateTime.UtcNow;
        var apps = await _db.Admissions.Where(a => a.Student != null && a.Student.UserId == user.Id && a.InitialPortalPassword != null).ToListAsync();
        foreach (var a in apps) { a.InitialPortalPassword = null; a.CredentialShareToken = null; a.CredentialShareExpiresAt = null; }
        await _db.SaveChangesAsync();

        TempData.Remove("OtpMaskedPhone");
        TempData.Remove("OtpMaskedEmail");
        TempData.Remove("OtpEmailSent");
        TempData.Remove("OtpWhatsAppSent");
        TempData.Remove("OtpEmailNote");
        TempData.Remove("OtpWhatsAppNote");
        await _audit.LogAsync("PasswordResetCompleted", "Account", $"Password updated in PostgreSQL via verified OTP for {user.UserName}", user.UserName);
        TempData["Success"] = "Your password has been updated in PostgreSQL. Please sign in with your new password.";
        return RedirectToAction(nameof(Login));
    }

    [HttpGet, AllowAnonymous]
    public IActionResult ResetPassword(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return RedirectToAction(nameof(Login));
        ViewBag.Token = token;
        return View();
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(string token, string newPassword, string confirmPassword)
    {
        if (string.IsNullOrWhiteSpace(token)) return RedirectToAction(nameof(Login));
        if (newPassword != confirmPassword)
        {
            ViewBag.Token = token;
            ViewBag.Error = "Passwords do not match.";
            return View();
        }
        if (newPassword.Length < 8)
        {
            ViewBag.Token = token;
            ViewBag.Error = "Password must be at least 8 characters.";
            return View();
        }
        var cleanTok = token.Trim().ToUpperInvariant();
        var user = await _db.Set<ApplicationUser>().FirstOrDefaultAsync(u =>
            u.PasswordResetToken == cleanTok && u.PasswordResetTokenExpiry >= DateTime.UtcNow);
        if (user == null)
        {
            ViewBag.Token = token;
            ViewBag.Error = "This reset link has expired or is invalid. Please request a new one.";
            return View();
        }
        var resetToken = await _users.GeneratePasswordResetTokenAsync(user);
        var result = await _users.ResetPasswordAsync(user, resetToken, newPassword);
        if (!result.Succeeded)
        {
            ViewBag.Token = token;
            ViewBag.Error = string.Join(" ", result.Errors.Select(e => e.Description));
            return View();
        }
        user.PasswordResetToken = null;
        user.PasswordResetTokenExpiry = null;
        var student = await _db.Students.FirstOrDefaultAsync(s => s.UserId == user.Id);
        if (student != null) student.PasswordChangedByStudentAt = DateTime.UtcNow;
        var apps = await _db.Admissions.Where(a => a.Student != null && a.Student.UserId == user.Id && a.InitialPortalPassword != null).ToListAsync();
        foreach (var a in apps) { a.InitialPortalPassword = null; a.CredentialShareToken = null; a.CredentialShareExpiresAt = null; }
        await _db.SaveChangesAsync();
        await _audit.LogAsync("PasswordResetCompleted", "Account", $"Password reset for {user.UserName}", user.UserName);
        TempData["Success"] = "Password reset successfully. Please sign in with your new password.";
        return RedirectToAction(nameof(Login));
    }

    [Authorize]
    public async Task<IActionResult> Notifications(int? read, string? category = null)
    {
        var uid = _users.GetUserId(User);
        var roles = User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
        var q = _db.Notifications.Where(n => n.UserId == uid || (n.Role != null && roles.Contains(n.Role)));
        if (read != null)
        {
            var n = await q.FirstOrDefaultAsync(x => x.Id == read);
            if (n != null)
            {
                n.IsRead = true;
                if (string.Equals(n.Url, "/Admin/Notifications", StringComparison.OrdinalIgnoreCase))
                {
                    var senderName = n.Title.StartsWith("Contact message from ", StringComparison.OrdinalIgnoreCase)
                        ? n.Title["Contact message from ".Length..].Trim()
                        : "Website Visitor";
                    var lines = (n.Message ?? "").Split('\n');
                    var contactLine = lines.LastOrDefault(l => l.Contains("Email:", StringComparison.OrdinalIgnoreCase)) ?? "";
                    var bodyMsg = lines.Length > 1 ? string.Join("\n", lines.Take(lines.Length - 1)).Trim() : (n.Message ?? "");
                    string parsedEmail = "visitor@example.com", parsedPhone = "";
                    if (contactLine.Contains("Email:", StringComparison.OrdinalIgnoreCase))
                    {
                        var afterEmail = contactLine[(contactLine.IndexOf("Email:", StringComparison.OrdinalIgnoreCase) + 6)..].Trim();
                        var phoneIdx = afterEmail.IndexOf("Phone:", StringComparison.OrdinalIgnoreCase);
                        if (phoneIdx >= 0)
                        {
                            parsedEmail = afterEmail[..phoneIdx].Trim();
                            parsedPhone = afterEmail[(phoneIdx + 6)..].Trim();
                        }
                        else parsedEmail = afterEmail;
                    }
                    var existingCm = await _db.ContactMessages
                        .OrderByDescending(c => c.Id)
                        .FirstOrDefaultAsync(c => c.Name == senderName && c.Message == bodyMsg);
                    if (existingCm == null)
                    {
                        existingCm = new ContactMessage
                        {
                            Name = string.IsNullOrWhiteSpace(senderName) ? "Website Visitor" : senderName,
                            Email = string.IsNullOrWhiteSpace(parsedEmail) ? "visitor@example.com" : parsedEmail,
                            Phone = string.IsNullOrWhiteSpace(parsedPhone) ? null : parsedPhone,
                            Subject = $"Website Inquiry from {senderName}",
                            Message = string.IsNullOrWhiteSpace(bodyMsg) ? (n.Message ?? "Contact Inquiry") : bodyMsg,
                            IsRead = true,
                            CreatedAt = n.CreatedAt
                        };
                        _db.ContactMessages.Add(existingCm);
                        await _db.SaveChangesAsync();
                    }
                    n.Url = $"/Admin/ContactMessages/Details/{existingCm.Id}";
                    n.Category = "Contact";
                }
                await _db.SaveChangesAsync();
                if (!string.IsNullOrEmpty(n.Url) && Url.IsLocalUrl(n.Url)) return LocalRedirect(n.Url);
            }
        }
        else
        {
            await q.Where(n => !n.IsRead).ExecuteUpdateAsync(setters => setters.SetProperty(n => n.IsRead, true));
        }

        var allItems = await q.OrderByDescending(n => n.CreatedAt).Take(150).ToListAsync();
        var catCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["All"] = allItems.Count };
        foreach (var item in allItems)
        {
            var cat = NotificationCategoryHelper.InferCategory(item);
            item.Category = cat;
            catCounts[cat] = catCounts.GetValueOrDefault(cat) + 1;
        }
        var selectedCat = string.IsNullOrWhiteSpace(category) ? "All" : category.Trim();
        var filtered = string.Equals(selectedCat, "All", StringComparison.OrdinalIgnoreCase)
            ? allItems
            : allItems.Where(i => string.Equals(NotificationCategoryHelper.InferCategory(i), selectedCat, StringComparison.OrdinalIgnoreCase)).ToList();

        ViewBag.SelectedCategory = selectedCat;
        ViewBag.CategoryCounts = catCounts;
        return View(filtered);
    }

    [HttpGet, Authorize]
    public async Task<IActionResult> StudentSuggestions(string? q, int? departmentId = null, int? semesterId = null)
    {
        if (string.IsNullOrWhiteSpace(q))
            return Json(Array.Empty<object>());
        var term = q.Trim();
        var sq = _db.Students.AsNoTracking()
            .Include(s => s.Department)
            .Include(s => s.Semester)
            .Include(s => s.AcademicSession)
            .AsQueryable();
        if (departmentId.HasValue && departmentId.Value > 0)
            sq = sq.Where(s => s.DepartmentId == departmentId.Value);
        if (semesterId.HasValue && semesterId.Value > 0)
            sq = sq.Where(s => s.SemesterId == semesterId.Value);

        sq = sq.Where(s =>
            EF.Functions.ILike(s.FullName, $"%{term}%") ||
            (s.RollNo != null && EF.Functions.ILike(s.RollNo, $"%{term}%")) ||
            (s.RegistrationNo != null && EF.Functions.ILike(s.RegistrationNo, $"%{term}%")));

        var list = await sq
            .Select(s => new
            {
                s.Id,
                s.FullName,
                s.FatherName,
                RollNo = s.RollNo ?? "",
                RegistrationNo = s.RegistrationNo ?? "",
                Department = s.Department != null ? s.Department.Code : "",
                Semester = s.Semester != null ? s.Semester.Name : "",
                Session = s.AcademicSession != null ? s.AcademicSession.Name : ""
            })
            .Take(80)
            .ToListAsync();

        var ordered = list
            .OrderBy(s => s.FullName.StartsWith(term, StringComparison.OrdinalIgnoreCase) ? 0
                        : s.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).Any(w => w.StartsWith(term, StringComparison.OrdinalIgnoreCase)) ? 1
                        : s.RollNo.StartsWith(term, StringComparison.OrdinalIgnoreCase) || s.RegistrationNo.StartsWith(term, StringComparison.OrdinalIgnoreCase) ? 2
                        : 3)
            .ThenBy(s => s.FullName)
            .ThenBy(s => s.RollNo)
            .Take(15)
            .ToList();

        return Json(ordered);
    }

    [HttpGet, Authorize(Roles = Roles.Staff + "," + Roles.HOD)]
    public async Task<IActionResult> UserSuggestions(string? q, int? departmentId = null, string? tab = null, string? role = null)
    {
        if (string.IsNullOrWhiteSpace(q))
            return Json(Array.Empty<object>());
        var term = q.Trim();

        var studentMap = await _db.Students.AsNoTracking()
            .Where(s => s.UserId != null)
            .Select(s => new { s.UserId, s.RollNo, s.RegistrationNo, s.DepartmentId, DeptCode = s.Department != null ? s.Department.Code : "" })
            .ToDictionaryAsync(s => s.UserId!, s => s);

        var teacherMap = await _db.Teachers.AsNoTracking()
            .Where(t => t.UserId != null)
            .Select(t => new { t.UserId, t.TeacherCode, t.DepartmentId, DeptCode = t.Department != null ? t.Department.Code : "" })
            .ToDictionaryAsync(t => t.UserId!, t => t);

        var users = await _db.Users.AsNoTracking()
            .Where(u =>
                (u.FullName != null && EF.Functions.ILike(u.FullName, $"%{term}%")) ||
                (u.UserName != null && EF.Functions.ILike(u.UserName, $"%{term}%")) ||
                (u.Email != null && EF.Functions.ILike(u.Email, $"%{term}%")))
            .Select(u => new { u.Id, u.FullName, u.UserName, u.Email, u.RequestedRole })
            .Take(120)
            .ToListAsync();

        var matchingStudentUserIds = await _db.Students.AsNoTracking()
            .Where(s => s.UserId != null && (
                (s.RollNo != null && EF.Functions.ILike(s.RollNo, $"%{term}%")) ||
                (s.RegistrationNo != null && EF.Functions.ILike(s.RegistrationNo, $"%{term}%"))))
            .Select(s => s.UserId!)
            .Take(40)
            .ToListAsync();

        if (matchingStudentUserIds.Count > 0)
        {
            var existingIds = users.Select(u => u.Id).ToHashSet();
            var missingIds = matchingStudentUserIds.Where(id => !existingIds.Contains(id)).ToList();
            if (missingIds.Count > 0)
            {
                var extraUsers = await _db.Users.AsNoTracking()
                    .Where(u => missingIds.Contains(u.Id))
                    .Select(u => new { u.Id, u.FullName, u.UserName, u.Email, u.RequestedRole })
                    .ToListAsync();
                users.AddRange(extraUsers);
            }
        }

        var results = new List<object>();
        foreach (var u in users)
        {
            studentMap.TryGetValue(u.Id, out var st);
            teacherMap.TryGetValue(u.Id, out var tch);
            int? uDeptId = tch?.DepartmentId ?? st?.DepartmentId;
            if (departmentId.HasValue && departmentId.Value > 0 && uDeptId != departmentId.Value)
                continue;
            var isStudent = st != null || string.Equals(u.RequestedRole, Roles.Student, StringComparison.OrdinalIgnoreCase);
            if (string.Equals(tab, "teachers", StringComparison.OrdinalIgnoreCase) && isStudent) continue;
            if (string.Equals(tab, "students", StringComparison.OrdinalIgnoreCase) && !isStudent) continue;

            var code = st?.RollNo ?? st?.RegistrationNo ?? tch?.TeacherCode ?? u.UserName ?? "";
            var dept = tch?.DeptCode ?? st?.DeptCode ?? "";
            var roleLabel = tch != null ? "Faculty" : (st != null ? "Student" : (u.RequestedRole ?? "User"));
            results.Add(new
            {
                id = u.Id,
                fullName = u.FullName ?? u.UserName ?? "",
                userName = u.UserName ?? "",
                email = u.Email ?? "",
                code,
                department = dept,
                role = roleLabel,
                rank = (u.FullName ?? "").StartsWith(term, StringComparison.OrdinalIgnoreCase) ? 0
                     : (u.FullName ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Any(w => w.StartsWith(term, StringComparison.OrdinalIgnoreCase)) ? 1
                     : code.StartsWith(term, StringComparison.OrdinalIgnoreCase) || (u.UserName ?? "").StartsWith(term, StringComparison.OrdinalIgnoreCase) ? 2
                     : 3
            });
        }

        var orderedUsers = results
            .OrderBy(r => (int)r.GetType().GetProperty("rank")!.GetValue(r)!)
            .ThenBy(r => (string)r.GetType().GetProperty("fullName")!.GetValue(r)!)
            .Take(15)
            .ToList();

        return Json(orderedUsers);
    }
}
