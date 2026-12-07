using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.AdminArea;

[Area("Admin"), Authorize(Roles = Roles.Admin)]
public class SeatManagementController : Controller
{
    private readonly AppDbContext _db;
    private readonly AdmissionSeatService _seats;
    private readonly AuditService _audit;
    private readonly SiteService _site;

    public SeatManagementController(AppDbContext db, AdmissionSeatService seats, AuditService audit, SiteService site)
    {
        _db = db;
        _seats = seats;
        _audit = audit;
        _site = site;
    }

    public async Task<IActionResult> Index(int? cycleId, int? departmentId)
    {
        var cycles = await _db.AdmissionSessionCycles.AsNoTracking().OrderByDescending(c => c.Id).ToListAsync();
        cycleId ??= cycles.FirstOrDefault(c => c.Status == AdmissionSessionStatus.Open)?.Id ?? cycles.FirstOrDefault()?.Id;

        var summaries = await _seats.GetSeatSummariesAsync(cycleId, departmentId);
        var categories = await _db.AdmissionCategories.AsNoTracking().OrderBy(c => c.DisplayOrder).ToListAsync();

        ViewBag.Cycles = cycles;
        ViewBag.CycleId = cycleId;
        ViewBag.DepartmentId = departmentId;
        ViewBag.Departments = await _db.Departments.AsNoTracking().OrderBy(d => d.Name).ToListAsync();
        ViewBag.Categories = categories;
        return View(summaries);
    }

    public async Task<IActionResult> AdmissionControls(int? cycleId, int? departmentId)
    {
        var cycles = await _db.AdmissionSessionCycles.AsNoTracking().OrderByDescending(c => c.Id).ToListAsync();
        cycleId ??= cycles.FirstOrDefault(c => c.Status == AdmissionSessionStatus.Open)?.Id ?? cycles.FirstOrDefault()?.Id;

        ViewBag.Cycles = cycles;
        ViewBag.CycleId = cycleId;
        ViewBag.DepartmentId = departmentId;
        ViewBag.Departments = await _db.Departments.AsNoTracking().Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync();
        ViewBag.AdmissionsOpenGlobal = string.Equals(_site.Get("AdmissionsOpen", "true"), "true", StringComparison.OrdinalIgnoreCase);

        var controls = await _seats.GetDepartmentAdmissionControlsAsync(cycleId, departmentId);
        return View(controls);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProgramSeats(int cycleId, int courseId, int totalSeats, bool isEnabled, [FromForm] Dictionary<int, int>? quotaSeats)
    {
        if (totalSeats < 0) totalSeats = 0;

        var cfg = await _db.AdmissionSessionPrograms.FirstOrDefaultAsync(p => p.AdmissionSessionCycleId == cycleId && p.CourseId == courseId);
        if (cfg == null)
        {
            cfg = new AdmissionSessionProgram { AdmissionSessionCycleId = cycleId, CourseId = courseId };
            _db.AdmissionSessionPrograms.Add(cfg);
        }
        int prevSeats = cfg.TotalSeats;
        cfg.TotalSeats = totalSeats;
        cfg.IsEnabled = isEnabled;

        var course = await _db.Courses.Include(c => c.Department).FirstOrDefaultAsync(c => c.Id == courseId);
        if (course != null && course.IsActive && !course.IsArchived)
        {
            course.IsAdmissionOpen = isEnabled;
            await SyncDepartmentOpenStateAsync(course.DepartmentId, isEnabled, course.Id);
        }

        if (quotaSeats != null)
        {
            foreach (var (catId, alloc) in quotaSeats)
            {
                var q = await _db.SeatQuotas.FirstOrDefaultAsync(x => x.AdmissionSessionCycleId == cycleId && x.CourseId == courseId && x.AdmissionCategoryId == catId);
                if (q == null)
                {
                    q = new SeatQuota { AdmissionSessionCycleId = cycleId, CourseId = courseId, AdmissionCategoryId = catId };
                    _db.SeatQuotas.Add(q);
                }
                q.AllocatedSeats = Math.Max(0, alloc);
            }
        }

        _db.AdmissionAuditLogs.Add(new AdmissionAuditLog
        {
            EntityType = "AdmissionSessionProgram",
            EntityId = courseId,
            Action = "SeatsUpdated",
            PreviousValue = $"TotalSeats={prevSeats}",
            UpdatedValue = $"TotalSeats={totalSeats}, Enabled={isEnabled}",
            PerformedByName = User.Identity?.Name ?? "Admin"
        });

        await _db.SaveChangesAsync();
        _site.Invalidate();
        await _audit.LogAsync("UpdateSeats", "SeatManagement", $"Cycle={cycleId}, Course={courseId}, TotalSeats={totalSeats}, Enabled={isEnabled}");
        TempData["Success"] = "Program total seats, category quotas, and intake status updated.";
        return RedirectToAction(nameof(Index), new { cycleId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleDepartmentAdmission(int departmentId, bool isOpen, int? cycleId = null, string? returnTo = null)
    {
        var dept = await _db.Departments.FirstOrDefaultAsync(d => d.Id == departmentId);
        if (dept == null) return NotFound();
        if (isOpen && !dept.IsActive)
        {
            TempData["Error"] = $"Department '{dept.Name}' is inactive. Activate it before opening admissions.";
            return RedirectControlReturn(returnTo, cycleId);
        }

        dept.IsAdmissionOpen = isOpen;
        var courses = await _db.Courses
            .Where(c => c.DepartmentId == departmentId && c.IsActive && !c.IsArchived)
            .ToListAsync();
        foreach (var c in courses)
            c.IsAdmissionOpen = isOpen;

        var courseIds = courses.Select(c => c.Id).ToList();
        if (courseIds.Count > 0)
        {
            var cycleProgs = await _db.AdmissionSessionPrograms
                .Include(p => p.AdmissionSessionCycle)
                .Where(p => courseIds.Contains(p.CourseId)
                         && (cycleId.HasValue ? p.AdmissionSessionCycleId == cycleId.Value : (p.AdmissionSessionCycle != null && p.AdmissionSessionCycle.Status != AdmissionSessionStatus.Closed)))
                .ToListAsync();
            foreach (var cp in cycleProgs)
                cp.IsEnabled = isOpen;
        }

        _db.AdmissionAuditLogs.Add(new AdmissionAuditLog
        {
            EntityType = "DepartmentAdmission",
            EntityId = dept.Id,
            Action = isOpen ? "DepartmentAdmissionOpened" : "DepartmentAdmissionClosed",
            UpdatedValue = $"{dept.Name} IsAdmissionOpen={isOpen}, ProgramsUpdated={courses.Count}",
            PerformedByName = User.Identity?.Name ?? "Admin"
        });

        await _db.SaveChangesAsync();
        _site.Invalidate();
        await _audit.LogAsync("ToggleDepartmentAdmission", "Department", $"{dept.Code} ({dept.Name}) IsAdmissionOpen={isOpen}");
        TempData["Success"] = $"Admissions {(isOpen ? "opened" : "closed")} for {dept.Name} ({courses.Count} program(s) synced).";
        return RedirectControlReturn(returnTo, cycleId);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleProgramAdmission(int courseId, bool isOpen, int? cycleId = null, string? returnTo = null)
    {
        var course = await _db.Courses.Include(c => c.Department).FirstOrDefaultAsync(c => c.Id == courseId);
        if (course == null) return NotFound();
        if (isOpen && (!course.IsActive || course.IsArchived))
        {
            TempData["Error"] = $"Activate and unarchive {course.Name} before opening admissions.";
            return RedirectControlReturn(returnTo, cycleId);
        }

        course.IsAdmissionOpen = isOpen;
        var cycleProgs = await _db.AdmissionSessionPrograms
            .Include(p => p.AdmissionSessionCycle)
            .Where(p => p.CourseId == courseId
                     && (cycleId.HasValue ? p.AdmissionSessionCycleId == cycleId.Value : (p.AdmissionSessionCycle != null && p.AdmissionSessionCycle.Status != AdmissionSessionStatus.Closed)))
            .ToListAsync();
        foreach (var cp in cycleProgs)
            cp.IsEnabled = isOpen;

        await SyncDepartmentOpenStateAsync(course.DepartmentId, isOpen, course.Id);

        _db.AdmissionAuditLogs.Add(new AdmissionAuditLog
        {
            EntityType = "ProgramAdmission",
            EntityId = course.Id,
            Action = isOpen ? "ProgramAdmissionOpened" : "ProgramAdmissionClosed",
            UpdatedValue = $"{course.Name} IsAdmissionOpen={isOpen}",
            PerformedByName = User.Identity?.Name ?? "Admin"
        });

        await _db.SaveChangesAsync();
        _site.Invalidate();
        await _audit.LogAsync("ToggleProgramAdmission", "Course", $"{course.Code} ({course.Name}) IsAdmissionOpen={isOpen}");
        TempData["Success"] = $"Admissions {(isOpen ? "opened" : "closed")} for {course.Name}.";
        return RedirectControlReturn(returnTo, cycleId);
    }

    private async Task SyncDepartmentOpenStateAsync(int departmentId, bool changedCourseOpen, int changedCourseId)
    {
        var dept = await _db.Departments.FindAsync(departmentId);
        if (dept == null || !dept.IsActive) return;

        if (changedCourseOpen)
        {
            dept.IsAdmissionOpen = true;
            return;
        }

        bool anyOtherOpen = await _db.Courses.AnyAsync(x => x.DepartmentId == departmentId && x.Id != changedCourseId && x.IsActive && !x.IsArchived && x.IsAdmissionOpen);
        if (!anyOtherOpen)
            dept.IsAdmissionOpen = false;
    }

    private IActionResult RedirectControlReturn(string? returnTo, int? cycleId)
    {
        if (string.Equals(returnTo, "AdmissionSettings", StringComparison.OrdinalIgnoreCase))
            return Redirect("/Admin/AdmissionSettings");
        if (string.Equals(returnTo, "SeatManagement", StringComparison.OrdinalIgnoreCase))
            return RedirectToAction(nameof(Index), new { cycleId });
        return RedirectToAction(nameof(AdmissionControls), new { cycleId });
    }
}
