using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.AdminArea;

[Area("Admin"), Authorize(Roles = Roles.Admin)]
public class AdmissionEnrollmentController : Controller
{
    private readonly AppDbContext _db;

    public AdmissionEnrollmentController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index(int? cycleId, int? courseId)
    {
        var ready = await _db.Admissions.AsNoTracking()
            .Include(a => a.Department)
            .Include(a => a.Course)
            .Include(a => a.AdmissionCategory)
            .Include(a => a.AdmissionSessionCycle)
            .Where(a => a.StudentId == null
                        && a.Status != AdmissionStatus.Enrolled
                        && a.Status != AdmissionStatus.Rejected
                        && (a.Status == AdmissionStatus.Approved || a.MeritLifecycleStatus == MeritEntryStatus.Selected || a.MeritLifecycleStatus == MeritEntryStatus.OfferAccepted))
            .Where(a => cycleId == null || a.AdmissionSessionCycleId == cycleId)
            .Where(a => courseId == null || a.CourseId == courseId)
            .OrderByDescending(a => a.MeritScore)
            .ThenByDescending(a => a.Id)
            .ToListAsync();

        var enrolled = await _db.Admissions.AsNoTracking()
            .Include(a => a.Department)
            .Include(a => a.Course)
            .Include(a => a.Student)
            .Where(a => a.Status == AdmissionStatus.Enrolled && a.StudentId != null)
            .Where(a => cycleId == null || a.AdmissionSessionCycleId == cycleId)
            .Where(a => courseId == null || a.CourseId == courseId)
            .OrderByDescending(a => a.EnrolledAt)
            .Take(60)
            .ToListAsync();

        ViewBag.Enrolled = enrolled;
        ViewBag.Cycles = await _db.AdmissionSessionCycles.AsNoTracking().OrderByDescending(c => c.Id).ToListAsync();
        ViewBag.Courses = await _db.Courses.AsNoTracking().Where(c => !c.IsArchived).OrderBy(c => c.Name).ToListAsync();
        ViewBag.CycleId = cycleId;
        ViewBag.CourseId = courseId;
        return View(ready);
    }
}
