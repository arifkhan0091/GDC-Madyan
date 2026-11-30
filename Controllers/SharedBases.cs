using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using CollegeMS.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Controllers;

public record AbsentTeacherRow(string Name, string? Department, string? Note, List<string> Classes);

/// <summary>Shared analytics dashboard (Chart.js reads /Data JSON, all values from PostgreSQL).</summary>
public abstract class AnalyticsDashboardBase : Controller
{
    protected virtual string Mode => "admin";
    protected virtual Task<int?> ForcedDepartmentAsync() => Task.FromResult<int?>(null);

    public async Task<IActionResult> Index()
    {
        var db = HttpContext.RequestServices.GetRequiredService<AppDbContext>();
        var forced = await ForcedDepartmentAsync();
        ViewBag.Mode = Mode;
        ViewBag.Departments = await db.Departments.AsNoTracking().OrderBy(d => d.Name).ToListAsync();
        ViewBag.Sessions = await db.AcademicSessions.AsNoTracking().OrderByDescending(d => d.StartDate).ToListAsync();
        ViewBag.ForcedDept = forced;
        ViewBag.StruckOffStudents = await db.Students.AsNoTracking()
            .Where(s => s.Status == PersonStatus.StruckOff && (forced == null || s.DepartmentId == forced))
            .OrderBy(s => s.FullName.Contains("(mig)") ? 2 : (s.FullName.Contains("(SR)") || s.RollNo == null || s.RollNo == "" ? 1 : 0)).ThenBy(s => s.RollNo).ThenBy(s => s.FullName).ToListAsync();
        var todayDate = DateOnly.FromDateTime(DateTime.Today);
        var todayDow = DateTime.Today.DayOfWeek;
        var absences = await db.TeacherAbsences.AsNoTracking().Include(a => a.Teacher).ThenInclude(t => t!.Department)
            .Where(a => a.Date == todayDate && (forced == null || a.Teacher!.DepartmentId == forced)).OrderBy(a => a.Teacher!.FullName).ToListAsync();
        var absentIds = absences.Select(a => a.TeacherId).ToList();
        var cancelled = await db.Timetables.AsNoTracking().Include(t => t.Subject).Include(t => t.Section)
            .Where(t => absentIds.Contains(t.TeacherId) && t.Day == todayDow).OrderBy(t => t.StartTime).ToListAsync();
        ViewBag.AbsentTeachers = absences.Select(a => new AbsentTeacherRow(a.Teacher?.FullName ?? "Teacher", a.Teacher?.Department?.Name, a.Note,
            cancelled.Where(c => c.TeacherId == a.TeacherId).Select(c => $"{c.Subject?.Name} ({c.StartTime:HH\\:mm}-{c.EndTime:HH\\:mm}{(c.Section != null ? ", " + c.Section.Name : "")})").ToList())).ToList();
        if (Mode != "accountant")
        {
            var rawSchedules = await db.ExamSchedules.AsNoTracking()
                .Include(x => x.Examination)
                .Include(x => x.Subject!).ThenInclude(s => s.Course!).ThenInclude(c => c.Department)
                .Where(x => x.Examination != null && x.Subject != null && x.Subject.Course != null && x.Subject.Course.Department != null && (forced == null || x.Subject.Course.DepartmentId == forced.Value))
                .ToListAsync();
            ViewBag.ExamScheduleStatuses = rawSchedules
                .GroupBy(x => new { x.ExaminationId, DepartmentId = x.Subject!.Course!.DepartmentId })
                .Select(g =>
                {
                    var first = g.First();
                    var creator = g.OrderBy(p => p.CreatedAt).FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.CreatedByRole))
                                  ?? g.OrderBy(p => p.CreatedAt).First();
                    var announcer = g.Where(p => p.IsAnnounced).OrderByDescending(p => p.AnnouncedAt).FirstOrDefault();
                    return new DepartmentScheduleStatusVm
                    {
                        DepartmentId = g.Key.DepartmentId,
                        DepartmentName = first.Subject!.Course!.Department!.Name,
                        DepartmentCode = first.Subject.Course.Department.Code,
                        ExaminationId = g.Key.ExaminationId,
                        ExaminationName = first.Examination?.Name ?? "Examination",
                        ExaminationStartDate = first.Examination?.StartDate ?? default,
                        PaperCount = g.Count(),
                        AnnouncedCount = g.Count(p => p.IsAnnounced),
                        CreatedByName = creator.CreatedByName,
                        CreatedByRole = creator.CreatedByRole ?? "Staff",
                        CreatedAt = creator.CreatedAt,
                        AnnouncedByName = announcer?.AnnouncedByName,
                        AnnouncedByRole = announcer?.AnnouncedByRole,
                        AnnouncedAt = announcer?.AnnouncedAt
                    };
                })
                .OrderByDescending(x => x.ExaminationStartDate)
                .ThenBy(x => x.DepartmentName)
                .ToList();
        }
        ViewBag.DataUrl = Url.Action("Data");
        return View("~/Views/Shared/Analytics/Dashboard.cshtml");
    }

    public async Task<IActionResult> Data(DateOnly? from, DateOnly? to, int? departmentId, int? sessionId)
    {
        var svc = HttpContext.RequestServices.GetRequiredService<AnalyticsService>();
        var forced = await ForcedDepartmentAsync();
        return Json(await svc.DashboardAsync(new AnalyticsFilter { From = from, To = to, DepartmentId = forced ?? departmentId, SessionId = sessionId }));
    }
}

/// <summary>Shared reports controller: HTML view + PDF/Excel export.</summary>
public abstract class ReportsBase : Controller
{
    protected virtual string[] AllowedKeys => ReportBuilder.Catalog.Select(c => c.Key).ToArray();
    protected virtual Task<int?> ForcedDepartmentAsync() => Task.FromResult<int?>(null);

    public async Task<IActionResult> Index()
    {
        var db = HttpContext.RequestServices.GetRequiredService<AppDbContext>();
        var forced = await ForcedDepartmentAsync();
        ViewBag.Departments = await db.Departments.AsNoTracking().OrderBy(d => d.Name).ToListAsync();
        ViewBag.Sessions = await db.AcademicSessions.AsNoTracking().OrderByDescending(d => d.StartDate).ToListAsync();
        ViewBag.Courses = await db.Courses.AsNoTracking()
            .Where(d => forced == null || d.DepartmentId == forced.Value)
            .OrderBy(d => d.Name).ToListAsync();
        ViewBag.Allowed = AllowedKeys;
        ViewBag.ForcedDept = forced;
        if (forced != null)
        {
            ViewBag.DepartmentName = await db.Departments.AsNoTracking()
                .Where(d => d.Id == forced.Value).Select(d => d.Name + " (" + d.Code + ")").FirstOrDefaultAsync() ?? "Department";
            var maxDuration = await db.Courses.AsNoTracking()
                .Where(c => c.DepartmentId == forced.Value).Select(c => (int?)c.DurationYears).MaxAsync() ?? 4;
            var maxSemNo = Math.Max(4, maxDuration * 2);
            ViewBag.Semesters = await db.Semesters.AsNoTracking()
                .Where(s => s.Number <= maxSemNo)
                .OrderBy(s => s.Number).ToListAsync();
            ViewBag.Students = await db.Students.AsNoTracking()
                .Where(s => s.DepartmentId == forced.Value)
                .OrderBy(s => s.RollNo).ThenBy(s => s.FullName)
                .ToListAsync();
        }
        return View("~/Views/Shared/Reports/Index.cshtml");
    }

    public async Task<IActionResult> Show(string key, DateOnly? from, DateOnly? to, int? departmentId, int? sessionId, int? semesterId, int? courseId, int? studentId, string format = "html")
    {
        if (!AllowedKeys.Contains(key)) return Forbid();
        var forced = await ForcedDepartmentAsync();
        if (forced != null && key == "enrollment" && sessionId == null && semesterId == null && studentId == null && courseId == null && from == null && to == null)
        {
            TempData["Error"] = "Please select at least an Academic Session, Semester, or Student filter before generating the Student Enrollment Report.";
            return RedirectToAction(nameof(Index));
        }
        var t = await HttpContext.RequestServices.GetRequiredService<ReportBuilder>()
            .BuildAsync(key, new AnalyticsFilter
            {
                From = from,
                To = to,
                DepartmentId = forced ?? departmentId,
                SessionId = sessionId,
                SemesterId = semesterId,
                CourseId = courseId,
                StudentId = studentId
            });
        if (t == null) return NotFound();
        var rs = HttpContext.RequestServices.GetRequiredService<ReportService>();
        var audit = HttpContext.RequestServices.GetRequiredService<AuditService>();
        if (format == "pdf") { await audit.LogAsync("Export", "Report", key + " (PDF)"); return File(rs.ToPdf(t), "application/pdf", $"{key}-{DateTime.Now:yyyyMMdd}.pdf"); }
        if (format == "xlsx") { await audit.LogAsync("Export", "Report", key + " (Excel)"); return File(rs.ToExcel(t), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{key}-{DateTime.Now:yyyyMMdd}.xlsx"); }
        ViewBag.Query = Request.QueryString.Value;
        return View("~/Views/Shared/Reports/Show.cshtml", t);
    }
}
