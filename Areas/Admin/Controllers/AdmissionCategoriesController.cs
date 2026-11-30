using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.AdminArea;

[Area("Admin"), Authorize(Roles = Roles.Admin)]
public class AdmissionCategoriesController : Controller
{
    private readonly AppDbContext _db;
    private readonly AuditService _audit;

    public AdmissionCategoriesController(AppDbContext db, AuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<IActionResult> Index(int? cycleId)
    {
        var cycles = await _db.AdmissionSessionCycles.AsNoTracking().OrderByDescending(c => c.Id).ToListAsync();
        cycleId ??= cycles.FirstOrDefault(c => c.Status == AdmissionSessionStatus.Open)?.Id ?? cycles.FirstOrDefault()?.Id;

        var cats = await _db.AdmissionCategories.AsNoTracking().OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name).ToListAsync();
        var quotas = cycleId.HasValue
            ? await _db.SeatQuotas.AsNoTracking().Include(q => q.Course).Include(q => q.AdmissionCategory).Where(q => q.AdmissionSessionCycleId == cycleId.Value).OrderBy(q => q.Course!.Name).ThenBy(q => q.AdmissionCategory!.DisplayOrder).ToListAsync()
            : new List<SeatQuota>();

        ViewBag.Cycles = cycles;
        ViewBag.CycleId = cycleId;
        ViewBag.Quotas = quotas;
        return View(cats);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCategory(int id, string name, string code, decimal defaultSeatPercentage, bool requiresDistrictMatch, bool requiresQuotaDocument, bool isActive, int displayOrder, string? description)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(code))
        {
            TempData["Error"] = "Category Name and Code are required.";
            return RedirectToAction(nameof(Index));
        }

        code = code.Trim().ToUpperInvariant();
        if (await _db.AdmissionCategories.AnyAsync(c => c.Code == code && c.Id != id))
        {
            TempData["Error"] = $"Category code '{code}' already exists.";
            return RedirectToAction(nameof(Index));
        }

        AdmissionCategory cat;
        bool isNew = id == 0;
        if (isNew)
        {
            cat = new AdmissionCategory();
            _db.AdmissionCategories.Add(cat);
        }
        else
        {
            cat = await _db.AdmissionCategories.FindAsync(id) ?? throw new InvalidOperationException("Category not found");
        }

        cat.Name = name.Trim();
        cat.Code = code;
        cat.DefaultSeatPercentage = defaultSeatPercentage;
        cat.RequiresDistrictMatch = requiresDistrictMatch;
        cat.RequiresQuotaDocument = requiresQuotaDocument;
        cat.IsActive = isActive;
        cat.DisplayOrder = displayOrder;
        cat.Description = description?.Trim();
        await _db.SaveChangesAsync();

        if (isNew)
        {
            var progs = await _db.AdmissionSessionPrograms.ToListAsync();
            foreach (var p in progs)
            {
                if (!await _db.SeatQuotas.AnyAsync(q => q.AdmissionSessionCycleId == p.AdmissionSessionCycleId && q.CourseId == p.CourseId && q.AdmissionCategoryId == cat.Id))
                {
                    _db.SeatQuotas.Add(new SeatQuota
                    {
                        AdmissionSessionCycleId = p.AdmissionSessionCycleId,
                        CourseId = p.CourseId,
                        AdmissionCategoryId = cat.Id,
                        AllocatedSeats = (int)Math.Round(p.TotalSeats * cat.DefaultSeatPercentage / 100m),
                        IsVisible = true
                    });
                }
            }
            await _db.SaveChangesAsync();
        }

        await _audit.LogAsync(isNew ? "Create" : "Update", "AdmissionCategory", $"{cat.Code} ({cat.Name})");
        TempData["Success"] = $"Admission category '{cat.Name}' saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleCategoryActive(int id)
    {
        var cat = await _db.AdmissionCategories.FindAsync(id);
        if (cat == null) return NotFound();
        cat.IsActive = !cat.IsActive;
        await _db.SaveChangesAsync();
        TempData["Success"] = cat.IsActive ? $"Category '{cat.Name}' enabled." : $"Category '{cat.Name}' hidden/disabled (historical data preserved).";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateQuotaVisibility(int quotaId, bool isVisible, string? hiddenInRoundsCsv, int? cycleId)
    {
        var q = await _db.SeatQuotas.FindAsync(quotaId);
        if (q == null) return NotFound();
        q.IsVisible = isVisible;
        q.HiddenInRoundsCsv = string.IsNullOrWhiteSpace(hiddenInRoundsCsv) ? null : hiddenInRoundsCsv.Trim();
        await _db.SaveChangesAsync();
        TempData["Success"] = "Category quota visibility updated cleanly (records preserved).";
        return RedirectToAction(nameof(Index), new { cycleId });
    }
}
