using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.AdminArea;

[Area("Admin"), Authorize(Roles = Roles.Admin)]
public class AdmissionOffersController : Controller
{
    private readonly AppDbContext _db;

    public AdmissionOffersController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index(int? cycleId, int? courseId, AdmissionOfferStatus? status)
    {
        var q = _db.AdmissionOffers.AsNoTracking()
            .Include(o => o.Admission)
            .Include(o => o.Course)
            .Include(o => o.AdmissionCategory)
            .Include(o => o.MeritListRound)
            .AsQueryable();

        if (cycleId.HasValue) q = q.Where(o => o.MeritListRound != null && o.MeritListRound.AdmissionSessionCycleId == cycleId.Value);
        if (courseId.HasValue) q = q.Where(o => o.CourseId == courseId.Value);
        if (status.HasValue) q = q.Where(o => o.Status == status.Value);

        var list = await q.OrderByDescending(o => o.Id).ToListAsync();
        var offerIds = list.Select(o => o.Id).ToList();
        var invMap = await _db.StudentFees.AsNoTracking()
            .Include(f => f.Payments)
            .Where(f => f.AdmissionOfferId != null && offerIds.Contains(f.AdmissionOfferId.Value))
            .ToDictionaryAsync(f => f.AdmissionOfferId!.Value);

        ViewBag.InvoicesMap = invMap;
        ViewBag.Cycles = await _db.AdmissionSessionCycles.AsNoTracking().OrderByDescending(c => c.Id).ToListAsync();
        ViewBag.Courses = await _db.Courses.AsNoTracking().Where(c => !c.IsArchived).OrderBy(c => c.Name).ToListAsync();
        ViewBag.CycleId = cycleId;
        ViewBag.CourseId = courseId;
        ViewBag.Status = status;
        return View(list);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateOfferStatus(int id, AdmissionOfferStatus status)
    {
        var offer = await _db.AdmissionOffers.Include(o => o.Admission).FirstOrDefaultAsync(o => o.Id == id);
        if (offer == null) return NotFound();
        offer.Status = status;
        if (status == AdmissionOfferStatus.Accepted) offer.AcceptedAt ??= DateTime.UtcNow;
        if (status == AdmissionOfferStatus.Cancelled && offer.Admission != null)
        {
            offer.CancelledAt = DateTime.UtcNow;
            offer.Admission.MeritLifecycleStatus = MeritEntryStatus.AdmissionCancelled;
        }
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Offer {offer.OfferCode} status updated to {status}.";
        return RedirectToAction(nameof(Index));
    }
}
