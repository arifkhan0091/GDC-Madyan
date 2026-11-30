using System.Security.Claims;
using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.AdminArea;

[Area("Admin"), Authorize(Roles = Roles.Admin)]
public class MeritManagementController : Controller
{
    private readonly AppDbContext _db;
    private readonly MeritListService _merit;
    private readonly AdmissionSeatService _seats;

    public MeritManagementController(AppDbContext db, MeritListService merit, AdmissionSeatService seats)
    {
        _db = db;
        _merit = merit;
        _seats = seats;
    }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    private string UserName => User.Identity?.Name ?? "Admin";

    public async Task<IActionResult> Generate(int? cycleId, int? courseId)
    {
        var cycles = await _db.AdmissionSessionCycles.AsNoTracking().OrderByDescending(c => c.Id).ToListAsync();
        cycleId ??= cycles.FirstOrDefault(c => c.Status == AdmissionSessionStatus.Open)?.Id ?? cycles.FirstOrDefault()?.Id;

        var courses = await _db.Courses.AsNoTracking().Include(c => c.Department).Where(c => c.IsActive && !c.IsArchived).OrderBy(c => c.Department!.Name).ThenBy(c => c.Name).ToListAsync();
        var recentRounds = await _db.MeritListRounds.AsNoTracking()
            .Include(r => r.Course)
            .Include(r => r.AdmissionSessionCycle)
            .Include(r => r.Entries)
            .Where(r => cycleId == null || r.AdmissionSessionCycleId == cycleId)
            .OrderByDescending(r => r.Id)
            .Take(20)
            .ToListAsync();

        ViewBag.Cycles = cycles;
        ViewBag.CycleId = cycleId;
        ViewBag.CourseId = courseId;
        ViewBag.Courses = courses;
        ViewBag.RecentRounds = recentRounds;
        ViewBag.SeatSummaries = await _seats.GetSeatSummariesAsync(cycleId);
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateDraft(int cycleId, int courseId, int roundNumber, DateOnly feeDeadline)
    {
        var (ok, msg, round) = await _merit.GenerateDraftAsync(cycleId, courseId, roundNumber, feeDeadline, UserId, UserName);
        TempData[ok ? "Success" : "Error"] = msg;
        if (ok && round != null) return RedirectToAction(nameof(Details), new { id = round.Id });
        return RedirectToAction(nameof(Generate), new { cycleId, courseId });
    }

    public async Task<IActionResult> Round(int round = 1, int? cycleId = null, int? courseId = null)
    {
        var cycles = await _db.AdmissionSessionCycles.AsNoTracking().OrderByDescending(c => c.Id).ToListAsync();
        cycleId ??= cycles.FirstOrDefault(c => c.Status == AdmissionSessionStatus.Open)?.Id ?? cycles.FirstOrDefault()?.Id;

        var q = _db.MeritListRounds.AsNoTracking()
            .Include(r => r.Course!).ThenInclude(c => c.Department)
            .Include(r => r.AdmissionSessionCycle)
            .Include(r => r.Entries)
            .Where(r => r.RoundNumber == round);
        if (cycleId.HasValue) q = q.Where(r => r.AdmissionSessionCycleId == cycleId.Value);
        if (courseId.HasValue) q = q.Where(r => r.CourseId == courseId.Value);

        var rounds = await q.OrderByDescending(r => r.Id).ToListAsync();
        ViewBag.RoundNumber = round;
        ViewBag.Cycles = cycles;
        ViewBag.CycleId = cycleId;
        ViewBag.CourseId = courseId;
        ViewBag.Courses = await _db.Courses.AsNoTracking().Where(c => !c.IsArchived).OrderBy(c => c.Name).ToListAsync();
        return View(rounds);
    }

    public async Task<IActionResult> Details(int id)
    {
        var r = await _db.MeritListRounds.AsNoTracking()
            .Include(x => x.Course!).ThenInclude(c => c.Department)
            .Include(x => x.AdmissionSessionCycle)
            .Include(x => x.Entries.OrderBy(e => e.Rank)).ThenInclude(e => e.Admission)
            .Include(x => x.Entries).ThenInclude(e => e.AdmissionCategory)
            .Include(x => x.Histories.OrderByDescending(h => h.PerformedAt))
            .FirstOrDefaultAsync(x => x.Id == id);
        if (r == null) return NotFound();
        return View(r);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateEntry(int roundId, int entryId, MeritEntryStatus entryStatus, decimal? compositeScore, string? notes)
    {
        var (ok, msg) = await _merit.UpdateEntryAsync(entryId, entryStatus, compositeScore, notes, UserName);
        TempData[ok ? "Success" : "Error"] = msg;
        return RedirectToAction(nameof(Details), new { id = roundId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id)
    {
        var (ok, msg) = await _merit.ApproveRoundAsync(id, UserId, UserName);
        TempData[ok ? "Success" : "Error"] = msg;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(int id)
    {
        var (ok, msg) = await _merit.PublishRoundAsync(id, UserId, UserName);
        TempData[ok ? "Success" : "Error"] = msg;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Unpublish(int id, string? reason)
    {
        var (ok, msg) = await _merit.UnpublishOrCancelAsync(id, false, reason ?? "Unpublished by Admin", UserName);
        TempData[ok ? "Success" : "Error"] = msg;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, string? reason)
    {
        var (ok, msg) = await _merit.UnpublishOrCancelAsync(id, true, reason ?? "Cancelled by Admin", UserName);
        TempData[ok ? "Success" : "Error"] = msg;
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Pdf(int id)
    {
        var bytes = await _merit.ExportPdfAsync(id, privacySafePublic: false);
        return File(bytes, "application/pdf", $"MeritList_{id}.pdf");
    }

    public async Task<IActionResult> WaitingList(int? cycleId, int? courseId)
    {
        var cycles = await _db.AdmissionSessionCycles.AsNoTracking().OrderByDescending(c => c.Id).ToListAsync();
        cycleId ??= cycles.FirstOrDefault(c => c.Status == AdmissionSessionStatus.Open)?.Id ?? cycles.FirstOrDefault()?.Id;

        var q = _db.MeritListEntries.AsNoTracking()
            .Include(e => e.Admission)
            .Include(e => e.AdmissionCategory)
            .Include(e => e.MeritListRound!).ThenInclude(r => r.Course)
            .Where(e => e.SelectionStatus == MeritEntryStatus.Waiting);
        if (cycleId.HasValue) q = q.Where(e => e.MeritListRound!.AdmissionSessionCycleId == cycleId.Value);
        if (courseId.HasValue) q = q.Where(e => e.MeritListRound!.CourseId == courseId.Value);

        var items = await q.OrderByDescending(e => e.MeritPercentage).ThenBy(e => e.Rank).ToListAsync();
        ViewBag.Cycles = cycles;
        ViewBag.CycleId = cycleId;
        ViewBag.CourseId = courseId;
        ViewBag.Courses = await _db.Courses.AsNoTracking().Where(c => !c.IsArchived).OrderBy(c => c.Name).ToListAsync();
        return View(items);
    }

    public async Task<IActionResult> Published(int? cycleId)
    {
        var rounds = await _db.MeritListRounds.AsNoTracking()
            .Include(r => r.Course!).ThenInclude(c => c.Department)
            .Include(r => r.AdmissionSessionCycle)
            .Include(r => r.Entries)
            .Where(r => r.Status == MeritRoundStatus.Published && (cycleId == null || r.AdmissionSessionCycleId == cycleId))
            .OrderByDescending(r => r.PublishedAt)
            .ToListAsync();
        ViewBag.Cycles = await _db.AdmissionSessionCycles.AsNoTracking().OrderByDescending(c => c.Id).ToListAsync();
        ViewBag.CycleId = cycleId;
        return View(rounds);
    }
}
