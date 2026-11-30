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

    public SeatManagementController(AppDbContext db, AdmissionSeatService seats, AuditService audit)
    {
        _db = db;
        _seats = seats;
        _audit = audit;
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
        await _audit.LogAsync("UpdateSeats", "SeatManagement", $"Cycle={cycleId}, Course={courseId}, TotalSeats={totalSeats}");
        TempData["Success"] = "Program total seats and category quotas updated.";
        return RedirectToAction(nameof(Index), new { cycleId });
    }
}
