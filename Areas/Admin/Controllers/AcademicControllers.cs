using CollegeMS.Controllers;
using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using CollegeMS.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.AdminArea;

// ======================= Academic structure =======================
[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class DepartmentsController : CrudController<Department>
{
    protected override string Title => "Departments";
    protected override string[]? ListProps => new[] { "Name", "Code", "HodTeacherId", "IsActive", "Description" };
    protected override List<RowAction> RowActions => new()
    {
        new("Overview", "Details", "bi-building", "btn-outline-info"),
        new("Disable", "ToggleActive", "bi-slash-circle", "btn-outline-danger", true, WhenKey: "IsActive", WhenValue: "Yes"),
        new("Enable", "ToggleActive", "bi-check-circle", "btn-success", true, WhenKey: "IsActive", WhenValue: "No"),
        new("Students", "Index", "bi-people", Controller: "Students", IdParam: "DepartmentId"),
        new("Teachers", "Index", "bi-person-workspace", Controller: "Teachers", IdParam: "DepartmentId"),
    };

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var d = await Db.Departments.FindAsync(id);
        if (d == null) return NotFound();
        d.IsActive = !d.IsActive;
        if (!d.IsActive) d.IsAdmissionOpen = false;
        await Db.SaveChangesAsync();
        Svc<SiteService>().Invalidate();
        await Audit.LogAsync("ToggleActive", "Department", $"{d.Code} ({d.Name}) IsActive={d.IsActive}");
        TempData["Success"] = d.IsActive ? $"Department '{d.Name}' enabled." : $"Department '{d.Name}' disabled.";
        return BackToIndexWithState();
    }

    public override async Task<IActionResult> Details(int id)
    {
        var dept = await Db.Departments.AsNoTracking().Include(d => d.HodTeacher).FirstOrDefaultAsync(d => d.Id == id);
        if (dept == null) return NotFound();

        var teachers = await Db.Teachers.AsNoTracking().Where(t => t.DepartmentId == id).OrderBy(t => t.FullName).ToListAsync();
        var students = await Db.Students.AsNoTracking().Where(s => s.DepartmentId == id).Select(s => new { s.Id, s.CourseId, s.Status }).ToListAsync();
        var courses = await Db.Courses.AsNoTracking().Where(c => c.DepartmentId == id).OrderBy(c => c.Name).ToListAsync();
        var subjects = await Db.Subjects.AsNoTracking().Include(s => s.Course).Include(s => s.Semester).Include(s => s.Teacher)
            .Where(s => s.Course!.DepartmentId == id).OrderBy(s => s.Course!.Code).ThenBy(s => s.SemesterId).ThenBy(s => s.Code).ToListAsync();
        var pendingByCourse = await Db.Admissions.AsNoTracking()
            .Where(a => (a.DepartmentId == id || (a.Course != null && a.Course.DepartmentId == id)) && a.Status == AdmissionStatus.Pending && a.CourseId != null)
            .GroupBy(a => a.CourseId!.Value)
            .Select(g => new { g.Key, N = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.N);

        var vm = new DepartmentDetailsVm
        {
            Department = dept,
            ActiveTeacherCount = teachers.Count(t => t.Status == PersonStatus.Active),
            TotalTeacherCount = teachers.Count,
            ActiveStudentCount = students.Count(s => s.Status == PersonStatus.Active),
            GraduatedStudentCount = students.Count(s => s.Status == PersonStatus.Graduated),
            SuspendedOrStruckOffCount = students.Count(s => s.Status is PersonStatus.Suspended or PersonStatus.StruckOff),
            TotalStudentCount = students.Count,
            SubjectCount = subjects.Count,
            AdmissionStats = await Svc<AdmissionService>().GetStatsAsync(departmentId: id),
            Teachers = teachers,
            Subjects = subjects,
            Courses = courses.Select(c => new DepartmentCourseStatRow
            {
                Course = c,
                SubjectCount = subjects.Count(s => s.CourseId == c.Id),
                ActiveStudentCount = students.Count(s => s.CourseId == c.Id && s.Status == PersonStatus.Active),
                PendingAdmissionsCount = pendingByCourse.GetValueOrDefault(c.Id)
            }).ToList()
        };
        return View("~/Areas/Admin/Views/Departments/Details.cshtml", vm);
    }

    protected override async Task<string?> ValidateAsync(Department e, bool isNew)
    {
        if (await Db.Departments.AnyAsync(d => d.Code == e.Code && d.Id != e.Id))
            return "A department with this code already exists.";
        if (e.HodTeacherId.HasValue)
        {
            var t = await Db.Teachers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == e.HodTeacherId.Value);
            if (t == null) return "Selected HOD teacher was not found.";
            if (t.Status != PersonStatus.Active) return "Only an active teacher can be assigned as Head of Department.";
            if (!isNew && t.DepartmentId != e.Id) return "The Head of Department must belong to this department. Transfer the teacher first.";
        }
        return null;
    }

    protected override async Task AfterSaveAsync(Department e, bool isNew)
    {
        // Keep the HOD role strictly in sync with department head assignments (one role per user)
        var um = Svc<UserManager<ApplicationUser>>();
        var hodIds = await Db.Departments.Where(d => d.HodTeacherId != null).Select(d => d.HodTeacherId!.Value).ToListAsync();
        var hodUsers = await Db.Teachers.Where(t => hodIds.Contains(t.Id) && t.UserId != null).Select(t => t.UserId!).ToListAsync();
        foreach (var uid in hodUsers)
        {
            var u = await um.FindByIdAsync(uid);
            if (u != null)
            {
                if (await um.IsInRoleAsync(u, Roles.Teacher)) await um.RemoveFromRoleAsync(u, Roles.Teacher);
                if (!await um.IsInRoleAsync(u, Roles.HOD)) await um.AddToRoleAsync(u, Roles.HOD);
                await um.UpdateSecurityStampAsync(u);
            }
        }
        foreach (var u in await um.GetUsersInRoleAsync(Roles.HOD))
            if (!hodUsers.Contains(u.Id))
            {
                await um.RemoveFromRoleAsync(u, Roles.HOD);
                if (!await um.IsInRoleAsync(u, Roles.Teacher)) await um.AddToRoleAsync(u, Roles.Teacher);
                await um.UpdateSecurityStampAsync(u);
            }
    }
}

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class CoursesController : CrudController<Course>
{
    protected override string Title => "Program Management";
    protected override string SearchPlaceholder => "Search by program name, code, degree level, or department...";
    protected override string[]? ListProps => new[] { "Name", "Code", "DepartmentId", "DegreeLevel", "DurationYears", "TotalSemesters", "TotalCreditHours", "IsAdmissionOpen", "IsActive", "IsArchived" };

    public override async Task<IActionResult> Index(string? q, string? sort, string? dir, int page = 1, string? export = null, bool deleted = false)
    {
        if (!string.IsNullOrWhiteSpace(export))
            return await base.Index(q, sort, dir, page, export, deleted);

        var statusFilter = Request.Query["status"].ToString();
        var deptStr = Request.Query["DepartmentId"].ToString();
        var levelFilter = Request.Query["level"].ToString();
        int? deptId = int.TryParse(deptStr, out var d) ? d : null;

        var baseQ = Db.Courses.AsNoTracking().Include(c => c.Department).AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            baseQ = baseQ.Where(c => EF.Functions.ILike(c.Name, $"%{term}%")
                                  || EF.Functions.ILike(c.Code, $"%{term}%")
                                  || (c.Department != null && EF.Functions.ILike(c.Department.Name, $"%{term}%")));
        }
        if (deptId.HasValue) baseQ = baseQ.Where(c => c.DepartmentId == deptId.Value);
        if (!string.IsNullOrWhiteSpace(levelFilter)) baseQ = baseQ.Where(c => c.DegreeLevel == levelFilter);
        baseQ = statusFilter switch
        {
            "active" => baseQ.Where(c => c.IsActive && !c.IsArchived),
            "inactive" => baseQ.Where(c => !c.IsActive && !c.IsArchived),
            "archived" => baseQ.Where(c => c.IsArchived),
            _ => baseQ
        };

        var courses = await baseQ.OrderBy(c => c.HomepageOrder).ThenBy(c => c.Name).ToListAsync();
        var studentCounts = await Db.Students.AsNoTracking()
            .Where(s => s.Status == PersonStatus.Active)
            .GroupBy(s => s.CourseId)
            .Select(g => new { g.Key, N = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.N);
        var subjectCounts = await Db.Subjects.AsNoTracking()
            .GroupBy(s => s.CourseId)
            .Select(g => new { g.Key, N = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.N);
        var appCounts = await Db.Admissions.AsNoTracking()
            .Where(a => a.CourseId != null)
            .GroupBy(a => a.CourseId!.Value)
            .Select(g => new { g.Key, N = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.N);

        var seatSummaries = await Svc<AdmissionSeatService>().GetSeatSummariesAsync();
        var seatMap = seatSummaries.ToDictionary(s => s.CourseId);

        ViewBag.Q = q;
        ViewBag.Status = statusFilter;
        ViewBag.DepartmentId = deptId;
        ViewBag.Level = levelFilter;
        ViewBag.Departments = await Db.Departments.AsNoTracking().OrderBy(x => x.Name).ToListAsync();
        ViewBag.Levels = await Db.Courses.AsNoTracking().Select(c => c.DegreeLevel).Distinct().OrderBy(x => x).ToListAsync();
        ViewBag.StudentCounts = studentCounts;
        ViewBag.SubjectCounts = subjectCounts;
        ViewBag.AppCounts = appCounts;
        ViewBag.SeatMap = seatMap;
        return View("~/Areas/Admin/Views/Courses/Index.cshtml", courses);
    }

    public override async Task<IActionResult> Details(int id)
    {
        var c = await Db.Courses.AsNoTracking().Include(x => x.Department).FirstOrDefaultAsync(x => x.Id == id);
        if (c == null) return NotFound();

        ViewBag.ActiveStudents = await Db.Students.AsNoTracking().CountAsync(s => s.CourseId == id && s.Status == PersonStatus.Active);
        ViewBag.TotalStudents = await Db.Students.AsNoTracking().CountAsync(s => s.CourseId == id);
        ViewBag.Subjects = await Db.Subjects.AsNoTracking().Include(s => s.Semester).Include(s => s.Teacher).Where(s => s.CourseId == id).OrderBy(s => s.Semester!.Number).ThenBy(s => s.Code).ToListAsync();
        ViewBag.AdmissionsCount = await Db.Admissions.AsNoTracking().CountAsync(a => a.CourseId == id);
        ViewBag.SessionPrograms = await Db.AdmissionSessionPrograms.AsNoTracking().Include(p => p.AdmissionSessionCycle).Where(p => p.CourseId == id).OrderByDescending(p => p.AdmissionSessionCycleId).ToListAsync();
        ViewBag.SeatSummaries = await Svc<AdmissionSeatService>().GetSeatSummariesAsync(courseId: id);
        return View("~/Areas/Admin/Views/Courses/Details.cshtml", c);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var c = await Db.Courses.FindAsync(id);
        if (c == null) return NotFound();
        c.IsActive = !c.IsActive;
        c.ShowOnHomepage = c.IsActive && !c.IsArchived;
        if (!c.IsActive) c.IsAdmissionOpen = false;
        await SyncSessionProgramAdmissionAsync(c);
        await Db.SaveChangesAsync();
        Svc<SiteService>().Invalidate();
        await Audit.LogAsync("ToggleActive", "Course", $"{c.Code} ({c.Name}) IsActive={c.IsActive}");
        TempData["Success"] = c.IsActive
            ? $"{c.Name} activated and visible in the catalog."
            : $"{c.Name} deactivated (existing historical data preserved).";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleAdmissionOpen(int id)
    {
        var c = await Db.Courses.FindAsync(id);
        if (c == null) return NotFound();
        if (c.IsArchived || !c.IsActive)
        {
            TempData["Error"] = $"Activate and unarchive {c.Name} before opening admissions.";
            return RedirectToAction(nameof(Index));
        }
        c.IsAdmissionOpen = !c.IsAdmissionOpen;
        await SyncSessionProgramAdmissionAsync(c);
        await Db.SaveChangesAsync();
        Svc<SiteService>().Invalidate();
        await Audit.LogAsync("ToggleAdmissionOpen", "Course", $"{c.Code} ({c.Name}) IsAdmissionOpen={c.IsAdmissionOpen}");
        TempData["Success"] = c.IsAdmissionOpen
            ? $"Admissions opened for {c.Name}."
            : $"Admissions closed for {c.Name}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleArchive(int id)
    {
        var c = await Db.Courses.FindAsync(id);
        if (c == null) return NotFound();
        c.IsArchived = !c.IsArchived;
        if (c.IsArchived)
        {
            c.IsActive = false;
            c.IsAdmissionOpen = false;
            c.ShowOnHomepage = false;
        }
        else
        {
            c.IsActive = true;
            c.ShowOnHomepage = true;
        }
        await SyncSessionProgramAdmissionAsync(c);
        await Db.SaveChangesAsync();
        Svc<SiteService>().Invalidate();
        await Audit.LogAsync("ToggleArchive", "Course", $"{c.Code} ({c.Name}) IsArchived={c.IsArchived}");
        TempData["Success"] = c.IsArchived
            ? $"{c.Name} archived safely. Existing students, admissions, and merit history remain untouched."
            : $"{c.Name} restored from archive.";
        return RedirectToAction(nameof(Index));
    }

    public override async Task<IActionResult> Delete(int id)
    {
        var c = await Db.Courses.FindAsync(id);
        if (c == null) return NotFound();

        var refs = new List<string>();
        var stuCount = await Db.Students.IgnoreQueryFilters().CountAsync(s => s.CourseId == id);
        if (stuCount > 0) refs.Add($"{stuCount} student(s)");
        var admCount = await Db.Admissions.IgnoreQueryFilters().CountAsync(a => a.CourseId == id);
        if (admCount > 0) refs.Add($"{admCount} application(s)");
        var subCount = await Db.Subjects.IgnoreQueryFilters().CountAsync(s => s.CourseId == id);
        if (subCount > 0) refs.Add($"{subCount} subject(s)");
        var meritCount = await Db.MeritListRounds.IgnoreQueryFilters().CountAsync(m => m.CourseId == id);
        if (meritCount > 0) refs.Add($"{meritCount} merit round(s)");

        if (refs.Count > 0)
        {
            TempData["Error"] = $"Safe Delete prevented: {c.Name} is referenced by {string.Join(", ", refs)}. Use Archive or Deactivate instead so historical academic and admission records remain intact.";
            return RedirectToAction(nameof(Index));
        }

        var cfgRows = await Db.AdmissionSessionPrograms.Where(p => p.CourseId == id).ToListAsync();
        foreach (var cfg in cfgRows) cfg.IsDeleted = true;
        c.IsDeleted = true;
        c.IsActive = false;
        c.IsAdmissionOpen = false;
        c.ShowOnHomepage = false;
        await Db.SaveChangesAsync();
        Svc<SiteService>().Invalidate();
        await Audit.LogAsync("SafeDelete", "Course", $"Deleted unused program {c.Code} ({c.Name})");
        TempData["Success"] = $"Unused program {c.Name} was safely removed.";
        return RedirectToAction(nameof(Index));
    }

    protected override async Task AfterSaveAsync(Course e, bool isNew)
    {
        // Automatically register new active program in any Open Admission Session Cycle if absent
        if (e.IsActive && !e.IsArchived)
        {
            var openCycles = await Db.AdmissionSessionCycles
                .Where(c => c.Status == AdmissionSessionStatus.Open || c.Status == AdmissionSessionStatus.Draft)
                .ToListAsync();
            var cats = await Db.AdmissionCategories.Where(c => c.IsActive).ToListAsync();
            var defaultSeats = int.TryParse(Svc<SiteService>().Get("AdmissionDefaultTotalSeats", "30"), out var ds) ? ds : 30;
            foreach (var cyc in openCycles)
            {
                var existingProg = await Db.AdmissionSessionPrograms
                    .FirstOrDefaultAsync(p => p.AdmissionSessionCycleId == cyc.Id && p.CourseId == e.Id);
                if (existingProg == null)
                {
                    Db.AdmissionSessionPrograms.Add(new AdmissionSessionProgram
                    {
                        AdmissionSessionCycleId = cyc.Id,
                        CourseId = e.Id,
                        TotalSeats = defaultSeats,
                        IsEnabled = e.IsAdmissionOpen
                    });
                    foreach (var cat in cats)
                    {
                        if (!await Db.SeatQuotas.AnyAsync(q => q.AdmissionSessionCycleId == cyc.Id && q.CourseId == e.Id && q.AdmissionCategoryId == cat.Id))
                        {
                            Db.SeatQuotas.Add(new SeatQuota
                            {
                                AdmissionSessionCycleId = cyc.Id,
                                CourseId = e.Id,
                                AdmissionCategoryId = cat.Id,
                                AllocatedSeats = (int)Math.Round(defaultSeats * cat.DefaultSeatPercentage / 100m),
                                IsVisible = true
                            });
                        }
                    }
                }
            }
        }
        await SyncSessionProgramAdmissionAsync(e);
        await Db.SaveChangesAsync();
        Svc<SiteService>().Invalidate();
    }

    /// <summary>Keeps session intake flags and parent department open state synchronized with Course.IsAdmissionOpen.</summary>
    private async Task SyncSessionProgramAdmissionAsync(Course c)
    {
        bool openState = c.IsAdmissionOpen && c.IsActive && !c.IsArchived;
        var cycleProgs = await Db.AdmissionSessionPrograms
            .Include(p => p.AdmissionSessionCycle)
            .Where(p => p.CourseId == c.Id && p.AdmissionSessionCycle != null && p.AdmissionSessionCycle.Status != AdmissionSessionStatus.Closed)
            .ToListAsync();
        foreach (var cp in cycleProgs)
            cp.IsEnabled = openState;

        var dept = await Db.Departments.FindAsync(c.DepartmentId);
        if (dept != null && dept.IsActive)
        {
            if (openState)
            {
                dept.IsAdmissionOpen = true;
            }
            else
            {
                bool anyOtherOpen = await Db.Courses.AnyAsync(x => x.DepartmentId == c.DepartmentId && x.Id != c.Id && x.IsActive && !x.IsArchived && x.IsAdmissionOpen);
                if (!anyOtherOpen)
                    dept.IsAdmissionOpen = false;
            }
        }
    }

    protected override async Task<string?> ValidateAsync(Course e, bool isNew)
    {
        if (!string.IsNullOrWhiteSpace(e.NewDepartmentName))
        {
            var dName = e.NewDepartmentName.Trim();
            var existing = await Db.Departments.FirstOrDefaultAsync(d => EF.Functions.ILike(d.Name, dName));
            if (existing == null)
            {
                var letters = new string(dName.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
                var baseCode = letters.Length >= 3 ? letters[..Math.Min(5, letters.Length)] : (letters + "DEPT")[..4];
                var code = baseCode; int k = 1;
                while (await Db.Departments.IgnoreQueryFilters().AnyAsync(d => d.Code == code)) code = $"{baseCode}{++k}";
                existing = new Department { Name = dName, Code = code, Description = $"Department of {dName}" };
                Db.Departments.Add(existing);
                await Db.SaveChangesAsync();
            }
            e.DepartmentId = existing.Id;
        }
        if (e.DepartmentId <= 0) return "Please select a Department or type a New Department name (e.g. Urdu).";
        if (await Db.Courses.AnyAsync(c => c.Code == e.Code && c.Id != e.Id)) return "A program with this code already exists.";
        return null;
    }
}

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class SubjectsController : CrudController<Subject>
{
    protected override string Title => "Subjects";
    protected override string SearchPlaceholder => "Search by subject code, name, program, or teacher...";
    protected override string[]? ListProps => new[] { "Code", "Name", "CreditHours", "CourseId", "SemesterId", "TeacherId" };

    protected override async Task<List<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem>> FilterOptionsAsync(string name, Type principal)
    {
        if (name == "TeacherId")
        {
            var tq = Db.Teachers.AsNoTracking().Include(t => t.Department).Where(t => t.Status == PersonStatus.Active);
            if (int.TryParse(Request.Query["DepartmentId"].ToString(), out var did) && did > 0)
            {
                var deptTeacherIds = await TeacherDepartmentHelper.GetTeacherIdsForDepartmentAsync(Db, did);
                tq = tq.Where(t => deptTeacherIds.Contains(t.Id));
            }
            return await tq.OrderBy(t => t.FullName)
                .Select(t => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem(t.Department != null ? $"{t.FullName} ({t.Department.Code})" : t.FullName, t.Id.ToString()))
                .ToListAsync();
        }
        return await base.FilterOptionsAsync(name, principal);
    }

    protected override async Task<string?> ValidateAsync(Subject e, bool isNew)
    {
        if (!isNew && e.TeacherId.HasValue)
        {
            var conflicts = await TimetableBulk.CheckSubjectTeacherTransferConflictsAsync(Db, e.Id, e.TeacherId.Value);
            if (conflicts.Count > 0)
                return "Schedule Conflict Detected — Transfer Cancelled: " + string.Join(" | ", conflicts);
        }
        return await base.ValidateAsync(e, isNew);
    }

    public override async Task<IActionResult> Index(string? q, string? sort, string? dir, int page = 1, string? export = null, bool deleted = false)
    {
        return await base.Index(q, sort, dir, page, export);
    }

    protected override async Task AfterSaveAsync(Subject e, bool isNew)
    {
        if (e.TeacherId.HasValue)
        {
            await TimetableBulk.SynchronizeSubjectTeacherAsync(Db, e.Id, e.TeacherId.Value);
            await TeacherAssignmentNotifier.NotifyAsync(Db, e.TeacherId.Value, e.Id, "Admin");
        }
    }
}

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class AcademicSessionsController : CrudController<AcademicSession>
{
    protected override string Title => "Academic Sessions";
    protected override string[]? ListProps => new[] { "Name", "StartDate", "EndDate", "IsCurrent", "IsActive" };
    protected override List<RowAction> RowActions => new()
    {
        new("Set Current", "ToggleCurrent", "bi-star", "btn-outline-primary", true, WhenKey: "IsCurrent", WhenValue: "No"),
        new("Current Session", "ToggleCurrent", "bi-star-fill", "btn-success", true, WhenKey: "IsCurrent", WhenValue: "Yes"),
        new("Disable / Hide", "ToggleActive", "bi-eye-slash", "btn-outline-warning", true, WhenKey: "IsActive", WhenValue: "Yes"),
        new("Enable / Show", "ToggleActive", "bi-eye", "btn-success", true, WhenKey: "IsActive", WhenValue: "No"),
    };
    protected override Task<string?> ValidateAsync(AcademicSession e, bool isNew) =>
        Task.FromResult<string?>(e.EndDate <= e.StartDate ? "End date must be after the start date." : null);
    protected override async Task AfterSaveAsync(AcademicSession e, bool isNew)
    {
        if (!e.IsCurrent) return;
        foreach (var o in await Db.AcademicSessions.Where(s => s.Id != e.Id && s.IsCurrent).ToListAsync()) o.IsCurrent = false;
        await Db.SaveChangesAsync();
        Svc<SiteService>().Invalidate();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleCurrent(int id)
    {
        var s = await Db.AcademicSessions.FindAsync(id);
        if (s == null) return NotFound();
        foreach (var o in await Db.AcademicSessions.Where(x => x.Id != id && x.IsCurrent).ToListAsync()) o.IsCurrent = false;
        s.IsCurrent = true;
        s.IsActive = true;
        await Db.SaveChangesAsync();
        Svc<SiteService>().Invalidate();
        await Audit.LogAsync("SetCurrentSession", "AcademicSession", $"{s.Name} set as Current Session");
        TempData["Success"] = $"Academic Session '{s.Name}' is now set as the Current Session.";
        return BackToIndexWithState();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var s = await Db.AcademicSessions.FindAsync(id);
        if (s == null) return NotFound();
        s.IsActive = !s.IsActive;
        await Db.SaveChangesAsync();
        Svc<SiteService>().Invalidate();
        await Audit.LogAsync("ToggleSessionActive", "AcademicSession", $"{s.Name} IsActive={s.IsActive}");
        TempData["Success"] = s.IsActive ? $"Session '{s.Name}' enabled and visible." : $"Session '{s.Name}' disabled/hidden.";
        return BackToIndexWithState();
    }
}

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class SemestersController : CrudController<Semester>
{
    protected override string Title => "Semesters";
    protected override string DefaultSort => "Number";
    protected override string[]? ListProps => new[] { "Number", "Name", "AcademicSessionId", "IsCurrent" };
    protected override List<RowAction> RowActions => new()
    {
        new("Set Current", "ToggleCurrent", "bi-star", "btn-outline-primary", true, WhenKey: "IsCurrent", WhenValue: "No"),
        new("Current Semester", "ToggleCurrent", "bi-star-fill", "btn-success", true, WhenKey: "IsCurrent", WhenValue: "Yes"),
    };
    protected override async Task AfterSaveAsync(Semester e, bool isNew)
    {
        if (!e.IsCurrent) return;
        foreach (var o in await Db.Semesters.Where(s => s.Id != e.Id && s.IsCurrent).ToListAsync()) o.IsCurrent = false;
        await Db.SaveChangesAsync();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleCurrent(int id)
    {
        var s = await Db.Semesters.FindAsync(id);
        if (s == null) return NotFound();
        foreach (var o in await Db.Semesters.Where(x => x.Id != id && x.IsCurrent).ToListAsync()) o.IsCurrent = false;
        s.IsCurrent = true;
        await Db.SaveChangesAsync();
        await Audit.LogAsync("SetCurrentSemester", "Semester", $"{s.Name} set as Current Semester");
        TempData["Success"] = $"'{s.Name}' is now set as the Current Semester.";
        return BackToIndexWithState();
    }
}

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class SectionsController : CrudController<Section> { protected override string Title => "Sections"; }

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class ClassroomsController : CrudController<Classroom> { protected override string Title => "Classrooms"; }

// ======================= People =======================
[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class StudentsController : CrudController<Student>
{
    protected override string Title => "Students";
    protected override bool CanChangeStudentStatus => true;
    protected override bool ShowRecycleBinRetention => true;
    protected override string DefaultSort => "RollNo";
    protected override string[]? ExcludeFilters => new[] { "CourseId", "SectionId" };
    protected override string[]? ListProps => new[] { "RollNo", "RegistrationNo", "FullName", "FatherName", "Gender", "DepartmentId", "CourseId", "SemesterId", "AcademicSessionId", "Status" };
    protected override List<RowAction> RowActions => new()
    {
        new("Update Status", "UpdateStatus", "bi-person-gear", "btn-outline-warning"),
        new("Struck Off", "StruckOff", "bi-person-slash", "btn-outline-danger", true, "Mark this student as Struck Off due to 10+ days absence?", "Status", "Active"),
        new("Re-Admit", "ReAdmit", "bi-person-check", "btn-outline-success", true, "Restore this Struck-Off student back to Active status?", "Status", "!Active"),
        new("Attendance", "Index", "bi-calendar-check", Controller: "Attendance", IdParam: "StudentId"),
        new("Fees", "Index", "bi-cash", Controller: "StudentFees", IdParam: "StudentId"),
        new("Reset password", "ResetPassword", "bi-key", "btn-outline-warning", true, "Reset this student's password to the default?")
    };

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> StruckOff(int id)
    {
        var st = await Svc<AttendanceService>().SetStudentStruckOffAsync(id, true, $"Admin ({User.Identity?.Name})");
        if (st == null) return NotFound();
        await Audit.LogAsync("StruckOff", "Student", $"{st.RollNo} - {st.FullName} marked Struck Off by Admin");
        TempData["Success"] = $"{st.FullName} marked Struck Off. Visible to Student, Teacher, HOD & Admin.";
        return BackToIndexWithState();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReAdmit(int id)
    {
        var st = await Svc<AttendanceService>().SetStudentStruckOffAsync(id, false, $"Admin ({User.Identity?.Name})");
        if (st == null) return NotFound();
        await Audit.LogAsync("ReAdmit", "Student", $"{st.RollNo} - {st.FullName} re-admitted by Admin");
        TempData["Success"] = $"{st.FullName} restored to Active status.";
        return BackToIndexWithState();
    }

    public override async Task<IActionResult> Details(int id)
    {
        var vm = await Svc<AdmissionService>().BuildStudent360Async(id, AreaName, CanEdit);
        return vm == null ? NotFound() : View("~/Views/Shared/Students/Details360.cshtml", vm);
    }

    public async Task<IActionResult> Transcript(int id, [FromQuery] int[]? sem)
    {
        var vm = await Svc<ExamService>().BuildTranscriptAsync(id, "Admin", sem);
        return vm == null ? NotFound() : View("~/Views/Shared/Transcript.cshtml", vm);
    }
    protected override async Task OnCreatedDefaults(Student e) => e.AcademicSessionId = (await Db.AcademicSessions.FirstOrDefaultAsync(s => s.IsCurrent))?.Id;
    protected override async Task<string?> ValidateAsync(Student e, bool isNew)
    {
        if (!string.IsNullOrWhiteSpace(e.NewSessionName))
        {
            var sName = e.NewSessionName.Trim();
            var ses = await Db.AcademicSessions.FirstOrDefaultAsync(s => EF.Functions.ILike(s.Name, sName));
            if (ses == null)
            {
                var y = DateTime.Today.Year;
                var parts = sName.Split('-', StringSplitOptions.TrimEntries);
                int y1 = parts.Length > 0 && int.TryParse(parts[0], out var py1) ? py1 : y;
                int y2 = parts.Length > 1 && int.TryParse(parts[1].Length == 2 ? y1.ToString()[..2] + parts[1] : parts[1], out var py2) ? py2 : y1 + 4;
                ses = new AcademicSession { Name = sName, StartDate = new DateOnly(y1, 9, 1), EndDate = new DateOnly(y2, 6, 30) };
                Db.AcademicSessions.Add(ses);
                await Db.SaveChangesAsync();
            }
            e.AcademicSessionId = ses.Id;
        }
        var dept = await Db.Departments.AsNoTracking().FirstOrDefaultAsync(d => d.Id == e.DepartmentId);
        if (dept == null || !dept.IsActive) return "Cannot assign student to a missing or inactive department.";
        if (!string.IsNullOrWhiteSpace(e.RegistrationNo) && await Db.Students.AnyAsync(s => s.RegistrationNo == e.RegistrationNo && s.Id != e.Id))
            return "This registration number is already assigned to another student.";
        if (!string.IsNullOrWhiteSpace(e.Cnic) && await Db.Students.AnyAsync(s => s.Cnic == e.Cnic && s.Id != e.Id))
            return "A student with this CNIC / B-Form number already exists.";
        if (!string.IsNullOrWhiteSpace(e.Email))
        {
            var emailTrim = e.Email.Trim().ToLowerInvariant();
            if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(emailTrim))
                return "The provided email address format is invalid.";
            var um = Svc<UserManager<ApplicationUser>>();
            var existingUserWithEmail = await um.FindByEmailAsync(emailTrim);
            if (existingUserWithEmail != null && (e.UserId == null || existingUserWithEmail.Id != e.UserId))
                return "This email address is already registered to another user account in the system.";
        }
        if (e.DateOfBirth > DateOnly.FromDateTime(DateTime.Today)) return "Date of birth cannot be in the future.";
        // The department decides which HOD / teachers see this student, so program and department must match
        var courseDept = await Db.Courses.Where(c => c.Id == e.CourseId).Select(c => (int?)c.DepartmentId).FirstOrDefaultAsync();
        if (courseDept != null && courseDept != e.DepartmentId) return "The selected Program does not belong to the selected Department. Please choose a program of the same department.";
        if (e.SectionId.HasValue)
        {
            var secDept = await Db.Sections.Where(s => s.Id == e.SectionId.Value).Select(s => (int?)s.DepartmentId).FirstOrDefaultAsync();
            if (secDept != null && secDept != e.DepartmentId) e.SectionId = null;
        }
        return null;
    }
    protected override async Task BeforeSaveAsync(Student e, bool isNew)
    {
        if (string.IsNullOrWhiteSpace(e.RegistrationNo)) e.RegistrationNo = await Svc<NumberService>().NextRegistrationNoAsync();
    }
    protected override async Task AfterSaveAsync(Student e, bool isNew)
    {
        var um = Svc<UserManager<ApplicationUser>>();
        if (e.UserId == null)
        {
            var (u, err) = await Svc<AccountProvisioner>().CreateAsync(e.RegistrationNo!, e.Email ?? "", e.FullName, Roles.Student);
            if (u != null)
            {
                u.IsActive = e.Status == PersonStatus.Active;
                await um.UpdateAsync(u);
                e.UserId = u.Id;
                await Db.SaveChangesAsync();
            }
            else TempData["Error"] = "Student saved but login account could not be created: " + err;
        }
        else
        {
            var u = await um.FindByIdAsync(e.UserId);
            if (u != null)
            {
                u.IsActive = e.Status == PersonStatus.Active;
                u.FullName = e.FullName;
                if (!string.IsNullOrWhiteSpace(e.Phone) && u.PhoneNumber != e.Phone)
                {
                    u.PhoneNumber = e.Phone;
                }
                if (!string.IsNullOrWhiteSpace(e.Email))
                {
                    var cleanEmail = e.Email.Trim().ToLowerInvariant();
                    if (!string.Equals(u.Email, cleanEmail, StringComparison.OrdinalIgnoreCase))
                    {
                        var setEmailRes = await um.SetEmailAsync(u, cleanEmail);
                        if (!setEmailRes.Succeeded)
                        {
                            TempData["Error"] = "Student details updated, but email could not be synchronized with Identity: " + string.Join("; ", setEmailRes.Errors.Select(x => x.Description));
                        }
                    }
                }
                await um.UpdateAsync(u);
                await um.UpdateSecurityStampAsync(u);
            }
        }
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(int id, string? returnUrl = null)
    {
        var s = await Db.Students.FindAsync(id);
        var um = Svc<UserManager<ApplicationUser>>();
        var u = s?.UserId == null ? null : await um.FindByIdAsync(s.UserId);
        if (u == null)
        {
            TempData["Error"] = "No login account for this student.";
            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
            return BackToIndexWithState();
        }
        var token = await um.GeneratePasswordResetTokenAsync(u);
        var resetRes = await um.ResetPasswordAsync(u, token, AccountProvisioner.DefaultPassword);
        if (!resetRes.Succeeded)
        {
            TempData["Error"] = "Password reset failed: " + string.Join("; ", resetRes.Errors.Select(e => e.Description));
            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
            return BackToIndexWithState();
        }
        var linkedApps = await Db.Admissions.Where(a => a.StudentId == s!.Id || a.RegistrationNo == s.RegistrationNo).ToListAsync();
        foreach (var app in linkedApps) app.InitialPortalPassword = AccountProvisioner.DefaultPassword;
        if (linkedApps.Count > 0) await Db.SaveChangesAsync();
        await Audit.LogAsync("ResetPassword", "Student", $"Reset password for {u.UserName}");
        TempData["Success"] = $"Password reset to the default ({AccountProvisioner.DefaultPassword}) and updated on applicant portal tracker.";
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
        return BackToIndexWithState();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleUserAccount(int id, string? returnUrl = null)
    {
        var s = await Db.Students.FindAsync(id);
        if (s == null) return NotFound();
        var um = Svc<UserManager<ApplicationUser>>();
        var u = s.UserId == null ? null : await um.FindByIdAsync(s.UserId);
        if (u == null)
        {
            TempData["Error"] = "No linked portal account found for this student.";
            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
            return BackToIndexWithState();
        }

        u.IsActive = !u.IsActive;
        u.IsApproved = u.IsActive;
        var r = await um.UpdateAsync(u);
        if (r.Succeeded)
        {
            await um.UpdateSecurityStampAsync(u);
            if (u.IsActive && s.Status != PersonStatus.Active)
            {
                s.Status = PersonStatus.Active;
                await Db.SaveChangesAsync();
            }
            else if (!u.IsActive && s.Status == PersonStatus.Active)
            {
                s.Status = PersonStatus.Inactive;
                await Db.SaveChangesAsync();
            }
            await Audit.LogAsync("ToggleUserAccount", "Student", $"Portal account for {s.FullName} ({u.UserName}) is now {(u.IsActive ? "Active" : "Disabled")}");
            TempData["Success"] = $"Portal login account for {s.FullName} is now {(u.IsActive ? "Activated" : "Deactivated")}.";
        }
        else
        {
            TempData["Error"] = "Failed to update account status: " + string.Join("; ", r.Errors.Select(e => e.Description));
        }

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
        return BackToIndexWithState();
    }
    protected override async Task AfterBulkDeleteAsync(List<Student> deleted)
    {
        var um = Svc<UserManager<ApplicationUser>>();
        foreach (var st in deleted.Where(x => x.UserId != null))
        {
            var u = await um.FindByIdAsync(st.UserId!);
            if (u != null) { u.IsActive = false; await um.UpdateAsync(u); await um.UpdateSecurityStampAsync(u); }
        }
    }
    protected override async Task AfterRestoreAsync(Student e)
    {
        if (e.UserId != null)
        {
            var um = Svc<UserManager<ApplicationUser>>();
            var u = await um.FindByIdAsync(e.UserId);
            if (u != null) { u.IsActive = e.Status == PersonStatus.Active; await um.UpdateAsync(u); }
        }
    }
    protected override Task<(bool handled, string? error)> PermanentDeleteEntityAsync(Student e)
        => Svc<RecycleBinService>().PermanentlyDeleteStudentAsync(e.Id);
    [HttpPost, ValidateAntiForgeryToken]
    public override async Task<IActionResult> Delete(int id)
    {
        var s = await Db.Students.FindAsync(id);
        var r = await base.Delete(id);
        if (s?.UserId != null) { var um = Svc<UserManager<ApplicationUser>>(); var u = await um.FindByIdAsync(s.UserId); if (u != null) { u.IsActive = false; await um.UpdateAsync(u); await um.UpdateSecurityStampAsync(u); } }
        return r;
    }
}

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class TeachersController : CrudController<Teacher>
{
    protected override string Title => "Teachers";
    protected override bool ShowRecycleBinRetention => true;
    protected override string SearchPlaceholder => "Search by teacher ID, name, email, phone, or department...";
    protected override string[]? ExcludeFilters => new[] { "Status" };
    protected override string[]? ListProps => new[] { "TeacherCode", "FullName", "Email", "Phone", "Designation", "Qualification", "DepartmentId", "Status" };
    private Dictionary<int, List<string>>? _teachingDeptsCache;

    protected override string DisplayCell(System.Reflection.PropertyInfo p, Teacher e, Dictionary<string, Microsoft.EntityFrameworkCore.Metadata.IForeignKey> fks)
    {
        if (p.Name == "DepartmentId")
        {
            _teachingDeptsCache ??= BuildTeachingDeptsMap();
            var primary = base.DisplayCell(p, e, fks);
            if (_teachingDeptsCache.TryGetValue(e.Id, out var depts) && depts.Count > 1)
                return $"{primary} (Teaches in {depts.Count} Depts: {string.Join(", ", depts)})";
            return primary;
        }
        return base.DisplayCell(p, e, fks);
    }

    private Dictionary<int, List<string>> BuildTeachingDeptsMap()
    {
        var deptNameLookup = Db.Departments.AsNoTracking().Where(d => d.IsActive).ToDictionary(d => d.Id, d => d.Name);
        var map = new Dictionary<int, HashSet<string>>();
        void Add(int tid, string? dept)
        {
            if (string.IsNullOrWhiteSpace(dept)) return;
            if (!map.TryGetValue(tid, out var set)) map[tid] = set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            set.Add(dept);
        }
        foreach (var t in Db.Teachers.AsNoTracking().Select(x => new { x.Id, x.DepartmentId, x.AdditionalDepartmentIds }).ToList())
        {
            foreach (var did in TeacherDepartmentHelper.ParseIds(t.AdditionalDepartmentIds, t.DepartmentId))
                if (deptNameLookup.TryGetValue(did, out var dname)) Add(t.Id, dname);
        }
        foreach (var row in Db.Subjects.AsNoTracking().Where(s => s.TeacherId != null && s.Course != null && s.Course.Department != null)
            .Select(s => new { Tid = s.TeacherId!.Value, Dept = s.Course!.Department!.Name }).ToList())
            Add(row.Tid, row.Dept);
        foreach (var row in Db.Timetables.AsNoTracking().Where(t => t.Subject != null && t.Subject.Course != null && t.Subject.Course.Department != null && (t.Subject.TeacherId == null || t.Subject.TeacherId == t.TeacherId))
            .Select(t => new { Tid = t.TeacherId, Dept = t.Subject!.Course!.Department!.Name }).ToList())
            Add(row.Tid, row.Dept);
        return map.ToDictionary(kv => kv.Key, kv => kv.Value.OrderBy(x => x).ToList());
    }
    protected override List<RowAction> RowActions => new()
    {
        new("Subjects & Classes", "Details", "bi-book", "btn-outline-primary"),
        new("Timetable", "Index", "bi-clock", "btn-outline-info", Controller: "Timetables", IdParam: "teacherId"),
        new("Reset password", "ResetPassword", "bi-key", "btn-outline-warning", true, "Reset this teacher's password to the default?")
    };

    public override async Task<IActionResult> Details(int id)
    {
        var schedSvc = Svc<TeacherScheduleService>();
        var vm = await schedSvc.GetTeacherScheduleAsync(id, AreaName);
        if (vm != null)
        {
            ViewBag.AllDepartments = await Db.Departments.AsNoTracking().Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync();
            return View("~/Views/Shared/Subjects/TeacherSchedule.cshtml", vm);
        }
        return await base.Details(id);
    }

    protected override async Task BeforeSaveAsync(Teacher e, bool isNew)
    {
        if (string.IsNullOrWhiteSpace(e.TeacherCode))
            e.TeacherCode = await Svc<NumberService>().NextTeacherCodeAsync();
    }

    protected override async Task<string?> ValidateAsync(Teacher e, bool isNew)
    {
        var dept = await Db.Departments.AsNoTracking().FirstOrDefaultAsync(d => d.Id == e.DepartmentId);
        if (dept == null || !dept.IsActive) return "Cannot assign teacher to a missing or inactive department.";
        var dupEmail = await Db.Teachers.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(t => t.Email == e.Email && t.Id != e.Id);
        if (dupEmail != null)
            return dupEmail.IsDeleted
                ? "A deleted teacher with this email is currently in the Recycle Bin. Please restore or permanently delete that record first."
                : "A teacher with this email already exists.";
        if (!string.IsNullOrWhiteSpace(e.TeacherCode) && await Db.Teachers.IgnoreQueryFilters().AnyAsync(t => t.TeacherCode == e.TeacherCode && t.Id != e.Id))
            return "A teacher with this Teacher ID already exists.";
        if (!string.IsNullOrWhiteSpace(e.InitialPassword))
        {
            var pwd = e.InitialPassword.Trim();
            if (pwd.Length < 8 || !pwd.Any(char.IsUpper) || !pwd.Any(char.IsLower) || !pwd.Any(char.IsDigit))
                return "Portal Login Password must be at least 8 characters and include uppercase, lowercase, and a digit (e.g. Teach@2026).";
        }
        return null;
    }

    protected override async Task AfterSaveAsync(Teacher e, bool isNew)
    {
        var um = Svc<UserManager<ApplicationUser>>();
        var customPwd = string.IsNullOrWhiteSpace(e.InitialPassword) ? null : e.InitialPassword.Trim();
        if (e.UserId == null)
        {
            var (u, err) = await Svc<AccountProvisioner>().CreateAsync(e.Email, e.Email, e.FullName, Roles.Teacher, customPwd);
            if (u != null)
            {
                u.IsActive = e.Status == PersonStatus.Active;
                await um.UpdateAsync(u);
                if (customPwd != null)
                {
                    await um.RemovePasswordAsync(u);
                    await um.AddPasswordAsync(u, customPwd);
                }
                e.UserId = u.Id;
                await Db.SaveChangesAsync();
                TempData["Info"] = $"Teacher login credentials — Username: {u.UserName} | Password: {customPwd ?? AccountProvisioner.DefaultPassword}";
            }
            else TempData["Error"] = "Teacher saved but login account could not be created: " + err;
        }
        else
        {
            var u = await um.FindByIdAsync(e.UserId);
            if (u != null)
            {
                u.IsActive = e.Status == PersonStatus.Active;
                u.FullName = e.FullName;
                if (!string.IsNullOrWhiteSpace(e.Phone) && u.PhoneNumber != e.Phone)
                {
                    u.PhoneNumber = e.Phone;
                }
                if (!string.IsNullOrWhiteSpace(e.Email))
                {
                    var cleanEmail = e.Email.Trim().ToLowerInvariant();
                    if (!string.Equals(u.Email, cleanEmail, StringComparison.OrdinalIgnoreCase))
                    {
                        var setEmailRes = await um.SetEmailAsync(u, cleanEmail);
                        if (!setEmailRes.Succeeded)
                        {
                            TempData["Error"] = "Teacher details updated, but email could not be synchronized with Identity: " + string.Join("; ", setEmailRes.Errors.Select(x => x.Description));
                        }
                    }
                }
                await um.UpdateAsync(u);
                if (customPwd != null)
                {
                    var token = await um.GeneratePasswordResetTokenAsync(u);
                    var pwdRes = await um.ResetPasswordAsync(u, token, customPwd);
                    if (pwdRes.Succeeded)
                        TempData["Info"] = $"Updated login credentials — Username: {u.UserName} | New Password: {customPwd}";
                    else
                        TempData["Error"] = "Teacher updated, but password reset failed: " + string.Join("; ", pwdRes.Errors.Select(x => x.Description));
                }
                await um.UpdateSecurityStampAsync(u);
            }
        }

        // Keep HOD assignments valid if teacher was transferred or deactivated
        var invalidHeadDepts = await Db.Departments
            .Where(d => d.HodTeacherId == e.Id && (d.Id != e.DepartmentId || e.Status != PersonStatus.Active))
            .ToListAsync();
        if (invalidHeadDepts.Count > 0)
        {
            foreach (var d in invalidHeadDepts) d.HodTeacherId = null;
            await Db.SaveChangesAsync();
            if (e.UserId != null && !await Db.Departments.AnyAsync(d => d.HodTeacherId == e.Id))
            {
                var u = await um.FindByIdAsync(e.UserId);
                if (u != null && await um.IsInRoleAsync(u, Roles.HOD))
                {
                    await um.RemoveFromRoleAsync(u, Roles.HOD);
                    if (!await um.IsInRoleAsync(u, Roles.Teacher)) await um.AddToRoleAsync(u, Roles.Teacher);
                    await um.UpdateSecurityStampAsync(u);
                }
            }
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> TransferDepartment(int id, int newDepartmentId, string? reason)
    {
        var targetDept = await Db.Departments.FirstOrDefaultAsync(d => d.Id == newDepartmentId && d.IsActive);
        if (targetDept == null)
        {
            TempData["Error"] = "Target department was not found or is inactive.";
            return RedirectToAction(nameof(Details), new { id });
        }

        await using var tx = await Db.Database.BeginTransactionAsync();
        try
        {
            var teacher = await Db.Teachers.Include(t => t.Department).FirstOrDefaultAsync(t => t.Id == id);
            if (teacher == null) return NotFound();
            if (teacher.DepartmentId == newDepartmentId)
            {
                TempData["Info"] = "Teacher is already assigned to that department.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var oldDeptName = teacher.Department?.Name ?? $"Dept #{teacher.DepartmentId}";
            teacher.DepartmentId = newDepartmentId;

            var headedOld = await Db.Departments.Where(d => d.HodTeacherId == teacher.Id && d.Id != newDepartmentId).ToListAsync();
            foreach (var d in headedOld) d.HodTeacherId = null;

            await Db.SaveChangesAsync();

            if (headedOld.Count > 0 && teacher.UserId != null)
            {
                var um = Svc<UserManager<ApplicationUser>>();
                var u = await um.FindByIdAsync(teacher.UserId);
                if (u != null && await um.IsInRoleAsync(u, Roles.HOD))
                {
                    await um.RemoveFromRoleAsync(u, Roles.HOD);
                    if (!await um.IsInRoleAsync(u, Roles.Teacher)) await um.AddToRoleAsync(u, Roles.Teacher);
                    await um.UpdateSecurityStampAsync(u);
                }
            }

            var note = string.IsNullOrWhiteSpace(reason) ? "" : $" ({reason.Trim()})";
            Db.AuditLogs.Add(new AuditLog
            {
                UserName = User.Identity?.Name ?? "Admin",
                Action = "TeacherTransferred",
                Entity = "Teacher",
                Details = $"{teacher.TeacherCode} {teacher.FullName}: {oldDeptName} -> {targetDept.Name}{note}"
            });
            await Db.SaveChangesAsync();
            await tx.CommitAsync();

            TempData["Success"] = $"{teacher.FullName} transferred from {oldDeptName} to {targetDept.Name}. Historical attendance and exam records preserved.";
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            TempData["Error"] = "Department transfer failed and was rolled back: " + (ex.InnerException?.Message ?? ex.Message);
        }
        return RedirectToAction(nameof(Details), new { id });
    }
    private async Task DeactivateTeacherForRecycleBinAsync(Teacher t)
    {
        var headedDepts = await Db.Departments.Where(d => d.HodTeacherId == t.Id).ToListAsync();
        if (headedDepts.Count > 0)
        {
            foreach (var d in headedDepts) d.HodTeacherId = null;
            await Db.SaveChangesAsync();
        }
        if (!string.IsNullOrWhiteSpace(t.UserId))
        {
            var um = Svc<UserManager<ApplicationUser>>();
            var u = await um.FindByIdAsync(t.UserId);
            if (u != null)
            {
                u.IsActive = false;
                if (await um.IsInRoleAsync(u, Roles.HOD))
                {
                    await um.RemoveFromRoleAsync(u, Roles.HOD);
                    if (!await um.IsInRoleAsync(u, Roles.Teacher)) await um.AddToRoleAsync(u, Roles.Teacher);
                }
                await um.UpdateAsync(u);
                await um.UpdateSecurityStampAsync(u);
            }
        }
    }
    protected override async Task AfterBulkDeleteAsync(List<Teacher> deleted)
    {
        foreach (var t in deleted) await DeactivateTeacherForRecycleBinAsync(t);
    }
    protected override async Task AfterRestoreAsync(Teacher e)
    {
        if (!string.IsNullOrWhiteSpace(e.UserId))
        {
            var um = Svc<UserManager<ApplicationUser>>();
            var u = await um.FindByIdAsync(e.UserId);
            if (u != null)
            {
                u.IsActive = e.Status == PersonStatus.Active;
                await um.UpdateAsync(u);
            }
        }
    }
    protected override Task<(bool handled, string? error)> PermanentDeleteEntityAsync(Teacher e)
        => Svc<RecycleBinService>().PermanentlyDeleteTeacherAsync(e.Id);
    [HttpPost, ValidateAntiForgeryToken]
    public override async Task<IActionResult> Delete(int id)
    {
        var t = await Db.Teachers.FindAsync(id);
        var r = await base.Delete(id);
        if (t != null) await DeactivateTeacherForRecycleBinAsync(t);
        return r;
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(int id, string? returnUrl = null)
    {
        var s = await Db.Teachers.FindAsync(id);
        var um = Svc<UserManager<ApplicationUser>>();
        var u = s?.UserId == null ? null : await um.FindByIdAsync(s.UserId);
        if (u == null)
        {
            TempData["Error"] = "No login account for this teacher.";
            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
            return BackToIndexWithState();
        }
        await um.ResetPasswordAsync(u, await um.GeneratePasswordResetTokenAsync(u), AccountProvisioner.DefaultPassword);
        await Audit.LogAsync("ResetPassword", "Teacher", $"Reset password for {u.UserName}");
        TempData["Success"] = $"Password reset to the default ({AccountProvisioner.DefaultPassword}).";
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
        return BackToIndexWithState();
    }
}

// ======================= Admissions (moved to Areas/Admin/Controllers/AdmissionsController.cs) & Enrollment =======================
[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class EnrollmentsController : CrudController<Enrollment>
{
    protected override string Title => "Enrollments";
    protected override List<RowAction> ToolbarActions => new() { new("Auto-enroll all students", "AutoEnroll", "bi-magic", "btn-outline-primary", true, "Enroll every active student into the subjects of their program and semester?") };

    public override async Task<IActionResult> Index(string? q, string? sort, string? dir, int page = 1, string? export = null, bool deleted = false)
    {
        if (deleted || export is "xlsx" or "pdf")
            return await base.Index(q, sort, dir, page, export, deleted);

        int? deptId = int.TryParse(Request.Query["DepartmentId"].ToString(), out var dId) ? dId : null;
        int? courseId = int.TryParse(Request.Query["CourseId"].ToString(), out var cId) ? cId : null;
        int? semId = int.TryParse(Request.Query["SemesterId"].ToString(), out var sId) ? sId : null;
        int? sesId = int.TryParse(Request.Query["AcademicSessionId"].ToString(), out var asId) ? asId : null;
        int? subjId = int.TryParse(Request.Query["SubjectId"].ToString(), out var sbId) ? sbId : null;
        int? studentId = int.TryParse(Request.Query["StudentId"].ToString(), out var stId) ? stId : null;
        int loadedPages = int.TryParse(Request.Query["loadedPages"].ToString(), out var lp) ? Math.Max(1, lp) : 1;

        var recycleCount = await Db.Enrollments.IgnoreQueryFilters().CountAsync(e => e.IsDeleted);
        var orphanCount = await Db.Enrollments.IgnoreQueryFilters()
            .CountAsync(e => !e.IsDeleted && (e.Student == null || e.Student.IsDeleted || e.Subject == null || e.Subject.IsDeleted));

        var enQ = Db.Enrollments.AsNoTracking()
            .Where(e => e.Student != null && !e.Student.IsDeleted && e.Subject != null && !e.Subject.IsDeleted);

        if (deptId.HasValue) enQ = enQ.Where(e => e.Student!.DepartmentId == deptId.Value);
        if (courseId.HasValue) enQ = enQ.Where(e => e.Student!.CourseId == courseId.Value);
        if (semId.HasValue) enQ = enQ.Where(e => (e.Subject!.SemesterId ?? e.Student!.SemesterId) == semId.Value);
        if (sesId.HasValue) enQ = enQ.Where(e => e.AcademicSessionId == sesId.Value);
        if (subjId.HasValue) enQ = enQ.Where(e => e.SubjectId == subjId.Value);
        if (studentId.HasValue) enQ = enQ.Where(e => e.StudentId == studentId.Value);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            enQ = enQ.Where(e =>
                EF.Functions.ILike(e.Student!.FullName, $"%{term}%") ||
                (e.Student.RollNo != null && EF.Functions.ILike(e.Student.RollNo, $"%{term}%")) ||
                (e.Student.RegistrationNo != null && EF.Functions.ILike(e.Student.RegistrationNo, $"%{term}%")) ||
                EF.Functions.ILike(e.Subject!.Code, $"%{term}%") ||
                EF.Functions.ILike(e.Subject.Name, $"%{term}%"));
        }

        var totalEnrollments = await enQ.CountAsync();
        var stuIdQuery = enQ.Select(e => e.StudentId).Distinct();
        var totalStudents = await stuIdQuery.CountAsync();

        const int pageSize = 20;
        var pages = Math.Max(1, (int)Math.Ceiling(totalStudents / (double)pageSize));
        page = Math.Clamp(page, 1, pages);
        loadedPages = Math.Clamp(loadedPages, 1, pages);
        var effectiveLoaded = page == 1 && loadedPages > 1 ? loadedPages : 1;

        var studentPageQ = Db.Students.AsNoTracking()
            .Include(s => s.Department)
            .Include(s => s.Course)
            .Include(s => s.Semester)
            .Include(s => s.AcademicSession)
            .Where(s => stuIdQuery.Contains(s.Id))
            .OrderBy(s => s.FullName.Contains("(mig)") ? 2 : (s.FullName.Contains("(SR)") || s.RollNo == null || s.RollNo == "" ? 1 : 0))
            .ThenBy(s => s.RollNo)
            .ThenBy(s => s.FullName);

        var pagedStudents = effectiveLoaded > 1
            ? await studentPageQ.Take(effectiveLoaded * pageSize).ToListAsync()
            : await studentPageQ.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        var pageStudentIds = pagedStudents.Select(s => s.Id).ToHashSet();
        var enrollmentsForPage = pageStudentIds.Count == 0
            ? new List<Enrollment>()
            : await enQ.Include(e => e.Subject!).ThenInclude(sb => sb.Semester)
                .Include(e => e.AcademicSession)
                .Where(e => pageStudentIds.Contains(e.StudentId))
                .OrderBy(e => e.Subject!.Semester != null ? e.Subject.Semester.Number : 99)
                .ThenBy(e => e.Subject!.Code)
                .ToListAsync();

        var byStudent = enrollmentsForPage.GroupBy(e => e.StudentId).ToDictionary(g => g.Key, g => g.ToList());
        var groups = pagedStudents.Select(s => new StudentEnrollmentGroupVm
        {
            StudentId = s.Id,
            FullName = s.FullName,
            FatherName = s.FatherName,
            RollNo = s.RollNo,
            RegistrationNo = s.RegistrationNo,
            Status = s.Status,
            DepartmentName = s.Department?.Name ?? "-",
            CourseName = s.Course?.Name ?? "-",
            SemesterName = s.Semester?.Name ?? "-",
            SessionName = s.AcademicSession?.Name ?? "-",
            Subjects = byStudent.TryGetValue(s.Id, out var list)
                ? list.Select(e => new EnrollmentItemVm
                {
                    Id = e.Id,
                    SubjectId = e.SubjectId,
                    SubjectCode = e.Subject?.Code ?? "-",
                    SubjectName = e.Subject?.Name ?? "-",
                    SemesterNumber = e.Subject?.Semester?.Number,
                    SemesterName = e.Subject?.Semester?.Name ?? "General",
                    SessionName = e.AcademicSession?.Name ?? "-",
                    EnrolledOn = e.EnrolledOn
                }).ToList()
                : new List<EnrollmentItemVm>()
        }).ToList();

        var vm = new EnrollmentGroupedIndexVm
        {
            Q = q,
            DepartmentId = deptId,
            CourseId = courseId,
            SemesterId = semId,
            AcademicSessionId = sesId,
            SubjectId = subjId,
            StudentId = studentId,
            Page = page,
            Pages = pages,
            LoadedPages = effectiveLoaded,
            PageSize = pageSize,
            TotalStudents = totalStudents,
            TotalEnrollments = totalEnrollments,
            OrphanCount = orphanCount,
            RecycleBinCount = recycleCount,
            Groups = groups,
            Departments = await Db.Departments.AsNoTracking().Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync(),
            Courses = await Db.Courses.AsNoTracking().Where(c => c.IsActive && !c.IsArchived).OrderBy(c => c.Name).ToListAsync(),
            Semesters = await Db.Semesters.AsNoTracking().OrderBy(s => s.Number).ToListAsync(),
            Sessions = await Db.AcademicSessions.AsNoTracking().OrderByDescending(s => s.IsCurrent).ThenByDescending(s => s.StartDate).ToListAsync(),
            Subjects = await Db.Subjects.AsNoTracking().OrderBy(s => s.Code).ToListAsync()
        };

        return View("~/Areas/Admin/Views/Enrollments/Index.cshtml", vm);
    }

    protected override async Task<string?> ValidateAsync(Enrollment e, bool isNew)
    {
        var dup = await Db.Enrollments.AnyAsync(x => x.StudentId == e.StudentId && x.SubjectId == e.SubjectId && x.AcademicSessionId == e.AcademicSessionId && x.Id != e.Id);
        if (dup) return "This student is already enrolled in the selected subject for this academic session.";
        return null;
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EnrollStudentSubjects(int studentId, string? returnUrl = null)
    {
        var s = await Db.Students.FirstOrDefaultAsync(x => x.Id == studentId);
        if (s == null) return NotFound();
        var sessionId = s.AcademicSessionId ?? (await Db.AcademicSessions.FirstOrDefaultAsync(x => x.IsCurrent))?.Id;
        var subjects = await Db.Subjects.Where(x => x.CourseId == s.CourseId && (x.SemesterId == null || x.SemesterId == s.SemesterId)).ToListAsync();
        var existing = await Db.Enrollments.Where(e => e.StudentId == studentId && e.AcademicSessionId == sessionId).Select(e => e.SubjectId).ToHashSetAsync();
        int n = 0;
        foreach (var sub in subjects)
        {
            if (!existing.Contains(sub.Id))
            {
                Db.Enrollments.Add(new Enrollment { StudentId = s.Id, SubjectId = sub.Id, AcademicSessionId = sessionId });
                n++;
            }
        }
        if (n > 0)
        {
            await Db.SaveChangesAsync();
            await Audit.LogAsync("EnrollStudentSubjects", "Enrollment", $"{n} semester subject(s) enrolled for {s.FullName}");
            TempData["Success"] = $"Enrolled {s.FullName} into {n} missing subject(s).";
        }
        else
        {
            TempData["Info"] = $"{s.FullName} is already enrolled in all subjects for their current program & semester.";
        }
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        return BackToIndexWithState();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CleanOrphans(string? returnUrl = null)
    {
        var orphans = await Db.Enrollments.IgnoreQueryFilters()
            .Where(e => !e.IsDeleted && (e.Student == null || e.Student.IsDeleted || e.Subject == null || e.Subject.IsDeleted))
            .ToListAsync();
        if (orphans.Count > 0)
        {
            var now = DateTime.UtcNow;
            foreach (var o in orphans) { o.IsDeleted = true; o.DeletedAt = now; }
            await Db.SaveChangesAsync();
            await Audit.LogAsync("CleanOrphanEnrollments", "Enrollment", $"Moved {orphans.Count} orphaned enrollment(s) to Recycle Bin");
            TempData["Success"] = $"Moved {orphans.Count} orphaned enrollment record(s) (deleted/missing student or subject) to Recycle Bin.";
        }
        else
        {
            TempData["Info"] = "No orphaned enrollment records found.";
        }
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        return BackToIndexWithState();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AutoEnroll()
    {
        var sessionId = (await Db.AcademicSessions.FirstOrDefaultAsync(s => s.IsCurrent))?.Id;
        var students = await Db.Students.Where(s => s.Status == PersonStatus.Active).ToListAsync();
        var subjects = await Db.Subjects.ToListAsync();
        var existing = (await Db.Enrollments.Where(e => e.AcademicSessionId == sessionId).Select(e => new { e.StudentId, e.SubjectId }).ToListAsync()).Select(e => (e.StudentId, e.SubjectId)).ToHashSet();
        int n = 0;
        foreach (var s in students)
            foreach (var sub in subjects.Where(x => x.CourseId == s.CourseId && (x.SemesterId == null || x.SemesterId == s.SemesterId)))
                if (!existing.Contains((s.Id, sub.Id))) { Db.Enrollments.Add(new Enrollment { StudentId = s.Id, SubjectId = sub.Id, AcademicSessionId = sessionId }); n++; }
        await Db.SaveChangesAsync();
        await Audit.LogAsync("AutoEnroll", "Enrollment", $"{n} enrollments created");
        TempData["Success"] = $"{n} new enrollments created.";
        return BackToIndexWithState();
    }
}

// ======================= Attendance =======================
[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class AttendanceController : CrudController<Attendance>
{
    protected override string Title => "Attendance Records";
    protected override bool CanCreate => false;
    protected override bool CanEdit => false;
    protected override bool CanDelete => false;
    protected override string[]? ListProps => new[] { "Date", "StudentId", "SubjectId", "Status", "MarkedByTeacherId" };
    protected override string DefaultSort => "Date";
    protected override List<RowAction> ToolbarActions => new();

    public override async Task<IActionResult> Index(string? q, string? sort, string? dir, int page = 1, string? export = null, bool deleted = false)
    {
        if (deleted)
            return await base.Index(q, sort, dir, page, export, deleted);
        string Q(string k1, string k2) { var v = Request.Query[k1].ToString(); return string.IsNullOrEmpty(v) ? Request.Query[k2].ToString() : v; }
        int? departmentId = int.TryParse(Q("DepartmentId", "departmentId"), out var did) ? did : null;
        int? semesterId = int.TryParse(Q("SemesterId", "semesterId"), out var semId) ? semId : null;
        int? markedByTeacherId = int.TryParse(Q("MarkedByTeacherId", "markedByTeacherId"), out var tid) ? tid : null;
        int? subjectId = int.TryParse(Q("SubjectId", "subjectId"), out var subId) ? subId : null;
        int? studentId = int.TryParse(Q("StudentId", "studentId"), out var stId) ? stId : null;
        DateOnly? date = DateOnly.TryParse(Request.Query["date"].ToString(), out var dt) ? dt : null;
        var subjectQuery = Request.Query["subjectQuery"].ToString();
        bool isExport = export is "xlsx" or "pdf";
        var vm = await Svc<AttendanceService>().BuildRecordsAsync("Admin", Title, departmentId, semesterId, markedByTeacherId, subjectId, studentId, q, subjectQuery, date, page,
            showDepartmentFilter: true, showTeacherFilter: true, canMarkAttendance: false, exportAll: isExport,
            academicSessionId: int.TryParse(Q("AcademicSessionId", "academicSessionId"), out var asid) ? asid : null);
        if (isExport)
        {
            var adminName = $"{User.Identity?.Name ?? "Administrator"} (System Administrator)";
            var table = BuildFilteredRecordsReportTable(vm, adminName);
            return export == "pdf"
                ? File(Reports.ToPdf(table), "application/pdf", $"Attendance_Records_{DateTime.Now:yyyyMMdd}.pdf")
                : File(Reports.ToExcel(table), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Attendance_Records_{DateTime.Now:yyyyMMdd}.xlsx");
        }
        if (Request.Query["ajax"] == "1" || string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase))
        {
            var items = vm.Records.Select(a => new
            {
                id = a.Id,
                studentId = a.StudentId,
                rollNo = a.Student?.RollNo ?? "-",
                date = a.Date.ToString("dd MMM yyyy"),
                registrationNo = a.Student?.RegistrationNo ?? "-",
                fullName = a.Student?.FullName ?? "-",
                fatherName = a.Student?.FatherName ?? "",
                departmentName = a.Student?.Department?.Name ?? a.Subject?.Course?.Department?.Name ?? "-",
                semesterName = a.Subject?.Semester?.Name ?? a.Student?.Semester?.Name ?? "-",
                subjectText = $"{a.Subject?.Code} — {a.Subject?.Name}",
                status = a.Status.ToString(),
                badgeClass = a.Status switch
                {
                    AttendanceStatus.Present => "bg-success",
                    AttendanceStatus.Absent => "bg-danger",
                    AttendanceStatus.Leave => "bg-info text-dark",
                    _ => "bg-secondary"
                },
                markedBy = a.MarkedByTeacher?.FullName ?? "-",
                reportUrl = Url.Action("StudentReport", "Attendance", new { area = "Admin", id = a.StudentId, semesterId = vm.SemesterId })
            }).ToList();
            return Json(new
            {
                records = items,
                page = vm.Page,
                pages = vm.Pages,
                pageSize = vm.PageSize,
                totalFiltered = vm.TotalFiltered,
                hasMore = (vm.Page * vm.PageSize) < vm.TotalFiltered && items.Count > 0,
                selected = new
                {
                    departmentId = vm.DepartmentId,
                    academicSessionId = vm.AcademicSessionId,
                    semesterId = vm.SemesterId,
                    subjectId = vm.SubjectId,
                    markedByTeacherId = vm.MarkedByTeacherId
                },
                sessions = vm.Sessions.Select(s => new { id = s.Id, name = s.Name }),
                semesters = vm.Semesters.Select(s => new { id = s.Id, name = s.Name }),
                subjects = vm.Subjects.Select(s => new { id = s.Id, code = s.Code, name = s.Name, semesterName = s.Semester?.Name ?? "All" }),
                teachers = vm.Teachers.Select(t => new { id = t.Id, fullName = t.FullName, deptCode = t.Department?.Code ?? "" })
            });
        }
        return View("~/Views/Shared/Attendance/Records.cshtml", vm);
    }

    public async Task<IActionResult> StudentReport(int id, int? semesterId = null, int? subjectId = null, string? format = null)
    {
        var actorName = $"{User.Identity?.Name ?? "Administrator"} (System Administrator)";
        var vm = await Svc<AttendanceService>().BuildStudentAttendanceReportAsync(id, "Admin", semesterId, subjectId, actorName, "Administration");
        if (vm == null) return NotFound();
        if (format is "pdf" or "xlsx")
        {
            var table = BuildStudentReportTable(vm);
            var rep = Svc<ReportService>();
            return format == "pdf"
                ? File(rep.ToPdf(table), "application/pdf", $"Attendance_{vm.Student.RollNo ?? vm.Student.RegistrationNo}.pdf")
                : File(rep.ToExcel(table), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Attendance_{vm.Student.RollNo ?? vm.Student.RegistrationNo}.xlsx");
        }
        return View("~/Views/Shared/Attendance/StudentReport.cshtml", vm);
    }

    internal static ReportTable BuildFilteredRecordsReportTable(AttendanceRecordsVm vm, string generatedByIdentity)
    {
        var deptLabel = vm.DepartmentId.HasValue ? (vm.Departments.FirstOrDefault(d => d.Id == vm.DepartmentId.Value)?.Name ?? $"Dept #{vm.DepartmentId}") : "All Departments";
        var semLabel = vm.SemesterId.HasValue ? (vm.Semesters.FirstOrDefault(s => s.Id == vm.SemesterId.Value)?.Name ?? $"Sem #{vm.SemesterId}") : "All Semesters";
        var subLabel = vm.SubjectId.HasValue ? (vm.Subjects.FirstOrDefault(s => s.Id == vm.SubjectId.Value) is { } sb ? $"{sb.Code} — {sb.Name}" : $"Subject #{vm.SubjectId}") : (!string.IsNullOrWhiteSpace(vm.SubjectQuery) ? vm.SubjectQuery : "All Subjects");
        var teacherLabel = vm.MarkedByTeacherId.HasValue ? (vm.Teachers.FirstOrDefault(t => t.Id == vm.MarkedByTeacherId.Value)?.FullName ?? $"Teacher #{vm.MarkedByTeacherId}") : "All Teachers";
        var dateLabel = vm.Date.HasValue ? vm.Date.Value.ToString("dd MMM yyyy") : "All Dates";

        var totalPresent = vm.Records.Count(r => r.Status == AttendanceStatus.Present);
        var totalAbsent = vm.Records.Count(r => r.Status == AttendanceStatus.Absent);
        var totalLeave = vm.Records.Count(r => r.Status == AttendanceStatus.Leave);
        var totalCount = vm.Records.Count;
        var pct = totalCount == 0 ? 0m : Math.Round(totalPresent * 100m / totalCount, 1);

        var table = new ReportTable
        {
            Title = $"{vm.Title} — Filtered Attendance Report",
            Subtitle = $"Department: {deptLabel} | Semester: {semLabel} | Subject: {subLabel} | Teacher: {teacherLabel} | Date: {dateLabel} | Generated By: {generatedByIdentity}",
            Columns = new List<string> { "Month", "Date", "Roll No", "Registration No", "Student Name", "Department", "Semester", "Subject", "Status", "Marked By" },
            Rows = vm.Records.Select(a => new[]
            {
                a.Date.ToString("MMMM yyyy"),
                a.Date.ToString("dd MMM yyyy"),
                a.Student?.RollNo ?? "-",
                a.Student?.RegistrationNo ?? "-",
                a.Student?.FullName ?? "-",
                a.Student?.Department?.Name ?? a.Subject?.Course?.Department?.Name ?? "-",
                a.Subject?.Semester?.Name ?? a.Student?.Semester?.Name ?? "-",
                a.Subject != null ? $"{a.Subject.Code} — {a.Subject.Name}" : "-",
                a.Status.ToString(),
                a.MarkedByTeacher?.FullName ?? a.Subject?.Teacher?.FullName ?? "-"
            }).ToList(),
            Summary = new List<(string Label, string Value)>
            {
                ("Generated By", generatedByIdentity),
                ("Selected Filters", $"Department: {deptLabel} | Semester: {semLabel} | Subject: {subLabel} | Teacher: {teacherLabel} | Date: {dateLabel}"),
                ("Total Records", totalCount.ToString()),
                ("Total Present", totalPresent.ToString()),
                ("Total Absent", totalAbsent.ToString()),
                ("Total Leave", totalLeave.ToString()),
                ("Attendance Percentage", $"{pct}%")
            }
        };

        foreach (var mg in vm.Records.GroupBy(r => new { r.Date.Year, r.Date.Month }).OrderByDescending(g => g.Key.Year).ThenByDescending(g => g.Key.Month))
        {
            var mp = mg.Count(x => x.Status == AttendanceStatus.Present);
            var ma = mg.Count(x => x.Status == AttendanceStatus.Absent);
            var ml = mg.Count(x => x.Status == AttendanceStatus.Leave);
            var mt = mp + ma + ml;
            var mpct = mt == 0 ? 0m : Math.Round(mp * 100m / mt, 1);
            var mLabel = new DateOnly(mg.Key.Year, mg.Key.Month, 1).ToString("MMMM yyyy");
            table.Summary.Add(($"Monthly Summary — {mLabel}", $"Present: {mp}, Absent: {ma}, Leave: {ml}, Total: {mt} ({mpct}%)"));
        }

        return table;
    }

    internal static ReportTable BuildStudentReportTable(StudentAttendanceReportVm vm)
    {
        var semLabel = vm.SemesterId.HasValue ? (vm.Semesters.FirstOrDefault(s => s.Id == vm.SemesterId.Value)?.Name ?? "Selected Semester") : "All Semesters";
        var subLabel = vm.SubjectId.HasValue ? (vm.Subjects.FirstOrDefault(s => s.Id == vm.SubjectId.Value) is { } sb ? $"{sb.Code} — {sb.Name}" : "Selected Subject") : "All Subjects";
        var table = new ReportTable
        {
            Title = $"Student Monthly & Date-Wise Attendance Record — {vm.Student.FullName}",
            Subtitle = $"Roll No: {vm.Student.RollNo ?? "-"} | Reg No: {vm.Student.RegistrationNo ?? "-"} | Dept: {vm.Student.Department?.Name ?? "-"} | Sem: {semLabel} | Subject: {subLabel} | Generated By: {vm.GeneratedByName}",
            Columns = new List<string> { "Month", "Date", "Subject Code", "Subject Name", "Semester", "Status", "Marked By Faculty" },
            Rows = vm.Logs.Select(l => new[]
            {
                l.Date.ToString("MMMM yyyy"),
                l.Date.ToString("dd MMM yyyy"),
                l.Subject?.Code ?? "-",
                l.Subject?.Name ?? "-",
                l.Subject?.Semester?.Name ?? "-",
                l.Status.ToString(),
                l.MarkedByTeacher?.FullName ?? l.Subject?.Teacher?.FullName ?? "-"
            }).ToList(),
            Summary = new List<(string Label, string Value)>
            {
                ("Generated By", vm.GeneratedByName),
                ("Student Name", $"{vm.Student.FullName} (S/D of {vm.Student.FatherName ?? "-"})"),
                ("Roll No / Registration No", $"{vm.Student.RollNo ?? "-"} / {vm.Student.RegistrationNo ?? "-"}"),
                ("Department & Current Semester", $"{vm.Student.Department?.Name ?? "-"} ({vm.Student.Semester?.Name ?? "-"})"),
                ("Selected Filters", $"Semester: {semLabel} | Subject: {subLabel}"),
                ("Total Present", vm.TotalPresent.ToString()),
                ("Total Absent", vm.TotalAbsent.ToString()),
                ("Total Leave", vm.TotalLeave.ToString()),
                ("Overall Attendance %", $"{vm.OverallPercentage}% ({vm.TotalPresent} / {vm.TotalClasses} lectures)")
            }
        };
        foreach (var m in vm.MonthlyRows)
            table.Summary.Add(($"Monthly Summary — {m.MonthLabel}", $"Present: {m.Present}, Absent: {m.Absent}, Leave: {m.Leave}, Total: {m.Total} ({m.Percentage}%)"));
        return table;
    }

    public async Task<IActionResult> Mark(int? subjectId, DateOnly? date)
    {
        TempData["Error"] = "Attendance can only be marked by subject teachers in Teacher Mode.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMark(int subjectId, DateOnly date, Dictionary<int, AttendanceStatus> status)
    {
        return Forbid();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> StruckOff(int id, int? subjectId, DateOnly? date)
    {
        var st = await Svc<AttendanceService>().SetStudentStruckOffAsync(id, true, $"Admin ({User.Identity?.Name})");
        if (st == null) return NotFound();
        await Audit.LogAsync("StruckOff", "Student", $"{st.RollNo} - {st.FullName} marked Struck Off from Attendance sheet");
        TempData["Success"] = $"{st.FullName} marked Struck Off. Visible to Student, Teacher, HOD & Admin.";
        return RedirectToAction(nameof(Mark), new { subjectId, date });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReAdmit(int id, int? subjectId, DateOnly? date)
    {
        var st = await Svc<AttendanceService>().SetStudentStruckOffAsync(id, false, $"Admin ({User.Identity?.Name})");
        if (st == null) return NotFound();
        await Audit.LogAsync("ReAdmit", "Student", $"{st.RollNo} - {st.FullName} restored to Active");
        TempData["Success"] = $"{st.FullName} restored to Active status.";
        return RedirectToAction(nameof(Mark), new { subjectId, date });
    }
}

// ======================= Timetable =======================
[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class TimetablesController : CrudController<Timetable>
{
    protected override string Title => "Timetable";
    protected override string? MultiSelectEnumField => "Day";
    protected override List<RowAction> ToolbarActions => new()
    {
        new("Load Fall 2026 CS Timetable", "LoadFall2026", "bi-calendar-plus", "btn-outline-primary", true,
            "Create the Computer Science Fall 2026 teachers, sections, subjects and timetable? Sections that already have entries are left untouched.")
    };

    /// <summary>Moves every timetable class and subject assignment from one teacher record to another (e.g. seeded teacher -> the teacher's real login).</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReassignTeacher(int fromTeacherId, int toTeacherId)
    {
        if (fromTeacherId == 0 || toTeacherId == 0 || fromTeacherId == toTeacherId)
        {
            TempData["Error"] = "Please choose two different teachers.";
            return RedirectToAction(nameof(Index));
        }
        var rows = await Db.Timetables.Where(t => t.TeacherId == fromTeacherId).ToListAsync();
        var subs = await Db.Subjects.Where(s => s.TeacherId == fromTeacherId).ToListAsync();
        foreach (var r in rows) r.TeacherId = toTeacherId;
        foreach (var s in subs) s.TeacherId = toTeacherId;
        await Db.SaveChangesAsync();
        TempData["Success"] = $"{rows.Count} timetable classes and {subs.Count} subjects moved to the selected teacher.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> LoadFall2026()
    {
        try
        {
            TempData["Success"] = await TimetableSeeder.SeedAsync(Db, Svc<UserManager<ApplicationUser>>());
        }
        catch (Exception ex)
        {
            TempData["Error"] = "Could not load the timetable: " + (ex.InnerException?.Message ?? ex.Message);
        }
        return RedirectToAction(nameof(Index));
    }
    public override async Task<IActionResult> Index(string? q, string? sort, string? dir, int page = 1, string? export = null, bool deleted = false)
    {
        int? departmentId = int.TryParse(Request.Query["departmentId"].ToString(), out var did) ? did : null;
        int? semesterId = int.TryParse(Request.Query["semesterId"].ToString(), out var semId) ? semId : null;
        int? sectionId = int.TryParse(Request.Query["sectionId"].ToString(), out var sid) ? sid : null;
        int? academicSessionId = int.TryParse(Request.Query["academicSessionId"].ToString(), out var asid) ? asid : null;
        var rawTeacherId = Request.Query["teacherId"].ToString();
        if (string.IsNullOrEmpty(rawTeacherId)) rawTeacherId = Request.Query["TeacherId"].ToString();
        int? teacherId = int.TryParse(rawTeacherId, out var tid) ? tid : null;

        var vm = await TimetableWeek.BuildAsync(Db.Timetables, "Timetable", AreaName, ControllerName, canManage: true, showTeacher: true, showSection: true,
            day: Request.Query["day"].ToString(), allowSectionFilter: true, sectionId: sectionId, allowTeacherFilter: true, teacherId: teacherId, toolbar: ToolbarActions,
            allowDepartmentFilter: true, departmentId: departmentId, allowSemesterFilter: true, semesterId: semesterId,
            allowSessionFilter: true, academicSessionId: academicSessionId);
        // Show all active departments & semesters in filter dropdowns even if some currently have 0 classes
        vm.DepartmentOptions = await Db.Departments.AsNoTracking().Where(d => d.IsActive).OrderBy(d => d.Name)
            .Select(d => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem(d.Name, d.Id.ToString())).ToListAsync();
        vm.SemesterOptions = await Db.Semesters.AsNoTracking().OrderBy(s => s.Number)
            .Select(s => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem(s.Name, s.Id.ToString())).ToListAsync();
        await TimetableWeek.ApplySessionAsync(Db, vm, academicSessionId);
        var tq = Db.Teachers.AsNoTracking().Include(t => t.Department).Where(t => t.Status == PersonStatus.Active);
        if (departmentId.HasValue)
        {
            var deptTeacherIds = await TeacherDepartmentHelper.GetTeacherIdsForDepartmentAsync(Db, departmentId.Value);
            tq = tq.Where(t => deptTeacherIds.Contains(t.Id));
        }
        var teacherList = await tq.OrderBy(t => t.FullName)
            .Select(t => new { t.Id, t.FullName, t.Email, Dept = t.Department != null ? t.Department.Code : null })
            .ToListAsync();
        if (teacherId.HasValue && !teacherList.Any(t => t.Id == teacherId.Value))
        {
            vm.TeacherId = null;
            vm.SelectedTeacherName = null;
        }
        vm.TeacherOptions = teacherList
            .Select(t => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem($"{t.FullName} ({t.Dept ?? t.Email})", t.Id.ToString())).ToList();
        await TimetableWeek.PopulateEditorAsync(Db, vm);
        return View("~/Views/Shared/Timetable/Week.cshtml", vm);
    }
    protected override string[]? ListProps => new[] { "Day", "Period", "StartTime", "EndTime", "SubjectId", "TeacherId", "SectionId", "ClassroomId" };
    /// <summary>Saves the whole timetable grid in one go (all departments / subjects / teachers together).</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> BulkSave([FromForm] List<TimetableBulkRow> rows)
    {
        var res = await TimetableBulk.SaveAsync(Db, rows);
        if (res.Ok) { TempData["Success"] = $"{res.Saved} timetable classes saved for all selected teachers and subjects."; await Audit.LogAsync("BulkTimetable", "Timetable", $"{res.Saved} classes saved"); }
        return Json(new { ok = res.Ok, saved = res.Saved, errors = res.Errors.Select(e => new { row = e.Row, message = e.Message }) });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> TransferClass(int timetableId, int newTeacherId, bool transferAllSubjectSlots = true, DayOfWeek? day = null, int? period = null, string? startTime = null, string? endTime = null, int? classroomId = null)
    {
        TimeOnly? st = TimeOnly.TryParse(startTime, out var sVal) ? sVal : null;
        TimeOnly? et = TimeOnly.TryParse(endTime, out var eVal) ? eVal : null;
        var (ok, msg) = await TimetableBulk.TransferClassAsync(Db, timetableId, newTeacherId, transferAllSubjectSlots, day, period, st, et, classroomId, null, "Admin");
        if (ok)
        {
            await Audit.LogAsync("TransferClass", "Timetable", msg);
            TempData["Success"] = msg;
        }
        return Json(new { ok, message = msg });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddClass(int departmentId, int subjectId, int teacherId, int? sectionId, int? classroomId, DayOfWeek day, int period, TimeOnly startTime, TimeOnly endTime)
    {
        var subject = await Db.Subjects.Include(x => x.Course).FirstOrDefaultAsync(x => x.Id == subjectId && x.Course!.DepartmentId == departmentId);
        var teacher = await Db.Teachers.FirstOrDefaultAsync(x => x.Id == teacherId && x.Status == PersonStatus.Active);
        var sectionOk = !sectionId.HasValue || await Db.Sections.AnyAsync(x => x.Id == sectionId && x.DepartmentId == departmentId);
        if (subject == null || teacher == null || !sectionOk) { TempData["Error"] = "Choose a valid subject, active teacher, and section."; return RedirectToAction(nameof(Index)); }
        var e = new Timetable { SubjectId = subjectId, TeacherId = teacherId, SectionId = sectionId, ClassroomId = classroomId, Day = day, Period = period, StartTime = startTime, EndTime = endTime };
        var error = await ValidateAsync(e, true);
        if (error != null) TempData["Error"] = error;
        else { Db.Timetables.Add(e); await Db.SaveChangesAsync(); await AfterSaveAsync(e, true); TempData["Success"] = "Timetable class added."; }
        return RedirectToAction(nameof(Index), new { day });
    }

    protected override async Task<string?> ValidateAsync(Timetable e, bool isNew)
    {
        if (e.EndTime <= e.StartTime) return "End time must be after start time.";
        var clash = Db.Timetables
            .Include(t => t.Subject)
            .Include(t => t.Teacher)
            .Include(t => t.Classroom)
            .Include(t => t.Section)
            .Where(t => t.Id != e.Id
                && t.Day == e.Day
                && (t.Period == e.Period || (t.StartTime < e.EndTime && e.StartTime < t.EndTime))
                && t.Subject != null
                && (t.Subject.TeacherId == null || t.Subject.TeacherId == t.TeacherId)
                && t.SubjectId != e.SubjectId);
        var teacherClash = await clash.FirstOrDefaultAsync(t => t.TeacherId == e.TeacherId);
        if (teacherClash != null)
            return $"Schedule Conflict: {teacherClash.Teacher?.FullName ?? "Selected teacher"} already has an active class on {teacherClash.Day} at {teacherClash.StartTime:HH:mm}–{teacherClash.EndTime:HH:mm} (Period {teacherClash.Period}) for {teacherClash.Subject?.Code} — {teacherClash.Subject?.Name}.";
        if (e.ClassroomId != null)
        {
            var roomClash = await clash.FirstOrDefaultAsync(t => t.ClassroomId == e.ClassroomId);
            if (roomClash != null)
                return $"Classroom Conflict: {roomClash.Classroom?.Name ?? "Selected room"} is already booked on {roomClash.Day} at {roomClash.StartTime:HH:mm}–{roomClash.EndTime:HH:mm} (Period {roomClash.Period}) for {roomClash.Subject?.Code} — {roomClash.Subject?.Name}.";
        }
        if (e.SectionId != null)
        {
            var secClash = await clash.FirstOrDefaultAsync(t => t.SectionId == e.SectionId);
            if (secClash != null)
                return $"Section Conflict: Section {secClash.Section?.Name} already has a class on {secClash.Day} at {secClash.StartTime:HH:mm}–{secClash.EndTime:HH:mm} (Period {secClash.Period}) for {secClash.Subject?.Code} — {secClash.Subject?.Name}.";
        }
        return null;
    }
    protected override async Task AfterSaveBatchAsync(List<Timetable> saved, bool isNew)
    {
        foreach (var g in saved.GroupBy(x => x.SubjectId))
        {
            var last = g.Last();
            await TimetableBulk.SynchronizeTimetableSaveAsync(Db, g.Key, last.TeacherId, g.Select(x => x.Id).ToList());
        }
        // ONE consolidated notification per (Teacher, Subject) covering all saved days (e.g., Mon, Tue, Wed)
        foreach (var pair in saved.Select(x => (x.TeacherId, x.SubjectId)).Distinct())
            await TeacherAssignmentNotifier.NotifyAsync(Db, pair.TeacherId, pair.SubjectId, "Admin");
    }
    protected override Task AfterSaveAsync(Timetable e, bool isNew) => AfterSaveBatchAsync(new List<Timetable> { e }, isNew);
}

// ======================= Examinations =======================
[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class ExaminationsController : CrudController<Examination>
{
    protected override string Title => "Examinations";
    protected override string[]? ListProps => new[] { "Name", "Type", "DepartmentId", "AcademicSessionId", "SemesterId", "StartDate", "EndDate", "IsPublished" };
    protected override string[]? ExcludeFilters => new[] { "CourseId" };
    protected override List<RowAction> RowActions => new()
    {
        new("Exam Schedule & Auto Generator", "Details", "bi-magic", "btn-warning"),
        new("Enter marks", "Marks", "bi-pencil-square", "btn-outline-primary", false, null, null, null, null, "examinationId"),
        new("Generate results", "GenerateResults", "bi-calculator", "btn-outline-secondary", true, "Calculate totals, percentages and grades for all students?"),
        new("Publish", "Publish", "bi-megaphone", "btn-success", true, "Publish results so students can see them?", "IsPublished", "No"),
        new("Unpublish", "Unpublish", "bi-eye-slash", "btn-outline-warning", true, null, "IsPublished", "Yes"),
    };

    protected override async Task<List<SelectListItem>> FormOptionsAsync(string name, Type principal)
    {
        if (name == "DepartmentId")
        {
            var list = new List<SelectListItem> { new SelectListItem("-- All Departments --", "") };
            list.AddRange(await Db.Departments.AsNoTracking().Where(d => d.IsActive).OrderBy(d => d.Name).Select(d => new SelectListItem(d.Name, d.Id.ToString())).ToListAsync());
            return list;
        }
        if (name == "AcademicSessionId")
        {
            var list = new List<SelectListItem> { new SelectListItem("-- All Sessions --", "") };
            list.AddRange(await Db.AcademicSessions.AsNoTracking().OrderByDescending(s => s.StartDate).Select(s => new SelectListItem(s.Name, s.Id.ToString())).ToListAsync());
            return list;
        }
        if (name == "SemesterId")
        {
            var list = new List<SelectListItem> { new SelectListItem("-- All Semesters --", "") };
            list.AddRange(await Db.Semesters.AsNoTracking().Include(s => s.AcademicSession).OrderBy(s => s.Number).Select(s => new SelectListItem(s.AcademicSession != null ? $"Semester {s.Number} ({s.AcademicSession.Name})" : $"Semester {s.Number}", s.Id.ToString())).ToListAsync());
            return list;
        }
        return await base.FormOptionsAsync(name, principal);
    }

    protected override async Task<List<SelectListItem>> FilterOptionsAsync(string name, Type principal)
    {
        if (name == "SemesterId")
        {
            return await Db.Semesters.AsNoTracking()
                .Include(s => s.AcademicSession)
                .OrderBy(s => s.Number)
                .Select(s => new SelectListItem(s.AcademicSession != null ? $"Semester {s.Number} ({s.AcademicSession.Name})" : $"Semester {s.Number}", s.Id.ToString()))
                .ToListAsync();
        }
        if (name == "DepartmentId")
        {
            return await Db.Departments.AsNoTracking().Where(d => d.IsActive).OrderBy(d => d.Name).Select(d => new SelectListItem(d.Name, d.Id.ToString())).ToListAsync();
        }
        if (name == "AcademicSessionId")
        {
            return await Db.AcademicSessions.AsNoTracking().OrderByDescending(s => s.StartDate).Select(s => new SelectListItem(s.Name, s.Id.ToString())).ToListAsync();
        }
        return await base.FilterOptionsAsync(name, principal);
    }

    protected override Task<string?> ValidateAsync(Examination e, bool isNew) =>
        Task.FromResult<string?>(e.EndDate < e.StartDate ? "End date cannot be before start date." : null);

    [NonAction]
    public override Task<IActionResult> Details(int id) => base.Details(id);

    public async Task<IActionResult> Details(int id, int? departmentId, int? courseId, int? semesterId, string? q, int? sessionId = null)
    {
        var vm = await Svc<ExamPlannerService>().BuildDashboardAsync(id, new ExamPlannerFilters { DepartmentId = departmentId, CourseId = courseId, SemesterId = semesterId, SessionId = sessionId, Search = q }, isHod: false);
        if (vm == null) return NotFound();
        return View("~/Views/Shared/Examinations/Details.cshtml", vm);
    }

    [HttpGet]
    public async Task<IActionResult> AutoScheduleWizard(int id, int? departmentId)
    {
        try
        {
            var init = await Svc<ExamPlannerService>().GetWizardInitAsync(id, departmentId, isHod: false, area: "Admin", controller: "Examinations");
            return Json(new { ok = true, data = init });
        }
        catch (Exception ex)
        {
            return Json(new { ok = false, message = ex.Message });
        }
    }

    [HttpPost, IgnoreAntiforgeryToken]
    public async Task<IActionResult> PreviewAutoSchedule([FromBody] AutoExamGenerateRequest req)
    {
        try
        {
            var result = await Svc<ExamPlannerService>().GenerateAutoSchedulePreviewAsync(req, departmentScopeId: null, actorRole: Roles.Admin);
            return Json(new { ok = true, data = result });
        }
        catch (Exception ex)
        {
            return Json(new { ok = false, message = ex.Message });
        }
    }

    [HttpPost, IgnoreAntiforgeryToken]
    public async Task<IActionResult> SaveAutoSchedule([FromBody] AutoExamSaveRequest req)
    {
        try
        {
            var (success, msg, saved) = await Svc<ExamPlannerService>().SaveAutoScheduleAsync(req, departmentScopeId: null, actorRole: Roles.Admin);
            if (success)
            {
                await Audit.LogAsync("GenerateExamSchedule", "Examination", $"Exam {req.ExaminationId}: auto-generated {saved} paper(s) (Published: {req.PublishNow})");
            }
            return Json(new { ok = success, message = msg, saved });
        }
        catch (Exception ex)
        {
            return Json(new { ok = false, message = ex.Message });
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AutoSchedule(int id, int? departmentId)
    {
        var preview = await Svc<ExamPlannerService>().BuildAutoPreviewAsync(id, departmentId);
        var vm = await Svc<ExamPlannerService>().BuildDashboardAsync(id, new ExamPlannerFilters { DepartmentId = departmentId }, preview: preview, isHod: false);
        if (vm == null) return NotFound();
        return View("~/Views/Shared/Examinations/Details.cshtml", vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmAutoSchedule(int id, int? departmentId)
    {
        var error = await Svc<ExamPlannerService>().SaveAutoPreviewAsync(id, departmentId, Roles.Admin);
        TempData[error == null ? "Success" : "Error"] = error ?? "The validated schedule was saved as a draft (not announced yet). Click 'Announce & Send Notifications' when ready.";
        if (error == null) await Audit.LogAsync("GenerateExamSchedule", "Examination", $"Exam {id}: validated automatic preview saved as draft");
        return RedirectToAction(nameof(Details), new { id, departmentId });
    }

    /// <summary>Saves the whole exam-schedule grid (every subject) in one go as a draft.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> BulkAddPapers(int examinationId, [FromForm] List<ExamBulkRow> rows)
    {
        var (saved, errors, primaryDeptId) = await Svc<ExamPlannerService>().AddBulkAsync(examinationId, rows, actorRole: Roles.Admin);
        if (errors.Count == 0) TempData["Success"] = $"{saved} exam paper(s) saved as draft (not announced yet). Click 'Announce & Send Notifications' when ready.";
        return Json(new { ok = errors.Count == 0, saved, departmentId = primaryDeptId, errors = errors.Select(e => new { row = e.Row, message = e.Message }) });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddPaper(int id, int subjectId, DateOnly date, TimeOnly startTime, TimeOnly endTime, int? classroomId, int? invigilatorTeacherId, int? departmentId)
    {
        var error = !classroomId.HasValue || !invigilatorTeacherId.HasValue
            ? "A classroom and an invigilator are required."
            : await Svc<ExamPlannerService>().AddManualAsync(id, subjectId, date, startTime, endTime, classroomId.Value, invigilatorTeacherId.Value, actorRole: Roles.Admin);
        TempData[error == null ? "Success" : "Error"] = error ?? "Paper saved to the examination schedule as draft (not announced yet).";
        if (error == null) await Audit.LogAsync("AddExamPaper", "ExamSchedule", $"Exam {id}, subject {subjectId}, date {date}");
        return RedirectToAction(nameof(Details), new { id, departmentId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditPaper(int scheduleId, int id, DateOnly date, TimeOnly startTime, TimeOnly endTime, int? classroomId, int? invigilatorTeacherId, int? departmentId)
    {
        var error = !classroomId.HasValue || !invigilatorTeacherId.HasValue
            ? "A classroom and an invigilator are required."
            : await Svc<ExamPlannerService>().UpdateManualAsync(scheduleId, date, startTime, endTime, classroomId.Value, invigilatorTeacherId.Value);
        TempData[error == null ? "Success" : "Error"] = error ?? "Exam paper updated successfully.";
        if (error == null) await Audit.LogAsync("EditExamPaper", "ExamSchedule", $"Exam {id}, schedule {scheduleId}, date {date}");
        return RedirectToAction(nameof(Details), new { id, departmentId });
    }

    /// <summary>Deletes all selected exam papers together.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> BulkDeletePapers(int examinationId, int[] ids, int? departmentId)
    {
        var (n, errors) = await Svc<ExamPlannerService>().DeleteBulkAsync(ids);
        TempData[ids == null || ids.Length == 0 ? "Error" : "Success"] = ids == null || ids.Length == 0 ? "Select at least one paper first (Ctrl+click on papers)." : $"{n} exam paper(s) removed from the schedule.";
        if (errors.Count > 0) TempData["Error"] = string.Join(" ", errors.Distinct());
        return RedirectToAction(nameof(Details), new { id = examinationId, departmentId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePaper(int scheduleId, int id, int? departmentId)
    {
        var error = await Svc<ExamPlannerService>().DeleteManualAsync(scheduleId);
        TempData[error == null ? "Success" : "Error"] = error ?? "Exam paper removed from schedule.";
        if (error == null) await Audit.LogAsync("DeleteExamPaper", "ExamSchedule", $"Exam {id}, schedule {scheduleId}");
        return RedirectToAction(nameof(Details), new { id, departmentId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AnnounceSchedule(int id, int? departmentId)
    {
        var error = await Svc<ExamPlannerService>().AnnounceScheduleAsync(id, departmentId, Roles.Admin);
        TempData[error == null ? "Success" : "Error"] = error ?? "Exam schedule announced and notifications sent to students, teachers, and HOD.";
        if (error == null) await Audit.LogAsync("AnnounceExamSchedule", "Examination", $"Exam {id} announced");
        return RedirectToAction(nameof(Details), new { id, departmentId });
    }

    public async Task<IActionResult> ExportExcel(int id, int? departmentId, int? courseId, int? semesterId, string? q)
        => File(Svc<ReportService>().ToExcel(await BuildReportAsync(id, departmentId, courseId, semesterId, q)), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "examination-timetable.xlsx");

    public async Task<IActionResult> ExportPdf(int id, int? departmentId, int? courseId, int? semesterId, string? q)
        => File(Svc<ReportService>().ToPdf(await BuildReportAsync(id, departmentId, courseId, semesterId, q)), "application/pdf", "examination-timetable.pdf");

    private async Task<ReportTable> BuildReportAsync(int id, int? departmentId, int? courseId, int? semesterId, string? q)
    {
        var vm = await Svc<ExamPlannerService>().BuildDashboardAsync(id, new ExamPlannerFilters { DepartmentId = departmentId, CourseId = courseId, SemesterId = semesterId, Search = q }, isHod: false) ?? throw new KeyNotFoundException();
        var rows = vm.Days.SelectMany(d => d.Items.Select(x => new[] { d.Date.ToString("dd MMM yyyy"), x.DepartmentLabel, x.CourseLabel, x.SemesterLabel, x.Schedule.Subject?.Code ?? "", x.Schedule.Subject?.Name ?? "", $"{x.Schedule.StartTime:HH:mm} - {x.Schedule.EndTime:HH:mm}", x.Schedule.Classroom?.Name ?? "-", x.Schedule.Invigilator?.FullName ?? "-" })).ToList();
        return new ReportTable { Title = vm.Examination.Name + " - Examination Timetable", Subtitle = "Department, program, semester and subject-wise schedule", Columns = new() { "Date", "Department", "Program", "Semester", "Code", "Subject", "Time", "Classroom", "Invigilator" }, Rows = rows, Summary = new() { ("Total papers", rows.Count.ToString()), ("Exam period", $"{vm.Examination.StartDate:dd MMM yyyy} - {vm.Examination.EndDate:dd MMM yyyy}") } };
    }

    public async Task<IActionResult> Marks(int? examinationId, int? subjectId, int? departmentId = null, int? semesterId = null, string? q = null)
    {
        var vm = await Svc<ExamService>().SheetAsync(examinationId, subjectId, null, departmentId, semesterId, q);
        vm.Area = "Admin"; vm.Controller = "Examinations";
        return View("~/Views/Shared/Marks/Sheet.cshtml", vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMarks(
        int examinationId,
        int subjectId,
        decimal totalMarks = 100,
        Dictionary<int, decimal?>? obtained = null,
        Dictionary<int, decimal?>? presentation = null,
        Dictionary<int, decimal?>? quiz = null,
        Dictionary<int, decimal?>? assignment = null,
        Dictionary<int, decimal?>? midterm = null,
        Dictionary<int, decimal?>? finalTerm = null)
    {
        var err = await Svc<ExamService>().SaveMarksAsync(examinationId, subjectId, totalMarks, obtained, presentation, quiz, assignment, midterm, finalTerm);
        if (err != null) TempData["Error"] = err;
        else { TempData["Success"] = "Marks saved (Internal 20: Presentation 10 + Quiz 5 + Assignment 5 | Mid Term 20 | Final Term 60 = Total 100)."; await Audit.LogAsync("EnterMarks", "Mark", $"Exam {examinationId}, subject {subjectId}"); }
        return RedirectToAction(nameof(Marks), new { examinationId, subjectId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateResults(int id)
    {
        var n = await Svc<ExamService>().GenerateResultsAsync(id);
        await Audit.LogAsync("GenerateResults", "Result", $"Exam {id}: {n} results");
        TempData["Success"] = $"Results generated for {n} students.";
        return RedirectToAction("Index", "Results", new { ExaminationId = id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(int id)
    {
        var err = await Svc<ExamService>().SetPublishedAsync(id, true);
        if (err != null) { TempData["Error"] = err; return RedirectToAction(nameof(Index)); }
        await Audit.LogAsync("Publish", "Examination", $"Exam {id}");
        TempData["Success"] = "Results published.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Unpublish(int id)
    {
        var err = await Svc<ExamService>().SetPublishedAsync(id, false);
        if (err != null) { TempData["Error"] = err; return RedirectToAction(nameof(Index)); }
        await Audit.LogAsync("Unpublish", "Examination", $"Exam {id}");
        TempData["Success"] = "Results unpublished.";
        return RedirectToAction(nameof(Index));
    }
}

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class ExamSchedulesController : Controller
{
    private readonly ExamCalendarService _calendar;
    private readonly ExamPlannerService _planner;
    public ExamSchedulesController(ExamCalendarService calendar, ExamPlannerService planner) { _calendar = calendar; _planner = planner; }
    public async Task<IActionResult> Index(int? examinationId, int? departmentId)
        => View("~/Views/Shared/Examinations/Calendar.cshtml", await _calendar.BuildAsync("Admin", "ExamSchedules", examinationId, departmentId, isHod: false));

    /// <summary>Saves the whole exam-schedule grid (every subject) in one go as a draft.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> BulkAddPapers(int examinationId, [FromForm] List<ExamBulkRow> rows)
    {
        var (saved, errors, primaryDeptId) = await _planner.AddBulkAsync(examinationId, rows, actorRole: Roles.Admin);
        if (errors.Count == 0) TempData["Success"] = $"{saved} exam paper(s) saved as draft (not announced yet). Click 'Announce & Send Notifications' when ready.";
        return Json(new { ok = errors.Count == 0, saved, departmentId = primaryDeptId, errors = errors.Select(e => new { row = e.Row, message = e.Message }) });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddPaper(int examinationId, int subjectId, DateOnly date, TimeOnly startTime, TimeOnly endTime, int? classroomId, int? invigilatorTeacherId, int? departmentId)
    {
        var error = !classroomId.HasValue || !invigilatorTeacherId.HasValue ? "A classroom and an invigilator are required." : await _planner.AddManualAsync(examinationId, subjectId, date, startTime, endTime, classroomId.Value, invigilatorTeacherId.Value, actorRole: Roles.Admin);
        TempData[error == null ? "Success" : "Error"] = error ?? "Exam paper saved to schedule as draft (not announced yet).";
        return RedirectToAction(nameof(Index), new { examinationId, departmentId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditPaper(int scheduleId, int examinationId, DateOnly date, TimeOnly startTime, TimeOnly endTime, int? classroomId, int? invigilatorTeacherId, int? departmentId)
    {
        var error = !classroomId.HasValue || !invigilatorTeacherId.HasValue
            ? "A classroom and an invigilator are required."
            : await _planner.UpdateManualAsync(scheduleId, date, startTime, endTime, classroomId.Value, invigilatorTeacherId.Value);
        TempData[error == null ? "Success" : "Error"] = error ?? "Exam paper updated successfully.";
        return RedirectToAction(nameof(Index), new { examinationId, departmentId });
    }

    /// <summary>Deletes all selected exam papers together.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> BulkDeletePapers(int? examinationId, int[] ids, int? departmentId)
    {
        var (n, errors) = await _planner.DeleteBulkAsync(ids);
        TempData[ids == null || ids.Length == 0 ? "Error" : "Success"] = ids == null || ids.Length == 0 ? "Select at least one paper first (Ctrl+click on papers)." : $"{n} exam paper(s) removed from the schedule.";
        if (errors.Count > 0) TempData["Error"] = string.Join(" ", errors.Distinct());
        return RedirectToAction(nameof(Index), new { examinationId, departmentId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePaper(int scheduleId, int examinationId, int? departmentId)
    {
        var error = await _planner.DeleteManualAsync(scheduleId);
        TempData[error == null ? "Success" : "Error"] = error ?? "Exam paper removed from schedule.";
        return RedirectToAction(nameof(Index), new { examinationId, departmentId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AnnounceSchedule(int examinationId, int? departmentId)
    {
        var error = await _planner.AnnounceScheduleAsync(examinationId, departmentId, Roles.Admin);
        TempData[error == null ? "Success" : "Error"] = error ?? "Exam schedule announced and notifications sent to students, teachers, and HOD.";
        return RedirectToAction(nameof(Index), new { examinationId, departmentId });
    }
}

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class MarksController : CrudController<Mark>
{
    protected override string Title => "Marks";
    protected override bool CanCreate => false; protected override bool CanEdit => false;
    protected override string[]? ListProps => new[] { "ExaminationId", "SubjectId", "StudentId", "PresentationMarks", "QuizMarks", "AssignmentMarks", "MidtermMarks", "FinalMarks", "ObtainedMarks", "TotalMarks" };
    protected override List<RowAction> ToolbarActions => new() { new("Enter marks", "Marks", "bi-pencil-square", "btn-primary", Controller: "Examinations") };

    public override async Task<IActionResult> Index(string? q, string? sort, string? dir, int page = 1, string? export = null, bool deleted = false)
    {
        if (export is "xlsx" or "pdf" || deleted)
            return await base.Index(q, sort, dir, page, export, deleted);
        int? departmentId = int.TryParse(Request.Query["DepartmentId"], out var deptId) ? deptId : null;
        int? semesterId = int.TryParse(Request.Query["SemesterId"], out var semId) ? semId : null;
        int? subjectId = int.TryParse(Request.Query["SubjectId"], out var subId) ? subId : null;
        int? examinationId = int.TryParse(Request.Query["ExaminationId"], out var exId) ? exId : null;
        var vm = await Svc<ExamService>().BuildMarksOverviewAsync("Admin", "Marks", Title, departmentId: departmentId, semesterId: semesterId, subjectId: subjectId, examinationId: examinationId, q: q, page: page, academicSessionId: int.TryParse(Request.Query["AcademicSessionId"].ToString(), out var asid) ? asid : null);
        return View("~/Views/Shared/Marks/Overview.cshtml", vm);
    }
}

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class ResultsController : CrudController<Result>
{
    protected override string Title => "Results (GPA & CGPA)";
    protected override bool CanCreate => false; protected override bool CanEdit => false;
    protected override string[]? ListProps => new[] { "ExaminationId", "StudentId", "TotalMarks", "ObtainedMarks", "Percentage", "Gpa", "Cgpa", "Grade", "IsPass", "IsPublished" };

    public override async Task<IActionResult> Index(string? q, string? sort, string? dir, int page = 1, string? export = null, bool deleted = false)
    {
        if (export is "xlsx" or "pdf" || deleted)
            return await base.Index(q, sort, dir, page, export, deleted);
        string Q(string k1, string k2) { var v = Request.Query[k1].ToString(); return string.IsNullOrEmpty(v) ? Request.Query[k2].ToString() : v; }
        int? departmentId = int.TryParse(Q("DepartmentId", "departmentId"), out var did) ? did : null;
        int? academicSessionId = int.TryParse(Q("AcademicSessionId", "academicSessionId"), out var asid) ? asid : null;
        int? semesterId = int.TryParse(Q("SemesterId", "semesterId"), out var semId) ? semId : null;
        int? examinationId = int.TryParse(Q("ExaminationId", "examinationId"), out var exId) ? exId : null;
        var vm = await Svc<ExamService>().BuildStudentResultDirectoryAsync("Admin", Title, departmentId, academicSessionId, semesterId, examinationId, q, page, showDepartmentFilter: true);
        return View("~/Views/Shared/Results/StudentDirectory.cshtml", vm);
    }
}

// ======================= Fees =======================
[Area("Admin"), Authorize(Roles = Roles.Staff)] public class FeeStructuresController : FeeStructuresBase { }
[Area("Admin"), Authorize(Roles = Roles.Staff)] public class ScholarshipsController : ScholarshipsBase { }
[Area("Admin"), Authorize(Roles = Roles.Staff)] public class StudentFeesController : StudentFeesBase { }
[Area("Admin"), Authorize(Roles = Roles.Staff)] public class PaymentsController : PaymentsBase { }

// ======================= Library =======================
[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class BookCategoriesController : CrudController<BookCategory> { protected override string Title => "Book Categories"; }

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class BooksController : CrudController<Book>
{
    protected override string Title => "Books";
    protected override string[]? ListProps => new[] { "Title", "Author", "Isbn", "BookCategoryId", "TotalCopies", "AvailableCopies", "Shelf" };
    protected override Task<string?> ValidateAsync(Book e, bool isNew) => Task.FromResult<string?>(e.AvailableCopies > e.TotalCopies ? "Available copies cannot exceed total copies." : null);
    protected override async Task BeforeSaveAsync(Book e, bool isNew)
    {
        if (isNew) e.AvailableCopies = e.TotalCopies;
        else { var issued = await Db.BookIssues.CountAsync(i => i.BookId == e.Id && i.ReturnDate == null); e.AvailableCopies = Math.Max(0, e.TotalCopies - issued); }
    }
}

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class BookIssuesController : CrudController<BookIssue>
{
    protected override string Title => "Book Issues";
    protected override bool CanEdit => false; protected override bool CanDelete => false;
    protected override string[]? ListProps => new[] { "BookId", "StudentId", "IssueDate", "DueDate", "ReturnDate", "Fine" };
    protected override List<RowAction> RowActions => new() { new("Return", "Return", "bi-box-arrow-in-left", "btn-success", true, "Mark this book as returned?", "ReturnDate", "-") };
    protected override Task OnCreatedDefaults(BookIssue e)
    {
        e.DueDate = e.IssueDate.AddDays(int.TryParse(Svc<SiteService>().Get("LibraryLoanDays", "14"), out var d) ? d : 14);
        return Task.CompletedTask;
    }
    protected override async Task<string?> ValidateAsync(BookIssue e, bool isNew)
    {
        var book = await Db.Books.FindAsync(e.BookId);
        if (book == null) return "Book not found.";
        if (book.AvailableCopies <= 0) return "No copies of this book are currently available.";
        if (e.DueDate < e.IssueDate) return "Due date cannot be before the issue date.";
        if (await Db.BookIssues.AnyAsync(i => i.BookId == e.BookId && i.StudentId == e.StudentId && i.ReturnDate == null)) return "This student already has this book.";
        return null;
    }
    protected override async Task AfterSaveAsync(BookIssue e, bool isNew)
    {
        if (!isNew) return;
        var b = await Db.Books.FindAsync(e.BookId);
        b!.AvailableCopies--;
        await Db.SaveChangesAsync();
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Return(int id)
    {
        var i = await Db.BookIssues.FirstOrDefaultAsync(x => x.Id == id);
        if (i == null) return NotFound();
        if (i.ReturnDate != null) { TempData["Error"] = "Already returned."; return RedirectToAction(nameof(Index)); }
        var today = DateOnly.FromDateTime(DateTime.Today);
        i.ReturnDate = today;
        var perDay = decimal.TryParse(Svc<SiteService>().Get("LibraryFinePerDay", "5"), out var f) ? f : 5;
        i.Fine = today > i.DueDate ? (today.DayNumber - i.DueDate.DayNumber) * perDay : 0;
        var b = await Db.Books.FindAsync(i.BookId);
        if (b != null) b.AvailableCopies = Math.Min(b.TotalCopies, b.AvailableCopies + 1);
        await Db.SaveChangesAsync();
        await Audit.LogAsync("ReturnBook", "BookIssue", $"Issue #{id}, fine {i.Fine}");
        TempData["Success"] = i.Fine > 0 ? $"Book returned. Overdue fine: Rs {i.Fine:N0}." : "Book returned.";
        return RedirectToAction(nameof(Index));
    }
}

// ======================= Notices & events =======================
public abstract class ScopedNoticesBase : CrudController<Notice>
{
    protected override string Title => "Notices & Announcements";
    protected override string SearchPlaceholder => "Search notices by title or details...";
    protected override string[]? ListProps => new[] { "Title", "Audience", "DepartmentId", "SemesterId", "CreatedByName", "PublishedOn", "IsPublished" };

    protected string? CurrentUserId => Svc<CurrentPerson>().UserId;

    protected bool IsOwnNotice(Notice e) =>
        !string.IsNullOrEmpty(e.CreatedByUserId) && e.CreatedByUserId == CurrentUserId;

    protected override bool CanEditEntity(Notice e) => CanEdit && IsOwnNotice(e);
    protected override bool CanDeleteEntity(Notice e) => CanDelete && IsOwnNotice(e);

    protected override async Task BeforeSaveAsync(Notice e, bool isNew)
    {
        if (e.Audience != Audience.Students)
            e.SemesterId = null;

        var uid = CurrentUserId;
        if (isNew || string.IsNullOrEmpty(e.CreatedByUserId))
        {
            e.CreatedByUserId = uid;
            var u = uid == null ? null : await Db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == uid);
            var role = AreaName switch
            {
                "Admin" => Roles.Admin,
                "HOD" => Roles.HOD,
                "Teacher" => Roles.Teacher,
                _ => User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? AreaName
            };
            var name = !string.IsNullOrWhiteSpace(u?.FullName) ? u.FullName : (User.Identity?.Name ?? "System");
            e.CreatedByName = $"{name} ({role})";
        }
    }

    protected override async Task AfterSaveAsync(Notice e, bool isNew)
    {
        if (!isNew || !e.IsPublished) return;
        await NoticeNotificationHelper.NotifyAsync(Db, e, CurrentUserId);
    }
}

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class NoticesController : ScopedNoticesBase { }

public static class NoticeNotificationHelper
{
    public static async Task NotifyAsync(AppDbContext db, Notice e, string? currentActorUserId = null)
    {
        var senderId = !string.IsNullOrWhiteSpace(e.CreatedByUserId) ? e.CreatedByUserId : currentActorUserId;
        var notified = new HashSet<string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(senderId))
            notified.Add(senderId); // Never send a notice notification to the creator/sender themselves
        if (!string.IsNullOrWhiteSpace(currentActorUserId))
            notified.Add(currentActorUserId);

        if (e.Audience == Audience.Students)
        {
            var studentUserIds = await new NoticeAudienceService(db).StudentUserIdsForNoticeAsync(e);
            foreach (var uid in studentUserIds.Where(u => !string.IsNullOrWhiteSpace(u) && notified.Add(u)))
                db.Notifications.Add(new Notification { UserId = uid, Category = "Notices", Title = "Notice: " + e.Title, Message = e.Body.Truncate(200), Url = "/Student/Notices" });
            await db.SaveChangesAsync();
            return;
        }

        // If Audience is Everyone, scope student delivery cleanly (Admin=all/dept, HOD=own dept, Teacher=taught students)
        if (e.Audience == Audience.Everyone)
        {
            var studentUserIds = await new NoticeAudienceService(db).StudentUserIdsForNoticeAsync(e);
            foreach (var uid in studentUserIds.Where(u => !string.IsNullOrWhiteSpace(u) && notified.Add(u)))
                db.Notifications.Add(new Notification { UserId = uid, Category = "Notices", Title = "Notice: " + e.Title, Message = e.Body.Truncate(200), Url = "/Student/Notices" });
        }

        var isDeptScoped = e.DepartmentId.HasValue;
        var isTeacherScoped = (e.CreatedByName ?? "").EndsWith("(Teacher)", StringComparison.OrdinalIgnoreCase);

        var roles = e.Audience switch
        {
            Audience.Teachers => new[] { Roles.Teacher },
            Audience.HOD => new[] { Roles.HOD },
            Audience.TeachersAndHOD => new[] { Roles.Teacher, Roles.HOD },
            Audience.Staff => new[] { Roles.Admin, Roles.Accountant },
            _ => (isDeptScoped || isTeacherScoped)
                ? new[] { Roles.Teacher, Roles.HOD }
                : new[] { Roles.Teacher, Roles.HOD, Roles.Accountant, Roles.Admin }
        };
        foreach (var r in roles)
        {
            var url = r switch
            {
                Roles.Student => "/Student/Notices",
                Roles.HOD => "/HOD/Notices",
                Roles.Admin => "/Admin/Notices",
                Roles.Accountant => "/Accountant/Notices",
                _ => "/Teacher/Notices"
            };
            List<string> userIds;
            if (isDeptScoped && r == Roles.Teacher)
            {
                userIds = await db.Teachers.AsNoTracking()
                    .Where(t => t.Status == PersonStatus.Active && t.UserId != null && t.DepartmentId == e.DepartmentId!.Value)
                    .Select(t => t.UserId!)
                    .Distinct()
                    .ToListAsync();
            }
            else if (isDeptScoped && r == Roles.HOD)
            {
                userIds = await db.Departments.AsNoTracking()
                    .Where(d => d.Id == e.DepartmentId!.Value && d.HodTeacher != null && d.HodTeacher.UserId != null)
                    .Select(d => d.HodTeacher!.UserId!)
                    .Distinct()
                    .ToListAsync();
            }
            else
            {
                var roleIds = await db.Roles.AsNoTracking().Where(x => x.Name == r).Select(x => x.Id).ToListAsync();
                userIds = await db.UserRoles.AsNoTracking()
                    .Where(ur => roleIds.Contains(ur.RoleId))
                    .Join(db.Users.AsNoTracking().Where(u => u.IsActive && u.IsApproved), ur => ur.UserId, u => u.Id, (ur, u) => u.Id)
                    .Distinct()
                    .ToListAsync();
            }
            foreach (var uid in userIds.Where(u => !string.IsNullOrWhiteSpace(u) && notified.Add(u)))
            {
                db.Notifications.Add(new Notification { UserId = uid, Category = "Notices", Title = "Notice: " + e.Title, Message = e.Body.Truncate(200), Url = url });
            }
        }
        await db.SaveChangesAsync();
    }
}

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class EventsController : CrudController<Event> { protected override string Title => "Events"; }

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class ComplaintsController : ComplaintsBase { }
