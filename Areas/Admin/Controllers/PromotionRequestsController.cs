using System.Security.Claims;
using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.AdminArea;

public class AdminPromotionIndexVm
{
    public string StatusFilter { get; set; } = "Pending";
    public int? DepartmentFilter { get; set; }
    public List<Department> Departments { get; set; } = new();
    public List<SemesterPromotionRequest> Requests { get; set; } = new();
    public PromotionStatsVm Stats { get; set; } = new();
}

[Area("Admin"), Authorize(Roles = Roles.Admin)]
public class PromotionRequestsController : Controller
{
    private readonly AppDbContext _db;
    private readonly PromotionService _promotionService;
    private readonly AuditService _audit;

    public PromotionRequestsController(AppDbContext db, PromotionService promotionService, AuditService audit)
    {
        _db = db;
        _promotionService = promotionService;
        _audit = audit;
    }

    public async Task<IActionResult> Index(string? status, int? departmentId)
    {
        var st = string.IsNullOrEmpty(status) ? "Pending" : status;
        var stats = await _promotionService.GetStatsAsync();
        var departments = await _db.Departments.AsNoTracking().Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync();

        var q = _db.SemesterPromotionRequests.AsNoTracking()
            .Include(r => r.Department)
            .Include(r => r.AcademicSession)
            .Include(r => r.CurrentSemester)
            .Include(r => r.TargetSemester)
            .Include(r => r.Course)
            .AsQueryable();

        if (st.Equals("Pending", StringComparison.OrdinalIgnoreCase))
            q = q.Where(r => r.Status == PromotionRequestStatus.Pending);
        else if (st.Equals("Approved", StringComparison.OrdinalIgnoreCase))
            q = q.Where(r => r.Status == PromotionRequestStatus.Approved);
        else if (st.Equals("Rejected", StringComparison.OrdinalIgnoreCase))
            q = q.Where(r => r.Status == PromotionRequestStatus.Rejected);

        if (departmentId.HasValue && departmentId.Value > 0)
            q = q.Where(r => r.DepartmentId == departmentId.Value);

        var requests = await q.OrderByDescending(r => r.RequestedAt).ToListAsync();

        var vm = new AdminPromotionIndexVm
        {
            StatusFilter = st,
            DepartmentFilter = departmentId,
            Departments = departments,
            Requests = requests,
            Stats = stats
        };

        return View("~/Areas/Admin/Views/PromotionRequests/Index.cshtml", vm);
    }

    public async Task<IActionResult> Details(int id)
    {
        var req = await _db.SemesterPromotionRequests.AsNoTracking()
            .Include(r => r.Department)
            .Include(r => r.AcademicSession)
            .Include(r => r.CurrentSemester)
            .Include(r => r.TargetSemester)
            .Include(r => r.Course)
            .Include(r => r.Students)
                .ThenInclude(ps => ps.Student)
                    .ThenInclude(s => s.Course)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (req == null) return NotFound();

        return View("~/Areas/Admin/Views/PromotionRequests/Details.cshtml", req);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id)
    {
        var adminUserId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        var adminUserName = User.Identity?.Name ?? "Administrator";

        var (success, error, promotedCount) = await _promotionService.ApprovePromotionRequestAsync(id, adminUserId, adminUserName);

        if (!success)
        {
            TempData["Error"] = error ?? "Failed to approve promotion request.";
            return RedirectToAction(nameof(Details), new { id });
        }

        TempData["Success"] = $"Promotion Request #{id} successfully approved! {promotedCount} student(s) have been advanced to their next semester and course enrollments updated.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, string rejectionReason)
    {
        if (string.IsNullOrWhiteSpace(rejectionReason))
        {
            TempData["Error"] = "A mandatory rejection reason must be provided when rejecting a promotion request.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var adminUserId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        var adminUserName = User.Identity?.Name ?? "Administrator";

        var (success, error) = await _promotionService.RejectPromotionRequestAsync(id, rejectionReason.Trim(), adminUserId, adminUserName);

        if (!success)
        {
            TempData["Error"] = error ?? "Failed to reject promotion request.";
            return RedirectToAction(nameof(Details), new { id });
        }

        TempData["Warning"] = $"Promotion Request #{id} was rejected. HOD has been notified with the reason.";
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> History(int? departmentId, int? sessionId)
    {
        var departments = await _db.Departments.AsNoTracking().Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync();
        var sessions = await _db.AcademicSessions.AsNoTracking().Where(s => s.IsActive).OrderByDescending(s => s.IsCurrent).ThenByDescending(s => s.StartDate).ToListAsync();

        var q = _db.StudentPromotionHistories.AsNoTracking()
            .Include(h => h.Student)
            .Include(h => h.Department)
            .Include(h => h.AcademicSession)
            .Include(h => h.FromSemester)
            .Include(h => h.ToSemester)
            .AsQueryable();

        if (departmentId.HasValue && departmentId.Value > 0)
            q = q.Where(h => h.DepartmentId == departmentId.Value);

        if (sessionId.HasValue && sessionId.Value > 0)
            q = q.Where(h => h.AcademicSessionId == sessionId.Value);

        var list = await q.OrderByDescending(h => h.ApprovedAt).Take(200).ToListAsync();

        ViewBag.Departments = departments;
        ViewBag.Sessions = sessions;
        ViewBag.SelectedDept = departmentId;
        ViewBag.SelectedSession = sessionId;

        return View("~/Areas/Admin/Views/PromotionRequests/History.cshtml", list);
    }
}
