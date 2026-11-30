using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Controllers;

[AllowAnonymous]
public class MeritListsController : Controller
{
    private readonly AppDbContext _db;
    private readonly MeritListService _merit;

    public MeritListsController(AppDbContext db, MeritListService merit)
    {
        _db = db;
        _merit = merit;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? cycleId, int? courseId, int? roundNumber, int? categoryId, bool waitingOnly = false)
    {
        var cycles = await _db.AdmissionSessionCycles.AsNoTracking().OrderByDescending(c => c.Id).ToListAsync();
        cycleId ??= cycles.FirstOrDefault(c => c.Status == AdmissionSessionStatus.Open)?.Id ?? cycles.FirstOrDefault()?.Id;

        var roundsQ = _db.MeritListRounds.AsNoTracking()
            .Include(r => r.Course!).ThenInclude(c => c.Department)
            .Include(r => r.AdmissionSessionCycle)
            .Include(r => r.Entries.OrderBy(e => e.Rank)).ThenInclude(e => e.Admission)
            .Include(r => r.Entries).ThenInclude(e => e.AdmissionCategory)
            .Where(r => r.Status == MeritRoundStatus.Published);

        if (cycleId.HasValue) roundsQ = roundsQ.Where(r => r.AdmissionSessionCycleId == cycleId.Value);
        if (courseId.HasValue) roundsQ = roundsQ.Where(r => r.CourseId == courseId.Value);
        if (roundNumber.HasValue) roundsQ = roundsQ.Where(r => r.RoundNumber == roundNumber.Value);

        var rounds = await roundsQ.OrderByDescending(r => r.PublishedAt).ThenBy(r => r.RoundNumber).ToListAsync();
        ViewBag.Cycles = cycles;
        ViewBag.CycleId = cycleId;
        ViewBag.CourseId = courseId;
        ViewBag.RoundNumber = roundNumber;
        ViewBag.CategoryId = categoryId;
        ViewBag.WaitingOnly = waitingOnly;
        ViewBag.Courses = await _db.Courses.AsNoTracking().Where(c => c.IsActive && !c.IsArchived).OrderBy(c => c.Name).ToListAsync();
        ViewBag.Categories = await _db.AdmissionCategories.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.DisplayOrder).ToListAsync();
        return View(rounds);
    }

    [HttpGet]
    public async Task<IActionResult> Pdf(int id)
    {
        var r = await _db.MeritListRounds.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.Status == MeritRoundStatus.Published);
        if (r == null) return NotFound();
        var pdf = await _merit.ExportPdfAsync(id, privacySafePublic: true);
        return File(pdf, "application/pdf", $"PublishedMeritList_{r.Id}.pdf");
    }
}
