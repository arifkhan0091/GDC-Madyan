using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using CollegeMS.Controllers;
using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.AdminArea;

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class DashboardController : AnalyticsDashboardBase { }

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class ReportsController : ReportsBase { }

// ---------------- Website CMS ----------------
[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class WebsitePagesController : CrudController<WebsitePage>
{
    protected override string Title => "Website Pages";
    protected override string[]? ListProps => new[] { "Title", "Slug", "PageType", "SortOrder", "IsPublished" };
    protected override string DefaultSort => "SortOrder";
    protected override List<RowAction> RowActions => new()
    {
        new("View", "Preview", "bi-box-arrow-up-right", "btn-outline-primary"),
        new("Sections", "Index", "bi-layout-text-window", Controller: "WebsiteSections", IdParam: "WebsitePageId"),
        new("Publish", "Toggle", "bi-eye", "btn-success", true, null, "IsPublished", "No"),
        new("Unpublish", "Toggle", "bi-eye-slash", "btn-outline-warning", true, null, "IsPublished", "Yes"),
    };
    protected override async Task<string?> ValidateAsync(WebsitePage e, bool isNew)
    {
        e.Slug = e.Slug.Trim().ToLowerInvariant();
        return await Db.WebsitePages.AnyAsync(p => p.Slug == e.Slug && p.Id != e.Id) ? "Another page already uses this slug." : null;
    }
    protected override Task AfterSaveAsync(WebsitePage e, bool isNew) { Svc<SiteService>().Invalidate(); return Task.CompletedTask; }
    public async Task<IActionResult> Preview(int id)
    {
        var p = await Db.WebsitePages.FindAsync(id);
        return p == null ? NotFound() : Redirect("/p/" + p.Slug);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(int id)
    {
        var p = await Db.WebsitePages.FindAsync(id);
        if (p == null) return NotFound();
        p.IsPublished = !p.IsPublished;
        await Db.SaveChangesAsync();
        await Audit.LogAsync(p.IsPublished ? "Publish" : "Unpublish", "WebsitePage", p.Title);
        TempData["Success"] = p.IsPublished ? "Page published." : "Page unpublished.";
        return RedirectToAction(nameof(Index));
    }
}

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class WebsiteSectionsController : CrudController<WebsiteSection>
{
    protected override string Title => "Homepage & Page Sections";
    protected override string[]? ListProps => new[] { "Title", "Type", "WebsitePageId", "SortOrder", "IsEnabled" };
    protected override string DefaultSort => "SortOrder";
    protected override object? GroupKey(WebsiteSection e) => e.WebsitePageId;
    protected override List<RowAction> RowActions => new()
    {
        new("Up", "Up", "bi-arrow-up", "btn-outline-secondary"),
        new("Down", "Down", "bi-arrow-down", "btn-outline-secondary"),
        new("Enable", "Toggle", "bi-toggle-off", "btn-success", true, null, "IsEnabled", "No"),
        new("Disable", "Toggle", "bi-toggle-on", "btn-outline-warning", true, null, "IsEnabled", "Yes"),
    };
    protected override List<RowAction> ToolbarActions => new() { new("Preview homepage", "Index", "bi-box-arrow-up-right", "btn-outline-primary", Controller: "Home") };
    protected override Task AfterSaveAsync(WebsiteSection e, bool isNew) { Svc<SiteService>().Invalidate(); return Task.CompletedTask; }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(int id)
    {
        var s = await Db.WebsiteSections.FindAsync(id);
        if (s == null) return NotFound();
        s.IsEnabled = !s.IsEnabled;
        await Db.SaveChangesAsync();
        await Audit.LogAsync(s.IsEnabled ? "Enable" : "Disable", "WebsiteSection", s.Title);
        return RedirectToAction(nameof(Index));
    }
}

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class WebsiteMenusController : CrudController<WebsiteMenu>
{
    protected override string Title => "Navigation Menus";
    protected override string[]? ListProps => new[] { "Title", "Url", "Location", "ParentId", "SortOrder", "IsActive" };
    protected override string DefaultSort => "SortOrder";
    protected override object? GroupKey(WebsiteMenu e) => (e.Location, e.ParentId);
    protected override List<RowAction> RowActions => new()
    {
        new("Up", "Up", "bi-arrow-up", "btn-outline-secondary"),
        new("Down", "Down", "bi-arrow-down", "btn-outline-secondary"),
    };
    protected override Task<string?> ValidateAsync(WebsiteMenu e, bool isNew) =>
        Task.FromResult<string?>(e.ParentId == e.Id && e.Id != 0 ? "A menu cannot be its own parent." : null);
    protected override Task AfterSaveAsync(WebsiteMenu e, bool isNew) { Svc<SiteService>().Invalidate(); return Task.CompletedTask; }
}

public class SettingDef { public string Key { get; init; } = ""; public string Label { get; init; } = ""; public string Group { get; init; } = ""; public string Type { get; init; } = "text"; public string[]? Options { get; init; } public string? Help { get; init; } }

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class SettingsController : Controller
{
    private readonly AppDbContext _db; private readonly SiteService _site; private readonly FileService _files; private readonly AuditService _audit; private readonly IConfiguration _cfg;
    public SettingsController(AppDbContext db, SiteService site, FileService files, AuditService audit, IConfiguration cfg) { _db = db; _site = site; _files = files; _audit = audit; _cfg = cfg; }

    public static readonly List<SettingDef> Defs = new()
    {
        new() { Key = "CollegeName", Label = "College Name", Group = "Branding" },
        new() { Key = "Tagline", Label = "Tagline", Group = "Branding" },
        new() { Key = "Logo", Label = "College Logo", Group = "Branding", Type = "image" },
        new() { Key = "Favicon", Label = "Favicon", Group = "Branding", Type = "image", Help = "PNG / ICO, square." },
        new() { Key = "SiteTitle", Label = "Website Title (browser tab)", Group = "Branding" },
        new() { Key = "SiteDescription", Label = "Website Description (SEO)", Group = "Branding", Type = "textarea" },
        new() { Key = "Email", Label = "Email", Group = "Contact" },
        new() { Key = "Phone", Label = "Phone", Group = "Contact" },
        new() { Key = "Address", Label = "Address", Group = "Contact", Type = "textarea" },
        new() { Key = "MapUrl", Label = "Google Maps Embed URL", Group = "Contact", Help = "Optional. Paste the iframe src link." },
        new() { Key = "DirectoryCampusAddress", Label = "Campus Physical Address & Postal Code", Group = "Institutional Directory", Type = "textarea", Help = "Full campus address displayed under Institutional Directory on Contact page." },
        new() { Key = "DirectoryMainPhone", Label = "Main Office Phone Number", Group = "Institutional Directory", Help = "e.g. +92 946 881234" },
        new() { Key = "DirectoryAdmissionsPhone", Label = "Admissions Desk Phone Number", Group = "Institutional Directory", Help = "e.g. +92 946 881235" },
        new() { Key = "DirectoryGeneralEmail", Label = "General Inquiries Email", Group = "Institutional Directory", Help = "e.g. info@gdcmadyan.edu.pk" },
        new() { Key = "DirectoryPrincipalEmail", Label = "Principal Office Email", Group = "Institutional Directory", Help = "e.g. principal@gdcmadyan.edu.pk" },
        new() { Key = "DirectoryExamsEmail", Label = "Examination Office Email", Group = "Institutional Directory", Help = "e.g. controller.exams@gdcmadyan.edu.pk" },
        new() { Key = "DirectoryOfficeHoursWeekdays", Label = "Office Hours (Weekdays)", Group = "Institutional Directory", Help = "e.g. Monday – Friday: 08:00 AM – 02:00 PM" },
        new() { Key = "DirectoryOfficeHoursWeekend", Label = "Office Hours (Weekend)", Group = "Institutional Directory", Help = "e.g. Saturday – Sunday: Closed" },
        new() { Key = "DirectoryAccreditationText", Label = "Public Institution Accreditation Text", Group = "Institutional Directory", Type = "textarea", Help = "Institutional regulation and university affiliation badge note." },
        new() { Key = "DirectoryCallOfficeNumber", Label = "Call Office Directory Phone Number", Group = "Institutional Directory", Help = "Phone number dialed when clicking 'Call Office Directory' in hero banner." },
        new() { Key = "DirectoryMapEmbedUrl", Label = "Google Maps Embed URL", Group = "Institutional Directory", Type = "textarea", Help = "Iframe src link for the interactive campus location map." },
        new() { Key = "DirectoryMapExternalUrl", Label = "Google Maps External Link", Group = "Institutional Directory", Help = "External Google Maps link when clicking 'Open in Maps'." },
        new() { Key = "Facebook", Label = "Facebook URL", Group = "Social" },
        new() { Key = "Twitter", Label = "X / Twitter URL", Group = "Social" },
        new() { Key = "YouTube", Label = "YouTube URL", Group = "Social" },
        new() { Key = "Instagram", Label = "Instagram URL", Group = "Social" },
        new() { Key = "PrimaryColor", Label = "Primary Color", Group = "Design", Type = "color" },
        new() { Key = "SecondaryColor", Label = "Secondary Color", Group = "Design", Type = "color" },
        new() { Key = "AccentColor", Label = "Accent Color", Group = "Design", Type = "color" },
        new() { Key = "Theme", Label = "Theme", Group = "Design", Type = "select", Options = new[] { "white", "black" } },
        new() { Key = "FontFamily", Label = "Font Family (CSS)", Group = "Design", Type = "select", Options = new[] { "'Segoe UI', system-ui, sans-serif", "Georgia, serif", "'Trebuchet MS', sans-serif", "Verdana, sans-serif", "'Courier New', monospace" } },
        new() { Key = "LayoutWidth", Label = "Layout Width", Group = "Design", Type = "select", Options = new[] { "full", "boxed" } },
        new() { Key = "FooterAbout", Label = "Footer About Text", Group = "Footer", Type = "textarea" },
        new() { Key = "CopyrightText", Label = "Copyright Text", Group = "Footer" },
        new() { Key = "AdmissionsOpen", Label = "Online Admissions Open", Group = "PublicAdmissions", Type = "select", Options = new[] { "true", "false" }, Help = "Enable or disable public online admission submissions across the college website." },
        new() { Key = "AdmissionAnnouncementText", Label = "Public Admission Banner Text", Group = "PublicAdmissions", Help = "Displayed in the hero badge and topbar on the public website." },
        new() { Key = "ShowStatStudents", Label = "Show Active Students Stat on Website", Group = "PublicAdmissions", Type = "select", Options = new[] { "true", "false" } },
        new() { Key = "ShowStatTeachers", Label = "Show Active Faculty Stat on Website", Group = "PublicAdmissions", Type = "select", Options = new[] { "true", "false" } },
        new() { Key = "ShowStatDepartments", Label = "Show Active Departments Stat on Website", Group = "PublicAdmissions", Type = "select", Options = new[] { "true", "false" } },
        new() { Key = "ShowStatPrograms", Label = "Show Academic Programs Stat on Website", Group = "PublicAdmissions", Type = "select", Options = new[] { "true", "false" } },
        new() { Key = "AcademicCatalogBadge", Label = "Homepage Programs Badge / Subheading", Group = "PublicAdmissions", Help = "Subheading above the Homepage Academic Programs panel (e.g. Live Academic Catalog)." },
        new() { Key = "AcademicCatalogTitle", Label = "Homepage Programs Section Title", Group = "PublicAdmissions", Help = "Main heading of the Homepage Academic Programs panel (e.g. Our Academic Programs)." },
        new() { Key = "PassPercentage", Label = "Pass Percentage", Group = "Academic", Type = "number" },
        new() { Key = "LibraryLoanDays", Label = "Library Loan Period (days)", Group = "Academic", Type = "number" },
        new() { Key = "LibraryFinePerDay", Label = "Library Fine per Day (Rs)", Group = "Academic", Type = "number" },
        new() { Key = "SmtpHost", Label = "SMTP Server Host (e.g. smtp.gmail.com)", Group = "Academic", Help = "Optional. Used to email Contact Us replies, Password Reset OTPs, and Student enrollment credentials." },
        new() { Key = "SmtpPort", Label = "SMTP Port (e.g. 587)", Group = "Academic" },
        new() { Key = "SmtpUser", Label = "SMTP Username / Email", Group = "Academic" },
        new() { Key = "SmtpPassword", Label = "SMTP App Password", Group = "Academic" },
        new() { Key = "SmtpFromEmail", Label = "From Email Address", Group = "Academic" },
        new() { Key = "EmailOtpEnabled", Label = "Enable Email OTP Verification", Group = "Academic", Type = "checkbox", Help = "Require email OTP verification for admission and password reset." },
        new() { Key = "SmsOtpEnabled", Label = "Enable SMS OTP Verification", Group = "Academic", Type = "checkbox", Help = "Send OTP codes via SMS (requires configured SMS gateway)." },
        new() { Key = "WhatsAppOtpEnabled", Label = "Enable WhatsApp OTP Delivery", Group = "Academic", Type = "checkbox", Help = "Deliver OTP codes via WhatsApp Cloud API when phone is available." },
        new() { Key = "SmsProviderName", Label = "SMS Gateway Provider (e.g. Twilio / Jazz / Telenor)", Group = "Academic", Help = "Optional SMS provider name." },
        new() { Key = "SmsApiKey", Label = "SMS Gateway API Key / Secret", Group = "Academic", Help = "API key or token for SMS gateway." },
        new() { Key = "WhatsAppApiUrl", Label = "WhatsApp Business Cloud API URL", Group = "Academic", Help = "e.g. https://graph.facebook.com/v20.0/{PHONE_NUMBER_ID}/messages (or Twilio / UltraMsg endpoint for WhatsApp OTP delivery)." },
        new() { Key = "WhatsAppPhoneNumberId", Label = "WhatsApp Phone Number ID / Sender", Group = "Academic", Help = "Meta WhatsApp Business Phone Number ID or sender phone number." },
        new() { Key = "WhatsAppAccessToken", Label = "WhatsApp API Access Token", Group = "Academic", Help = "Bearer access token for WhatsApp Business API OTP delivery." }
    };

    [HttpPost, IgnoreAntiforgeryToken, AllowAnonymous, Route("/Admin/Settings/SetTheme"), Route("/SetTheme")]
    public async Task<IActionResult> SetTheme(string? theme)
    {
        var isDark = string.Equals(theme, "black", StringComparison.OrdinalIgnoreCase)
                  || string.Equals(theme, "dark", StringComparison.OrdinalIgnoreCase);
        var clean = isDark ? "black" : "white";
        var legacy = isDark ? "dark" : "light";
        var cookieOpt = new CookieOptions
        {
            Path = "/",
            Expires = DateTimeOffset.UtcNow.AddYears(1),
            SameSite = SameSiteMode.Lax,
            HttpOnly = false
        };
        Response.Cookies.Append("theme", clean, cookieOpt);
        Response.Cookies.Append("cms_theme", clean, cookieOpt);
        Response.Cookies.Append("admin_theme", clean, cookieOpt);
        Response.Cookies.Append("pub_theme", clean, cookieOpt);
        Response.Cookies.Append("gdc_theme", clean, cookieOpt);

        if (User.IsInRole(Roles.Admin))
        {
            var row = await _db.WebsiteSettings.FirstOrDefaultAsync(s => s.Key == "Theme");
            if (row == null) _db.WebsiteSettings.Add(new WebsiteSetting { Key = "Theme", Value = clean, Group = "Design" });
            else row.Value = clean;
            await _db.SaveChangesAsync();
            _site.Invalidate();
        }

        return Json(new { ok = true, theme = clean, legacyTheme = legacy });
    }

    private static string[] Groups(string scope) => scope == "system" ? new[] { "Academic" } : new[] { "Branding", "Institutional Directory", "Contact", "Social", "Design", "Footer" };

    public IActionResult Index(string scope = "website")
    {
        ViewBag.Scope = scope;
        ViewBag.Groups = Groups(scope);
        ViewBag.Values = _site.All();
        if (scope == "system")
        {
            var csb = new Npgsql.NpgsqlConnectionStringBuilder(_cfg.GetConnectionString("DefaultConnection"));
            ViewBag.Db = $"Host={csb.Host}; Port={csb.Port}; Database={csb.Database}; Username={csb.Username}";
        }
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Index(string scope, IFormCollection form)
    {
        var errors = new List<string>();
        var existing = await _db.WebsiteSettings.ToListAsync();
        foreach (var d in Defs.Where(d => Groups(scope).Contains(d.Group)))
        {
            string? value;
            if (d.Type == "image")
            {
                var f = form.Files[d.Key];
                if (f is { Length: > 0 })
                {
                    var (url, err) = await _files.SaveAsync(f, "branding", true, recordMedia: false);
                    if (err != null) { errors.Add($"{d.Label}: {err}"); continue; }
                    value = url;
                }
                else value = form[d.Key + "_remove"] == "true" ? "" : existing.FirstOrDefault(s => s.Key == d.Key)?.Value;
            }
            else
            {
                if (!form.ContainsKey(d.Key)) continue;
                value = form[d.Key].ToString().Trim();
            }
            if (d.Type == "color" && !Regex.IsMatch(value ?? "", "^#[0-9a-fA-F]{6}$")) { errors.Add($"{d.Label}: invalid color."); continue; }
            if (d.Type == "number" && !decimal.TryParse(value, out var n)) { errors.Add($"{d.Label}: must be a number."); continue; }
            if (d.Key == "PassPercentage" && (decimal.Parse(value!) is < 1 or > 100)) { errors.Add("Pass percentage must be between 1 and 100."); continue; }
            if (d.Key is "CollegeName" && string.IsNullOrWhiteSpace(value)) { errors.Add("College name is required."); continue; }
            var row = existing.FirstOrDefault(s => s.Key == d.Key);
            if (row == null) _db.WebsiteSettings.Add(new WebsiteSetting { Key = d.Key, Value = value, Group = d.Group });
            else row.Value = value;
        }
        await _db.SaveChangesAsync();
        _site.Invalidate();

        if (scope == "website" && form.ContainsKey("Theme"))
        {
            var thVal = form["Theme"].ToString().Trim().ToLowerInvariant();
            var cleanTh = (thVal == "black" || thVal == "dark") ? "black" : "white";
            var cookieOpt = new CookieOptions
            {
                Path = "/",
                Expires = DateTimeOffset.UtcNow.AddYears(1),
                SameSite = SameSiteMode.Lax,
                HttpOnly = false
            };
            Response.Cookies.Append("theme", cleanTh, cookieOpt);
            Response.Cookies.Append("cms_theme", cleanTh, cookieOpt);
            Response.Cookies.Append("admin_theme", cleanTh, cookieOpt);
            Response.Cookies.Append("pub_theme", cleanTh, cookieOpt);
            Response.Cookies.Append("gdc_theme", cleanTh, cookieOpt);
        }

        await _audit.LogAsync("Update", "Settings", scope + " settings updated");
        if (errors.Count > 0) TempData["Error"] = string.Join(" ", errors); else TempData["Success"] = "Settings saved. Changes are live on the website.";
        return RedirectToAction(nameof(Index), new { scope });
    }
}

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class MediaController : Controller
{
    private readonly AppDbContext _db; private readonly FileService _files; private readonly AuditService _audit;
    public MediaController(AppDbContext db, FileService files, AuditService audit) { _db = db; _files = files; _audit = audit; }

    public async Task<IActionResult> Index()
    {
        ViewBag.Teachers = await _db.Teachers.AsNoTracking().Include(t => t.Department).OrderBy(t => t.FullName).ToListAsync();
        return View(await _db.MediaFiles.AsNoTracking().OrderByDescending(m => m.Id).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> UpdateTeacherGallery(int id, bool showInGallery, IFormFile? photo, bool removePhoto = false)
    {
        var t = await _db.Teachers.FindAsync(id);
        if (t == null) return NotFound();
        t.ShowInGallery = showInGallery;
        if (photo is { Length: > 0 })
        {
            var (url, err) = await _files.SaveAsync(photo, "teacher", imagesOnly: true, recordMedia: false);
            if (err != null) { TempData["Error"] = err; return RedirectToAction(nameof(Index)); }
            t.Photo = url;
            t.ShowInGallery = true;
        }
        else if (removePhoto) t.Photo = null;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("UpdateGallery", "Teacher", $"{t.FullName} (ShowInGallery={t.ShowInGallery})");
        TempData["Success"] = $"Gallery settings updated for {t.FullName}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Upload(List<IFormFile> files, string? caption)
    {
        int ok = 0; var errs = new List<string>();
        var cleanCaption = caption?.Trim();
        foreach (var f in files)
        {
            var (url, err) = await _files.SaveAsync(f, "media", true, recordMedia: false);
            if (err != null) errs.Add(err);
            else
            {
                ok++;
                _db.MediaFiles.Add(new MediaFile
                {
                    FileName = Path.GetFileName(f.FileName),
                    Path = url!,
                    ContentType = f.ContentType,
                    Size = f.Length,
                    Caption = cleanCaption,
                    ShowInGallery = true
                });
            }
        }
        if (ok > 0)
        {
            await _db.SaveChangesAsync();
            TempData["Success"] = $"{ok} photo(s) uploaded successfully to gallery.";
        }
        if (errs.Count > 0) TempData["Error"] = string.Join(" ", errs);
        if (files.Count == 0) TempData["Error"] = "Choose at least one image.";
        await _audit.LogAsync("Upload", "MediaFile", $"{ok} files: {cleanCaption}");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Update(int id, string? caption, bool showInGallery)
    {
        var m = await _db.MediaFiles.FindAsync(id);
        if (m == null) return NotFound();
        m.Caption = caption?.Trim();
        m.ShowInGallery = showInGallery;
        await _db.SaveChangesAsync();
        TempData["Success"] = "Media updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var m = await _db.MediaFiles.FindAsync(id);
        if (m == null) return NotFound();
        m.IsDeleted = true;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Delete", "MediaFile", m.FileName);
        TempData["Success"] = "Media removed.";
        return RedirectToAction(nameof(Index));
    }
}

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class AuditLogsController : Controller
{
    private readonly AppDbContext _db;
    public AuditLogsController(AppDbContext db) { _db = db; }
    public async Task<IActionResult> Index(string? q, int page = 1)
    {
        var query = _db.AuditLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(a => EF.Functions.ILike(a.UserName, $"%{q}%") || EF.Functions.ILike(a.Action, $"%{q}%") || EF.Functions.ILike(a.Entity, $"%{q}%") || (a.Details != null && EF.Functions.ILike(a.Details, $"%{q}%")));
        var total = await query.CountAsync();
        var pages = Math.Max(1, (int)Math.Ceiling(total / 25.0));
        page = Math.Clamp(page, 1, pages);
        ViewBag.Q = q; ViewBag.Page = page; ViewBag.Pages = pages; ViewBag.Total = total;
        return View(await query.OrderByDescending(a => a.At).Skip((page - 1) * 25).Take(25).ToListAsync());
    }
}

// ---------------- Users ----------------
public class UserFormVm
{
    public string? Id { get; set; }
    [Required, StringLength(60)] public string UserName { get; set; } = "";
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required, StringLength(120)] public string FullName { get; set; } = "";
    [Required] public string Role { get; set; } = Roles.Teacher;
    [DataType(DataType.Password)] public string? Password { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsApproved { get; set; } = true;
    /// <summary>Primary Department for Teacher / HOD / Student roles (for HOD role = the department this person heads).</summary>
    public int? DepartmentId { get; set; }
    /// <summary>Additional teaching departments for a Teacher / HOD (multi-department assignment).</summary>
    public List<int> AdditionalDepartmentIds { get; set; } = new();
}
public class UserRowVm
{
    public ApplicationUser User { get; set; } = null!;
    public string Roles { get; set; } = "";
    public string? RollNo { get; set; }
    public string? SubInfo { get; set; }
    public int? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public List<int> AssociatedDepartmentIds { get; set; } = new();
    public List<string> AssociatedDepartmentNames { get; set; } = new();
    public bool IsStudent => Roles == CollegeMS.Models.Roles.Student;
    public bool CanModifyRow { get; set; } = true;
    public bool IsApproved => User.IsApproved;
    public string? RequestedRole => User.RequestedRole;
    public string? RejectionReason => User.RejectionReason;
    public DateTime? ApprovedAt => User.ApprovedAt;
}

[Area("Admin"), Authorize(Roles = Roles.Admin)]
public class UsersController : Controller
{
    private readonly UserManager<ApplicationUser> _um;
    private readonly AppDbContext _db;
    private readonly NumberService _nums;
    private readonly AuditService _audit;
    public UsersController(UserManager<ApplicationUser> um, AppDbContext db, NumberService nums, AuditService audit)
    {
        _um = um; _db = db; _nums = nums; _audit = audit;
    }

    private bool IsAdminUser => User.IsInRole(Roles.Admin);
    private bool IsHodOnly => false;

    private IReadOnlyList<string> AssignableRoles => Roles.All;

    /// <summary>Once a person is a Teacher / HOD they can never be turned into a Student.</summary>
    private async Task<bool> IsTeacherPersonAsync(ApplicationUser u, IEnumerable<string> currentRoles)
        => currentRoles.Any(r => r is Roles.Teacher or Roles.HOD) || await _db.Teachers.AnyAsync(t => t.UserId == u.Id);

    private const string TeacherToStudentMsg = "A Teacher / HOD cannot be changed to a Student. Once a person is a teacher, they remain a teacher.";

    private IReadOnlyList<string> RolesFor(string currentRole)
        => currentRole is Roles.Teacher or Roles.HOD ? AssignableRoles.Where(r => r != Roles.Student).ToList() : AssignableRoles;

    private static bool NeedsDepartment(string role) => role is Roles.Teacher or Roles.HOD or Roles.Student;

    /// <summary>Department of the logged-in HOD (null if none).</summary>
    private async Task<int?> HodDeptIdAsync()
    {
        var uid = _um.GetUserId(User);
        var id = await _db.Departments.Where(d => d.HodTeacher!.UserId == uid).Select(d => d.Id).FirstOrDefaultAsync();
        if (id != 0) return id;
        var td = await _db.Teachers.Where(t => t.UserId == uid).Select(t => t.DepartmentId).FirstOrDefaultAsync();
        return td != 0 ? (int?)td : null;
    }

    /// <summary>Admin sees all departments; an HOD only sees their own (used for the department dropdowns).</summary>
    private async Task LoadDepartmentsAsync()
    {
        var q = _db.Departments.AsNoTracking().AsQueryable();
        if (IsHodOnly) { var d = await HodDeptIdAsync(); q = q.Where(x => x.Id == d); }
        ViewBag.Departments = await q.OrderBy(x => x.Name).ToListAsync();
    }

    private async Task DemoteOldHeadAsync(int oldTeacherId)
    {
        var old = await _db.Teachers.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == oldTeacherId);
        if (old?.UserId == null) return;
        var ou = await _um.FindByIdAsync(old.UserId);
        if (ou == null || !await _um.IsInRoleAsync(ou, Roles.HOD)) return;
        await _um.RemoveFromRoleAsync(ou, Roles.HOD);
        if (!await _um.IsInRoleAsync(ou, Roles.Teacher)) await _um.AddToRoleAsync(ou, Roles.Teacher);
        await _um.UpdateSecurityStampAsync(ou);
    }

    /// <summary>Creates / updates the Teacher or Student profile of a user. deptId = chosen primary department. Returns an error message or null.</summary>
    private async Task<string?> SyncProfileAsync(ApplicationUser u, string roleName, int? deptId, List<int>? additionalDeptIds = null)
    {
        if (roleName is Roles.Teacher or Roles.HOD)
        {
            var t = await _db.Teachers.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.UserId == u.Id || x.Email == u.Email);
            if (t == null)
            {
                var useDept = deptId ?? await _db.Departments.OrderBy(d => d.Id).Select(d => d.Id).FirstOrDefaultAsync();
                if (useDept != 0)
                {
                    var email = string.IsNullOrWhiteSpace(u.Email) ? $"{u.UserName}@gdcmadyan.edu.pk" : u.Email;
                    if (await _db.Teachers.IgnoreQueryFilters().AnyAsync(x => x.Email == email))
                        email = $"{u.UserName}.{Guid.NewGuid().ToString("N")[..4]}@gdcmadyan.edu.pk";
                    var extraCsv = additionalDeptIds != null
                        ? TeacherDepartmentHelper.FormatIds(additionalDeptIds.Where(id => id > 0 && id != useDept))
                        : null;
                    t = new Teacher
                    {
                        UserId = u.Id,
                        TeacherCode = await _nums.NextTeacherCodeAsync(),
                        FullName = string.IsNullOrWhiteSpace(u.FullName) ? u.UserName! : u.FullName,
                        Email = email,
                        DepartmentId = useDept,
                        AdditionalDepartmentIds = extraCsv,
                        Designation = roleName == Roles.HOD ? "Head of Department" : "Lecturer",
                        Status = u.IsActive ? PersonStatus.Active : PersonStatus.Inactive
                    };
                    _db.Teachers.Add(t);
                    await _db.SaveChangesAsync();
                }
            }
            else
            {
                t.IsDeleted = false;
                t.UserId = u.Id;
                if (string.IsNullOrWhiteSpace(t.TeacherCode)) t.TeacherCode = await _nums.NextTeacherCodeAsync();
                t.FullName = string.IsNullOrWhiteSpace(u.FullName) ? t.FullName : u.FullName;
                t.Status = u.IsActive ? PersonStatus.Active : PersonStatus.Inactive;
                if (deptId != null) t.DepartmentId = deptId.Value;
                if (additionalDeptIds != null)
                {
                    t.AdditionalDepartmentIds = TeacherDepartmentHelper.FormatIds(
                        additionalDeptIds.Where(id => id > 0 && id != t.DepartmentId));
                }
                await _db.SaveChangesAsync();
            }

            // Keep Department.HodTeacherId in sync with the HOD role (this is what links an HOD to their department)
            if (t != null)
            {
                var heads = await _db.Departments.Where(d => d.HodTeacherId == t.Id).ToListAsync();
                if (roleName == Roles.HOD)
                {
                    var dept = await _db.Departments.FirstOrDefaultAsync(d => d.Id == t.DepartmentId);
                    if (dept != null)
                    {
                        foreach (var h in heads.Where(h => h.Id != dept.Id)) h.HodTeacherId = null; // moved away from another department
                        // Admin assigning an HOD replaces the current head; an HOD adding another HOD keeps the existing head
                        if (dept.HodTeacherId != t.Id && (dept.HodTeacherId == null || IsAdminUser))
                        {
                            if (dept.HodTeacherId != null) await DemoteOldHeadAsync(dept.HodTeacherId.Value);
                            dept.HodTeacherId = t.Id;
                        }
                        await _db.SaveChangesAsync();
                    }
                }
                else if (heads.Count > 0)
                {
                    foreach (var h in heads) h.HodTeacherId = null; // no longer HOD
                    await _db.SaveChangesAsync();
                }
            }
        }
        else if (roleName == Roles.Student)
        {
            var s = await _db.Students.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.UserId == u.Id || x.RegistrationNo == u.UserName || (u.Email != null && x.Email == u.Email));
            if (s == null)
            {
                var course = await _db.Courses.Where(c => deptId == null || c.DepartmentId == deptId).OrderBy(c => c.Id).FirstOrDefaultAsync();
                if (course == null) return "Student profile not created: no program/course exists in the selected department. Add a program to this department first.";
                var semId = await _db.Semesters.OrderBy(x => x.Number).Select(x => (int?)x.Id).FirstOrDefaultAsync();
                var sesId = await _db.AcademicSessions.Where(x => x.IsCurrent).Select(x => (int?)x.Id).FirstOrDefaultAsync();
                var regNo = (u.UserName!.StartsWith("UOS") || u.UserName.StartsWith("GDCM-")) && !await _db.Students.IgnoreQueryFilters().AnyAsync(x => x.RegistrationNo == u.UserName)
                    ? u.UserName
                    : await _nums.NextRegistrationNoAsync();
                s = new Student
                {
                    UserId = u.Id,
                    RegistrationNo = regNo,
                    FullName = string.IsNullOrWhiteSpace(u.FullName) ? u.UserName! : u.FullName,
                    FatherName = "-",
                    Email = u.Email,
                    DepartmentId = course.DepartmentId,
                    CourseId = course.Id,
                    SemesterId = semId,
                    AcademicSessionId = sesId,
                    Status = u.IsActive ? PersonStatus.Active : PersonStatus.Inactive
                };
                _db.Students.Add(s);
                await _db.SaveChangesAsync();
            }
            else
            {
                s.IsDeleted = false;
                s.UserId = u.Id;
                s.FullName = string.IsNullOrWhiteSpace(u.FullName) ? s.FullName : u.FullName;
                s.Status = u.IsActive ? PersonStatus.Active : PersonStatus.Inactive;
                if (deptId != null && s.DepartmentId != deptId.Value)
                {
                    var course = await _db.Courses.Where(c => c.DepartmentId == deptId.Value).OrderBy(c => c.Id).FirstOrDefaultAsync();
                    if (course == null) return "Department not changed: no program/course exists in the selected department.";
                    s.DepartmentId = deptId.Value; s.CourseId = course.Id; s.SectionId = null;
                }
                await _db.SaveChangesAsync();
            }
        }
        return null;
    }

    public async Task<IActionResult> Index(string? q, string? tab, string? role, int? departmentId = null, int page = 1)
    {
        var query = _um.Users.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            var matchingStudentUserIds = await _db.Students.AsNoTracking()
                .Where(s => s.UserId != null && ((s.RollNo != null && EF.Functions.ILike(s.RollNo, $"%{term}%")) || (s.RegistrationNo != null && EF.Functions.ILike(s.RegistrationNo, $"%{term}%"))))
                .Select(s => s.UserId!)
                .ToListAsync();
            query = query.Where(u =>
                EF.Functions.ILike(u.UserName!, $"%{term}%") ||
                EF.Functions.ILike(u.FullName, $"%{term}%") ||
                EF.Functions.ILike(u.Email!, $"%{term}%") ||
                matchingStudentUserIds.Contains(u.Id));
        }
        if (!string.IsNullOrEmpty(role))
        {
            var inRole = (await _um.GetUsersInRoleAsync(role)).Select(u => u.Id).ToList();
            query = query.Where(u => inRole.Contains(u.Id));
        }

        var allUsers = await query.OrderBy(u => u.UserName).ToListAsync();
        var deletedTeacherUserIds = await _db.Teachers.IgnoreQueryFilters().AsNoTracking().Where(t => t.IsDeleted && t.UserId != null).Select(t => t.UserId!).ToListAsync();
        var deletedStudentUserIds = await _db.Students.IgnoreQueryFilters().AsNoTracking().Where(s => s.IsDeleted && s.UserId != null).Select(s => s.UserId!).ToListAsync();
        var recycleBinUserIds = deletedTeacherUserIds.Concat(deletedStudentUserIds).ToHashSet();
        var activeDepts = await _db.Departments.AsNoTracking().Where(d => d.IsActive).ToDictionaryAsync(d => d.Id, d => d);
        var teachers = await _db.Teachers.AsNoTracking().Include(t => t.Department).Where(t => t.UserId != null).ToListAsync();
        var teacherByUserId = teachers.GroupBy(t => t.UserId!).ToDictionary(g => g.Key, g => g.First());
        var students = await _db.Students.AsNoTracking().Include(s => s.Department).Include(s => s.Course).Include(s => s.Semester).Where(s => s.UserId != null).ToListAsync();
        var studentByUserId = students.GroupBy(s => s.UserId!).ToDictionary(g => g.Key, g => g.First());

        // Build multi-department associations for teachers (Home department + AdditionalDepartmentIds + Headed department + Subjects taught + Timetable classes)
        var teacherAssocDepts = new Dictionary<int, HashSet<int>>();
        void AddTeacherDept(int tid, int did)
        {
            if (did <= 0 || !activeDepts.ContainsKey(did)) return;
            if (!teacherAssocDepts.TryGetValue(tid, out var set)) teacherAssocDepts[tid] = set = new HashSet<int>();
            set.Add(did);
        }
        foreach (var t in teachers)
        {
            AddTeacherDept(t.Id, t.DepartmentId);
            foreach (var extraDid in TeacherDepartmentHelper.ParseIds(t.AdditionalDepartmentIds))
                AddTeacherDept(t.Id, extraDid);
        }
        foreach (var d in activeDepts.Values.Where(d => d.HodTeacherId.HasValue))
            AddTeacherDept(d.HodTeacherId!.Value, d.Id);
        foreach (var sub in await _db.Subjects.AsNoTracking().Where(s => s.TeacherId != null && s.Course != null).Select(s => new { Tid = s.TeacherId!.Value, Did = s.Course!.DepartmentId }).ToListAsync())
            AddTeacherDept(sub.Tid, sub.Did);
        foreach (var tt in await _db.Timetables.AsNoTracking().Where(t => t.Subject != null && t.Subject.Course != null && (t.Subject.TeacherId == null || t.Subject.TeacherId == t.TeacherId)).Select(t => new { t.TeacherId, Did = t.Subject!.Course!.DepartmentId }).ToListAsync())
            AddTeacherDept(tt.TeacherId, tt.Did);

        var hodDept = IsHodOnly ? await HodDeptIdAsync() : null;

        var rows = new List<UserRowVm>();
        foreach (var u in allUsers)
        {
            if (recycleBinUserIds.Contains(u.Id)) continue;
            var rName = (await _um.GetRolesAsync(u)).FirstOrDefault() ?? u.RequestedRole ?? Roles.Student;
            if (IsHodOnly && rName is Roles.Student or Roles.Admin or Roles.Accountant) continue;

            studentByUserId.TryGetValue(u.Id, out var st);
            teacherByUserId.TryGetValue(u.Id, out var tch);

            int? primaryDeptId = rName == Roles.Student ? st?.DepartmentId : tch?.DepartmentId;
            var assocDeptIds = new List<int>();
            if (rName == Roles.Student && st != null && st.DepartmentId > 0)
            {
                assocDeptIds.Add(st.DepartmentId);
            }
            else if (tch != null && teacherAssocDepts.TryGetValue(tch.Id, out var tDepts))
            {
                assocDeptIds = tDepts.OrderBy(id => id == tch.DepartmentId ? 0 : 1).ThenBy(id => activeDepts.GetValueOrDefault(id)?.Name).ToList();
            }
            else if (primaryDeptId.HasValue && primaryDeptId.Value > 0)
            {
                assocDeptIds.Add(primaryDeptId.Value);
            }

            if (IsHodOnly && (hodDept == null || !assocDeptIds.Contains(hodDept.Value))) continue;
            if (departmentId.HasValue && !assocDeptIds.Contains(departmentId.Value)) continue;

            var assocDeptNames = assocDeptIds
                .Where(id => activeDepts.ContainsKey(id))
                .Select(id => $"{activeDepts[id].Name} ({activeDepts[id].Code})")
                .ToList();
            var primaryDeptName = primaryDeptId.HasValue && activeDepts.TryGetValue(primaryDeptId.Value, out var pd)
                ? $"{pd.Name} ({pd.Code})"
                : assocDeptNames.FirstOrDefault();

            string subInfo;
            if (rName == Roles.Student && st != null)
                subInfo = $"{st.Course?.Code ?? "BS"} · {st.Semester?.Name ?? "Semester 1"}";
            else if (tch != null)
                subInfo = $"{tch.Designation ?? (rName == Roles.HOD ? "Head of Department" : "Lecturer")} · {tch.Department?.Name ?? primaryDeptName ?? "Faculty"}";
            else
                subInfo = rName;

            var canModify = IsAdminUser || (IsHodOnly && rName is Roles.Teacher or Roles.HOD);
            rows.Add(new UserRowVm
            {
                User = u,
                Roles = rName,
                RollNo = st?.RollNo,
                SubInfo = subInfo,
                DepartmentId = primaryDeptId,
                DepartmentName = primaryDeptName,
                AssociatedDepartmentIds = assocDeptIds,
                AssociatedDepartmentNames = assocDeptNames,
                CanModifyRow = canModify
            });
        }

        await LoadDepartmentsAsync();
        ViewBag.Q = q;
        ViewBag.DepartmentId = departmentId;
        ViewBag.Tab = IsHodOnly ? "teachers" : (tab ?? "teachers");
        ViewBag.Role = role;
        ViewBag.AssignableRoles = AssignableRoles;
        ViewBag.CanManageUsers = IsAdminUser || IsHodOnly;
        ViewBag.IsHodOnly = IsHodOnly;
        ViewBag.Total = rows.Count;
        ViewBag.PendingCount = rows.Count(r => !r.User.IsApproved);
        return View(rows);
    }

    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Approve(string id, string? returnTab = "pending")
    {
        var u = await _um.FindByIdAsync(id);
        if (u == null) return NotFound();
        if (u.IsApproved)
        {
            TempData["Info"] = $"User '{u.UserName}' is already approved.";
            return RedirectToAction(nameof(Index), new { tab = returnTab });
        }

        u.IsApproved = true;
        u.IsActive = true;
        u.ApprovedAt = DateTime.UtcNow;
        u.ApprovedByUserId = _um.GetUserId(User);
        u.RejectionReason = null;
        await _um.UpdateAsync(u);
        await _um.UpdateSecurityStampAsync(u);

        var curRole = (await _um.GetRolesAsync(u)).FirstOrDefault() ?? u.RequestedRole ?? Roles.Student;
        if (!await _um.IsInRoleAsync(u, curRole))
        {
            await _um.AddToRoleAsync(u, curRole);
        }

        if (curRole is Roles.Teacher or Roles.HOD)
        {
            var t = await _db.Teachers.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.UserId == u.Id);
            if (t != null)
            {
                t.Status = PersonStatus.Active;
                t.IsDeleted = false;
                await _db.SaveChangesAsync();

                if (curRole == Roles.HOD)
                {
                    var dept = await _db.Departments.FirstOrDefaultAsync(d => d.Id == t.DepartmentId);
                    if (dept != null)
                    {
                        if (dept.HodTeacherId != null && dept.HodTeacherId != t.Id)
                            await DemoteOldHeadAsync(dept.HodTeacherId.Value);
                        dept.HodTeacherId = t.Id;
                        await _db.SaveChangesAsync();
                    }
                }
            }
            else
            {
                await SyncProfileAsync(u, curRole, null);
            }
        }
        else if (curRole == Roles.Student)
        {
            var s = await _db.Students.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.UserId == u.Id);
            if (s != null)
            {
                s.Status = PersonStatus.Active;
                s.IsDeleted = false;
                await _db.SaveChangesAsync();
            }
            else
            {
                await SyncProfileAsync(u, curRole, null);
            }
        }

        await _audit.LogAsync("ApproveUser", "User", $"Approved {u.UserName} as {curRole}", u.UserName);
        TempData["Success"] = $"User '{u.FullName} ({u.UserName})' has been approved as {curRole}. They can now sign in.";
        return RedirectToAction(nameof(Index), new { tab = returnTab });
    }

    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Reject(string id, string? reason, string? returnTab = "pending")
    {
        var u = await _um.FindByIdAsync(id);
        if (u == null) return NotFound();

        u.IsApproved = false;
        u.IsActive = false;
        u.RejectionReason = string.IsNullOrWhiteSpace(reason) ? "Application rejected by administrator." : reason.Trim();
        await _um.UpdateAsync(u);
        await _um.UpdateSecurityStampAsync(u);

        var t = await _db.Teachers.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.UserId == u.Id);
        if (t != null) { t.Status = PersonStatus.Inactive; await _db.SaveChangesAsync(); }
        var s = await _db.Students.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.UserId == u.Id);
        if (s != null) { s.Status = PersonStatus.Inactive; await _db.SaveChangesAsync(); }

        await _audit.LogAsync("RejectUser", "User", $"Rejected {u.UserName}. Reason: {u.RejectionReason}", u.UserName);
        TempData["Success"] = $"Sign up request for '{u.FullName} ({u.UserName})' has been rejected.";
        return RedirectToAction(nameof(Index), new { tab = returnTab });
    }

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> ChangeRole(string id, string role, int? departmentId, string? returnTab = null, int? filterDepartmentId = null, string? filterRole = null, string? q = null)
    {
        if (!AssignableRoles.Contains(role)) { TempData["Error"] = "You do not have permission to assign this role."; return RedirectToAction(nameof(Index), new { tab = returnTab, departmentId = filterDepartmentId, role = filterRole, q }); }
        var u = await _um.FindByIdAsync(id);
        if (u == null) return NotFound();
        var current = await _um.GetRolesAsync(u);
        if (IsHodOnly && current.Any(r => r is Roles.Admin or Roles.Accountant))
        {
            TempData["Error"] = "HOD can only manage Teacher roles.";
            return RedirectToAction(nameof(Index), new { tab = returnTab, departmentId = filterDepartmentId, role = filterRole, q });
        }
        if (role == Roles.Student && await IsTeacherPersonAsync(u, current))
        {
            TempData["Error"] = TeacherToStudentMsg;
            return RedirectToAction(nameof(Index), new { tab = returnTab, departmentId = filterDepartmentId, role = filterRole, q });
        }
        if (u.Id == _um.GetUserId(User) && IsAdminUser && role != Roles.Admin)
        {
            TempData["Error"] = "You cannot remove the Admin role from your own currently logged-in account.";
            return RedirectToAction(nameof(Index), new { tab = returnTab, departmentId = filterDepartmentId, role = filterRole, q });
        }
        if (NeedsDepartment(role) && !IsHodOnly && departmentId == null)
        {
            TempData["Error"] = $"Please select a Department when assigning the '{role}' role.";
            return RedirectToAction(nameof(Index), new { tab = returnTab, departmentId = filterDepartmentId, role = filterRole, q });
        }
        await _um.RemoveFromRolesAsync(u, current);
        await _um.AddToRoleAsync(u, role);
        u.IsActive = true; u.LockoutEnd = null; u.AccessFailedCount = 0;
        await _um.UpdateAsync(u);
        await _um.UpdateSecurityStampAsync(u);
        var deptId = IsHodOnly ? await HodDeptIdAsync() : departmentId; // an HOD can only work inside their own department
        var syncErr = await SyncProfileAsync(u, role, deptId);
        if (syncErr != null) TempData["Error"] = syncErr;
        var deptLabel = deptId.HasValue ? await _db.Departments.AsNoTracking().Where(d => d.Id == deptId.Value).Select(d => d.Name).FirstOrDefaultAsync() : null;
        await _audit.LogAsync("ChangeRole", "User", $"{u.UserName} -> {role}" + (deptLabel != null ? $" ({deptLabel})" : ""));
        TempData["Success"] = $"Role & department assignment for '{u.FullName} ({u.UserName})' updated to '{role}'{(deptLabel != null ? $" — Department of {deptLabel}" : "")}.";
        // If Admin was filtering by a department and moved the user to a new department, switch filter to the assigned department or preserve current filters
        var redirectDept = filterDepartmentId.HasValue && deptId.HasValue ? deptId : filterDepartmentId;
        return RedirectToAction(nameof(Index), new { tab = returnTab, departmentId = redirectDept, role = filterRole, q });
    }

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create()
    {
        ViewBag.Roles = AssignableRoles;
        await LoadDepartmentsAsync();
        var vm = new UserFormVm { IsActive = true, IsApproved = true, Role = Roles.Teacher };
        if (IsHodOnly) vm.DepartmentId = await HodDeptIdAsync();
        return View("Form", vm);
    }

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create(UserFormVm vm)
    {
        ViewBag.Roles = AssignableRoles;
        await LoadDepartmentsAsync();
        if (IsHodOnly) vm.DepartmentId = await HodDeptIdAsync();
        if (string.IsNullOrWhiteSpace(vm.Password)) ModelState.AddModelError(nameof(vm.Password), "Password is required.");
        if (!AssignableRoles.Contains(vm.Role)) ModelState.AddModelError(nameof(vm.Role), "Invalid role selected.");
        if (NeedsDepartment(vm.Role) && vm.DepartmentId == null) ModelState.AddModelError(nameof(vm.DepartmentId), "Please select a department for this role.");
        if (!ModelState.IsValid) return View("Form", vm);
        var u = new ApplicationUser
        {
            UserName = vm.UserName.Trim(),
            Email = vm.Email.Trim(),
            FullName = vm.FullName.Trim(),
            IsActive = vm.IsActive,
            IsApproved = vm.IsApproved,
            EmailConfirmed = true,
            ApprovedAt = vm.IsApproved ? DateTime.UtcNow : null,
            ApprovedByUserId = vm.IsApproved ? _um.GetUserId(User) : null
        };
        var r = await _um.CreateAsync(u, vm.Password!);
        if (!r.Succeeded) { foreach (var e in r.Errors) ModelState.AddModelError("", e.Description); return View("Form", vm); }
        await _um.AddToRoleAsync(u, vm.Role);
        var createErr = await SyncProfileAsync(u, vm.Role, NeedsDepartment(vm.Role) ? vm.DepartmentId : null, vm.AdditionalDepartmentIds);
        if (createErr != null) TempData["Error"] = createErr;
        await _audit.LogAsync("Create", "User", $"{u.UserName} ({vm.Role})");
        TempData["Success"] = $"User '{u.UserName}' created with role '{vm.Role}'.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Edit(string id)
    {
        var u = await _um.FindByIdAsync(id);
        if (u == null) return NotFound();
        var curRole = (await _um.GetRolesAsync(u)).FirstOrDefault() ?? Roles.Teacher;
        ViewBag.Roles = RolesFor(curRole);
        await LoadDepartmentsAsync();
        var tch = await _db.Teachers.AsNoTracking().FirstOrDefaultAsync(t => t.UserId == u.Id);
        int? curDept = tch?.DepartmentId;
        curDept ??= await _db.Students.Where(s => s.UserId == u.Id).Select(s => (int?)s.DepartmentId).FirstOrDefaultAsync();
        var extraDepts = new List<int>();
        if (tch != null)
        {
            var map = await TeacherDepartmentHelper.GetTeacherDepartmentMapAsync(_db);
            if (map.TryGetValue(tch.Id, out var set))
                extraDepts = set.Where(did => did != tch.DepartmentId).ToList();
        }
        return View("Form", new UserFormVm
        {
            Id = u.Id,
            UserName = u.UserName!,
            Email = u.Email!,
            FullName = u.FullName,
            IsActive = u.IsActive,
            IsApproved = u.IsApproved,
            Role = curRole,
            DepartmentId = curDept,
            AdditionalDepartmentIds = extraDepts
        });
    }

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Edit(string id, UserFormVm vm)
    {
        ViewBag.Roles = AssignableRoles;
        await LoadDepartmentsAsync();
        if (IsHodOnly) vm.DepartmentId = await HodDeptIdAsync();
        var u = await _um.FindByIdAsync(id);
        if (u == null) return NotFound();
        var current = await _um.GetRolesAsync(u);
        if (!AssignableRoles.Contains(vm.Role)) ModelState.AddModelError(nameof(vm.Role), "Invalid role selected.");
        if (vm.Role == Roles.Student && await IsTeacherPersonAsync(u, current)) ModelState.AddModelError(nameof(vm.Role), TeacherToStudentMsg);
        if (await IsTeacherPersonAsync(u, current)) ViewBag.Roles = AssignableRoles.Where(r => r != Roles.Student).ToList();
        if (NeedsDepartment(vm.Role) && vm.DepartmentId == null) ModelState.AddModelError(nameof(vm.DepartmentId), "Please select a department for this role.");
        if (u.Id == _um.GetUserId(User) && IsAdminUser && vm.Role != Roles.Admin)
            ModelState.AddModelError(nameof(vm.Role), "You cannot remove the Admin role from your own currently logged-in account.");
        if (!ModelState.IsValid) return View("Form", vm);
        if (u.Id == _um.GetUserId(User) && !vm.IsActive) { ModelState.AddModelError("", "You cannot deactivate your own account."); return View("Form", vm); }
        bool wasApproved = u.IsApproved;
        u.UserName = vm.UserName.Trim(); u.Email = vm.Email.Trim(); u.FullName = vm.FullName.Trim(); u.IsActive = vm.IsActive; u.IsApproved = vm.IsApproved;
        if (!wasApproved && vm.IsApproved)
        {
            u.ApprovedAt = DateTime.UtcNow;
            u.ApprovedByUserId = _um.GetUserId(User);
            u.RejectionReason = null;
        }
        u.LockoutEnd = null; u.AccessFailedCount = 0;
        var r = await _um.UpdateAsync(u);
        if (!r.Succeeded) { foreach (var e in r.Errors) ModelState.AddModelError("", e.Description); return View("Form", vm); }
        await _um.RemoveFromRolesAsync(u, current);
        await _um.AddToRoleAsync(u, vm.Role);
        var editErr = await SyncProfileAsync(u, vm.Role, NeedsDepartment(vm.Role) ? vm.DepartmentId : null, vm.AdditionalDepartmentIds);
        if (editErr != null) TempData["Error"] = editErr;
        if (!string.IsNullOrWhiteSpace(vm.Password))
        {
            var pr = await _um.ResetPasswordAsync(u, await _um.GeneratePasswordResetTokenAsync(u), vm.Password);
            if (!pr.Succeeded) { TempData["Error"] = "Saved, but password not changed: " + string.Join("; ", pr.Errors.Select(e => e.Description)); return RedirectToAction(nameof(Index)); }
        }
        await _um.UpdateSecurityStampAsync(u);
        await _audit.LogAsync("Update", "User", $"{u.UserName} ({vm.Role}, Active={u.IsActive}, Approved={u.IsApproved})");
        TempData["Success"] = $"User '{u.UserName}' updated (Role: {vm.Role}, Status: {(u.IsActive ? "Active" : "Inactive")}, Approved: {(u.IsApproved ? "Yes" : "Pending")}).";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Toggle(string id)
    {
        var u = await _um.FindByIdAsync(id);
        if (u == null) return NotFound();
        if (u.Id == _um.GetUserId(User)) { TempData["Error"] = "You cannot deactivate your own account."; return RedirectToAction(nameof(Index)); }
        u.IsActive = !u.IsActive;
        await _um.UpdateAsync(u);
        await _um.UpdateSecurityStampAsync(u);
        var t = await _db.Teachers.FirstOrDefaultAsync(x => x.UserId == u.Id);
        if (t != null) { t.Status = u.IsActive ? PersonStatus.Active : PersonStatus.Inactive; await _db.SaveChangesAsync(); }
        await _audit.LogAsync(u.IsActive ? "Activate" : "Deactivate", "User", u.UserName!);
        TempData["Success"] = u.IsActive ? "Account activated." : "Account deactivated / removed.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(string id)
    {
        var u = await _um.FindByIdAsync(id);
        if (u == null) return NotFound();
        if (u.Id == _um.GetUserId(User)) { TempData["Error"] = "You cannot remove your own currently logged-in account."; return RedirectToAction(nameof(Index)); }
        var t = await _db.Teachers.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.UserId == u.Id);
        if (t != null) { t.IsDeleted = true; t.UserId = null; await _db.SaveChangesAsync(); }
        var s = await _db.Students.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.UserId == u.Id);
        if (s != null) { s.IsDeleted = true; s.UserId = null; await _db.SaveChangesAsync(); }
        await _um.DeleteAsync(u);
        await _audit.LogAsync("Delete", "User", u.UserName!);
        TempData["Success"] = $"Account '{u.FullName} ({u.UserName})' removed.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> ResetPassword(string id, string newPassword)
    {
        var u = await _um.FindByIdAsync(id);
        if (u == null) return NotFound();
        var current = await _um.GetRolesAsync(u);
        if (IsHodOnly && current.Any(r => r is not (Roles.Teacher or Roles.HOD)))
        {
            TempData["Error"] = "HOD can only reset passwords for Teacher accounts.";
            return RedirectToAction(nameof(Index));
        }
        var r = await _um.ResetPasswordAsync(u, await _um.GeneratePasswordResetTokenAsync(u), newPassword ?? "");
        if (r.Succeeded)
        {
            u.IsActive = true; u.LockoutEnd = null; u.AccessFailedCount = 0;
            await _um.UpdateAsync(u);
            await _audit.LogAsync("ResetPassword", "User", u.UserName!);
            TempData["Success"] = "Password reset and account activated.";
        }
        else TempData["Error"] = string.Join("; ", r.Errors.Select(e => e.Description));
        return RedirectToAction(nameof(Index));
    }
}




