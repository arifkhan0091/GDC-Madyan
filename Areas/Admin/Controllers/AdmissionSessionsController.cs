using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.AdminArea;

[Area("Admin"), Authorize(Roles = Roles.Admin)]
public class AdmissionSessionsController : Controller
{
    private readonly AppDbContext _db;
    private readonly AuditService _audit;

    public AdmissionSessionsController(AppDbContext db, AuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<IActionResult> Index()
    {
        var list = await _db.AdmissionSessionCycles.AsNoTracking()
            .Include(s => s.AcademicSession)
            .Include(s => s.ProgramConfigs)
            .OrderByDescending(s => s.Id)
            .ToListAsync();

        var appCounts = await _db.Admissions.AsNoTracking()
            .Where(a => a.AdmissionSessionCycleId != null)
            .GroupBy(a => a.AdmissionSessionCycleId!.Value)
            .Select(g => new { g.Key, C = g.Count(), Enrolled = g.Count(x => x.Status == AdmissionStatus.Enrolled) })
            .ToDictionaryAsync(x => x.Key);

        ViewBag.AppCounts = appCounts;
        ViewBag.AcademicSessions = await _db.AcademicSessions.AsNoTracking().OrderByDescending(s => s.Id).ToListAsync();
        return View(list);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSession(
        int id,
        string name,
        string code,
        int? academicSessionId,
        DateOnly applicationStartDate,
        DateOnly applicationEndDate,
        DateOnly admissionDeadline,
        DateOnly feeSubmissionDeadline,
        AdmissionSessionStatus status,
        bool isApplicationsOpen,
        string? description)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(code))
        {
            TempData["Error"] = "Session Name and Session Code are required.";
            return RedirectToAction(nameof(Index));
        }

        code = code.Trim().ToUpperInvariant();
        var dupCode = await _db.AdmissionSessionCycles.AnyAsync(s => s.Code == code && s.Id != id);
        if (dupCode)
        {
            TempData["Error"] = $"Admission session code '{code}' already exists.";
            return RedirectToAction(nameof(Index));
        }

        AdmissionSessionCycle cycle;
        bool isNew = id == 0;
        if (isNew)
        {
            cycle = new AdmissionSessionCycle();
            _db.AdmissionSessionCycles.Add(cycle);
        }
        else
        {
            cycle = await _db.AdmissionSessionCycles.FindAsync(id) ?? throw new InvalidOperationException("Session not found");
        }

        cycle.Name = name.Trim();
        cycle.Code = code;
        cycle.AcademicSessionId = academicSessionId;
        cycle.ApplicationStartDate = applicationStartDate;
        cycle.ApplicationEndDate = applicationEndDate;
        cycle.AdmissionDeadline = admissionDeadline;
        cycle.FeeSubmissionDeadline = feeSubmissionDeadline;
        cycle.Status = status;
        cycle.IsApplicationsOpen = isApplicationsOpen && status == AdmissionSessionStatus.Open;
        cycle.Description = description?.Trim();

        await _db.SaveChangesAsync();

        if (isNew)
        {
            // Seed all active non-archived programs & quotas into the newly created session automatically
            var activeCourses = await _db.Courses.Where(c => c.IsActive && !c.IsArchived).ToListAsync();
            var cats = await _db.AdmissionCategories.Where(c => c.IsActive).ToListAsync();
            foreach (var c in activeCourses)
            {
                _db.AdmissionSessionPrograms.Add(new AdmissionSessionProgram
                {
                    AdmissionSessionCycleId = cycle.Id,
                    CourseId = c.Id,
                    TotalSeats = 30,
                    IsEnabled = c.IsAdmissionOpen
                });
                foreach (var cat in cats)
                {
                    _db.SeatQuotas.Add(new SeatQuota
                    {
                        AdmissionSessionCycleId = cycle.Id,
                        CourseId = c.Id,
                        AdmissionCategoryId = cat.Id,
                        AllocatedSeats = (int)Math.Round(30 * cat.DefaultSeatPercentage / 100m),
                        IsVisible = true
                    });
                }
            }
            _db.MeritCriteria.Add(new MeritCriterion
            {
                AdmissionSessionCycleId = cycle.Id,
                MatricWeightagePercent = 40m,
                InterWeightagePercent = 60m,
                MinMatricPercentage = 45m,
                MinInterPercentage = 45m,
                TieBreaker1 = TieBreakerRule.InterPercentageDesc,
                TieBreaker2 = TieBreakerRule.MatricPercentageDesc,
                TieBreaker3 = TieBreakerRule.DateOfBirthAsc
            });
            await _db.SaveChangesAsync();
        }

        await _audit.LogAsync(isNew ? "Create" : "Update", "AdmissionSessionCycle", $"{cycle.Code} - {cycle.Name} ({cycle.Status})");
        _db.AdmissionAuditLogs.Add(new AdmissionAuditLog
        {
            EntityType = "AdmissionSessionCycle",
            EntityId = cycle.Id,
            Action = isNew ? "SessionCreated" : "SessionUpdated",
            UpdatedValue = $"{cycle.Name} [{cycle.Code}] Status={cycle.Status}, AppsOpen={cycle.IsApplicationsOpen}",
            PerformedByName = User.Identity?.Name ?? "Admin"
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = isNew ? $"Admission session '{cycle.Name}' created with all active programs." : $"Admission session '{cycle.Name}' updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleApplications(int id)
    {
        var cycle = await _db.AdmissionSessionCycles.FindAsync(id);
        if (cycle == null) return NotFound();
        cycle.IsApplicationsOpen = !cycle.IsApplicationsOpen;
        if (cycle.IsApplicationsOpen && cycle.Status != AdmissionSessionStatus.Open)
            cycle.Status = AdmissionSessionStatus.Open;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("ToggleApplications", "AdmissionSessionCycle", $"{cycle.Code} IsApplicationsOpen={cycle.IsApplicationsOpen}");
        TempData["Success"] = cycle.IsApplicationsOpen ? $"Applications opened for {cycle.Name}." : $"Applications paused/closed for {cycle.Name}.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Configure(int id)
    {
        var cycle = await _db.AdmissionSessionCycles.AsNoTracking().Include(c => c.AcademicSession).FirstOrDefaultAsync(c => c.Id == id);
        if (cycle == null) return NotFound();

        var courses = await _db.Courses.AsNoTracking().Include(c => c.Department).Where(c => !c.IsArchived).OrderBy(c => c.Department!.Name).ThenBy(c => c.Name).ToListAsync();
        var configs = await _db.AdmissionSessionPrograms.AsNoTracking().Where(p => p.AdmissionSessionCycleId == id).ToDictionaryAsync(p => p.CourseId);
        var defaultCriteria = await _db.MeritCriteria.AsNoTracking().FirstOrDefaultAsync(m => m.AdmissionSessionCycleId == id && m.CourseId == null)
                           ?? new MeritCriterion { AdmissionSessionCycleId = id };

        ViewBag.Courses = courses;
        ViewBag.Configs = configs;
        ViewBag.MeritCriterion = defaultCriteria;
        return View(cycle);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMeritCriterion(
        int admissionSessionCycleId,
        decimal matricWeightagePercent,
        decimal interWeightagePercent,
        decimal entryTestWeightagePercent,
        decimal minMatricPercentage,
        decimal minInterPercentage,
        string? eligibleDistricts,
        bool requireQuotaDocument,
        bool requireVerifiedStatus,
        TieBreakerRule tieBreaker1,
        TieBreakerRule tieBreaker2,
        TieBreakerRule tieBreaker3,
        string? notes)
    {
        var sum = matricWeightagePercent + interWeightagePercent + entryTestWeightagePercent;
        if (Math.Abs(sum - 100m) > 0.01m)
        {
            TempData["Error"] = $"Merit formula weightages must total 100% (currently {sum:0.##}%).";
            return RedirectToAction(nameof(Configure), new { id = admissionSessionCycleId });
        }

        var mc = await _db.MeritCriteria.FirstOrDefaultAsync(m => m.AdmissionSessionCycleId == admissionSessionCycleId && m.CourseId == null);
        if (mc == null)
        {
            mc = new MeritCriterion { AdmissionSessionCycleId = admissionSessionCycleId };
            _db.MeritCriteria.Add(mc);
        }
        mc.MatricWeightagePercent = matricWeightagePercent;
        mc.InterWeightagePercent = interWeightagePercent;
        mc.EntryTestWeightagePercent = entryTestWeightagePercent;
        mc.MinMatricPercentage = minMatricPercentage;
        mc.MinInterPercentage = minInterPercentage;
        mc.EligibleDistricts = eligibleDistricts?.Trim();
        mc.RequireQuotaDocument = requireQuotaDocument;
        mc.RequireVerifiedStatus = requireVerifiedStatus;
        mc.TieBreaker1 = tieBreaker1;
        mc.TieBreaker2 = tieBreaker2;
        mc.TieBreaker3 = tieBreaker3;
        mc.FormulaDescription = notes?.Trim();
        await _db.SaveChangesAsync();

        _db.AdmissionAuditLogs.Add(new AdmissionAuditLog
        {
            EntityType = "MeritCriterion",
            EntityId = mc.Id,
            Action = "MeritFormulaUpdated",
            UpdatedValue = $"Matric {matricWeightagePercent}% + Inter {interWeightagePercent}% + Test {entryTestWeightagePercent}% | Min Matric {minMatricPercentage}% / Inter {minInterPercentage}%",
            PerformedByName = User.Identity?.Name ?? "Admin"
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = "Session merit formula & eligibility criteria updated.";
        return RedirectToAction(nameof(Configure), new { id = admissionSessionCycleId });
    }
}
