using System.Security.Claims;
using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.HodArea;

public class HodPromotionVm
{
    public Department Department { get; set; } = null!;
    public int SelectedSessionId { get; set; }
    public int SelectedSemesterId { get; set; }
    public int? SelectedCourseId { get; set; }
    public Semester? TargetSemester { get; set; }
    public List<AcademicSession> Sessions { get; set; } = new();
    public List<Semester> Semesters { get; set; } = new();
    public List<Course> Courses { get; set; } = new();
    public List<StudentPromotionEligibilityVm> Students { get; set; } = new();
    public SemesterPromotionRequest? PendingRequest { get; set; }

    public int TotalStudents => Students.Count;
    public int EligibleCount => Students.Count(s => s.Eligibility == StudentPromotionEligibility.Eligible);
    public int OnHoldCount => Students.Count(s => s.Eligibility == StudentPromotionEligibility.OnHold);
    public int ExcludedCount => Students.Count(s => s.Eligibility == StudentPromotionEligibility.Excluded);
}

[Area("HOD"), Authorize(Roles = Roles.HOD)]
public class SemesterPromotionController : Controller
{
    private readonly AppDbContext _db;
    private readonly PromotionService _promotionService;
    private readonly AuditService _audit;

    public SemesterPromotionController(AppDbContext db, PromotionService promotionService, AuditService audit)
    {
        _db = db;
        _promotionService = promotionService;
        _audit = audit;
    }

    public async Task<IActionResult> Index(int? sessionId, int? semesterId, int? courseId)
    {
        var deptId = await HodScope.DeptId(HttpContext);
        if (deptId <= 0)
        {
            TempData["Error"] = "You are not assigned to any academic department as HOD.";
            return RedirectToAction("Index", "Dashboard");
        }

        var dept = await _db.Departments.AsNoTracking().FirstOrDefaultAsync(d => d.Id == deptId);
        if (dept == null)
        {
            TempData["Error"] = "Assigned department not found.";
            return RedirectToAction("Index", "Dashboard");
        }

        var sessions = await _db.AcademicSessions.AsNoTracking()
            .Where(s => s.IsActive)
            .OrderByDescending(s => s.IsCurrent)
            .ThenByDescending(s => s.StartDate)
            .ToListAsync();

        var semesters = await _db.Semesters.AsNoTracking()
            .OrderBy(s => s.Number)
            .ToListAsync();

        var courses = await _db.Courses.AsNoTracking()
            .Where(c => c.DepartmentId == deptId && c.IsActive)
            .OrderBy(c => c.Name)
            .ToListAsync();

        var selSessionId = sessionId ?? sessions.FirstOrDefault(s => s.IsCurrent)?.Id ?? sessions.FirstOrDefault()?.Id ?? 0;
        var selSemesterId = semesterId ?? semesters.FirstOrDefault()?.Id ?? 0;

        var curSem = semesters.FirstOrDefault(s => s.Id == selSemesterId);
        Semester? targetSem = null;
        if (curSem != null)
        {
            targetSem = semesters.FirstOrDefault(s => s.Number == curSem.Number + 1);
        }

        SemesterPromotionRequest? pendingReq = null;
        if (selSessionId > 0 && selSemesterId > 0)
        {
            pendingReq = await _db.SemesterPromotionRequests.AsNoTracking()
                .Include(r => r.TargetSemester)
                .Include(r => r.AcademicSession)
                .FirstOrDefaultAsync(r => r.DepartmentId == deptId
                                       && r.AcademicSessionId == selSessionId
                                       && r.CurrentSemesterId == selSemesterId
                                       && r.Status == PromotionRequestStatus.Pending);
        }

        var students = (selSessionId > 0 && selSemesterId > 0)
            ? await _promotionService.GetEligibleStudentsAsync(deptId, selSessionId, selSemesterId, courseId)
            : new List<StudentPromotionEligibilityVm>();

        var vm = new HodPromotionVm
        {
            Department = dept,
            SelectedSessionId = selSessionId,
            SelectedSemesterId = selSemesterId,
            SelectedCourseId = courseId,
            TargetSemester = targetSem,
            Sessions = sessions,
            Semesters = semesters,
            Courses = courses,
            Students = students,
            PendingRequest = pendingReq
        };

        return View("~/Areas/HOD/Views/SemesterPromotion/Index.cshtml", vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(int sessionId, int currentSemesterId, int targetSemesterId, int? courseId, List<int> selectedStudentIds, string? notes)
    {
        var deptId = await HodScope.DeptId(HttpContext);
        if (deptId <= 0)
        {
            TempData["Error"] = "Unauthorized. Department not found.";
            return RedirectToAction(nameof(Index));
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        var userName = User.Identity?.Name ?? "HOD";

        var (success, error, reqId) = await _promotionService.SubmitRequestAsync(
            deptId,
            courseId,
            sessionId,
            currentSemesterId,
            targetSemesterId,
            selectedStudentIds ?? new List<int>(),
            userId,
            userName,
            notes);

        if (!success)
        {
            TempData["Error"] = error ?? "Failed to submit promotion request.";
            return RedirectToAction(nameof(Index), new { sessionId, semesterId = currentSemesterId, courseId });
        }

        TempData["Success"] = $"Semester promotion request #{reqId} submitted successfully to Admin for approval.";
        return RedirectToAction(nameof(History));
    }

    public async Task<IActionResult> History()
    {
        var deptId = await HodScope.DeptId(HttpContext);
        if (deptId <= 0)
        {
            TempData["Error"] = "Unauthorized.";
            return RedirectToAction("Index", "Dashboard");
        }

        var requests = await _db.SemesterPromotionRequests.AsNoTracking()
            .Include(r => r.Department)
            .Include(r => r.AcademicSession)
            .Include(r => r.CurrentSemester)
            .Include(r => r.TargetSemester)
            .Include(r => r.Course)
            .Where(r => r.DepartmentId == deptId)
            .OrderByDescending(r => r.RequestedAt)
            .ToListAsync();

        return View("~/Areas/HOD/Views/SemesterPromotion/History.cshtml", requests);
    }

    public async Task<IActionResult> Details(int id)
    {
        var deptId = await HodScope.DeptId(HttpContext);
        var req = await _db.SemesterPromotionRequests.AsNoTracking()
            .Include(r => r.Department)
            .Include(r => r.AcademicSession)
            .Include(r => r.CurrentSemester)
            .Include(r => r.TargetSemester)
            .Include(r => r.Course)
            .Include(r => r.Students)
                .ThenInclude(s => s.Student)
            .FirstOrDefaultAsync(r => r.Id == id && r.DepartmentId == deptId);

        if (req == null) return NotFound();

        return View("~/Areas/HOD/Views/SemesterPromotion/Details.cshtml", req);
    }
}
