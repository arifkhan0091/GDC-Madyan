using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Controllers;

[AllowAnonymous]
public class AdmissionsController : Controller
{
    private readonly AppDbContext _db;
    private readonly AdmissionService _admissions;
    private readonly AdmissionSeatService _seats;
    private readonly AdmissionNotificationService _notif;
    private readonly CurrentPerson _me;

    public AdmissionsController(AppDbContext db, AdmissionService admissions, AdmissionSeatService seats, AdmissionNotificationService notif, CurrentPerson me)
    {
        _db = db;
        _admissions = admissions;
        _seats = seats;
        _notif = notif;
        _me = me;
    }

    [HttpGet]
    public async Task<IActionResult> DepartmentSeatSummary(int? sessionCycleId, int? departmentId, int? courseId)
    {
        var items = await _seats.GetSeatSummariesAsync(sessionCycleId, departmentId, courseId, onlyOpenPrograms: true);
        bool departmentOpen = items.Count > 0;
        if (departmentId.HasValue)
        {
            var dept = await _db.Departments.AsNoTracking().FirstOrDefaultAsync(d => d.Id == departmentId.Value && d.IsActive);
            departmentOpen = dept != null && dept.IsAdmissionOpen && items.Count > 0;
        }
        bool isStaff = User.IsInRole(Roles.Admin) || User.IsInRole(Roles.Staff);
        if (isStaff)
        {
            return Json(new
            {
                departmentOpen,
                totalSeats = items.Sum(x => x.TotalSeats),
                enrolledSeats = items.Sum(x => x.EnrolledSeats),
                remainingSeats = items.Sum(x => x.RemainingSeats),
                programs = items.Select(x => new
                {
                    x.CourseId,
                    x.CourseName,
                    x.CourseCode,
                    x.DepartmentId,
                    x.DepartmentName,
                    x.TotalSeats,
                    x.EnrolledSeats,
                    x.RemainingSeats,
                    x.IsEnabledForAdmission
                })
            });
        }
        return Json(new
        {
            departmentOpen,
            programs = items.Select(x => new
            {
                x.CourseId,
                x.CourseName,
                x.CourseCode,
                x.DepartmentId,
                x.DepartmentName,
                x.IsEnabledForAdmission
            })
        });
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? courseId, int? departmentId)
    {
        var page = await _db.WebsitePages.AsNoTracking()
            .FirstOrDefaultAsync(p => p.PageType == PageType.Admission && p.IsPublished);
        if (page != null)
            return RedirectToAction("Page", "Site", new { slug = page.Slug, departmentId, courseId });

        var fallback = new WebsitePage { Title = "Admissions", Slug = "admissions", PageType = PageType.Admission, IsPublished = true };
        return View("~/Views/Site/Page.cshtml", await HomeController.BuildAsync(_db, fallback, selectedDepartmentId: departmentId, selectedCourseId: courseId));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Apply(PublicAdmissionInputVm model, string? website)
    {
        if (!string.IsNullOrEmpty(website))
            return RedirectToAction("Index", "Home");

        var page = await _db.WebsitePages.AsNoTracking()
            .FirstOrDefaultAsync(p => p.PageType == PageType.Admission && p.IsPublished)
            ?? new WebsitePage { Title = "Admissions", Slug = "admissions", PageType = PageType.Admission, IsPublished = true };

        if (!ModelState.IsValid)
        {
            var vm = await HomeController.BuildAsync(_db, page, selectedDepartmentId: model.DepartmentId, selectedCourseId: model.CourseId);
            vm.AdmissionInput = model;
            return View("~/Views/Site/Page.cshtml", vm);
        }

        var result = await _admissions.SubmitApplicationAsync(model, model.ApplicantName, "Applicant");
        if (!result.Ok || result.Admission == null)
        {
            ModelState.AddModelError("", result.Error ?? "Application submission failed. Please review your details and try again.");
            var vm = await HomeController.BuildAsync(_db, page, selectedDepartmentId: model.DepartmentId, selectedCourseId: model.CourseId);
            vm.AdmissionInput = model;
            return View("~/Views/Site/Page.cshtml", vm);
        }

        return RedirectToAction(nameof(Confirmation), new
        {
            appNo = result.Admission.ApplicationNo,
            token = result.Admission.TrackingToken
        });
    }

    [HttpGet]
    public async Task<IActionResult> Confirmation(string? appNo, string? token)
    {
        if (string.IsNullOrWhiteSpace(appNo) || string.IsNullOrWhiteSpace(token))
            return RedirectToAction(nameof(Track));

        var app = await _admissions.LookupByTokenAsync(appNo, token);
        if (app == null)
        {
            TempData["Error"] = "Application confirmation could not be verified. Use the status tracker below with your Tracking ID / Application ID and CNIC/Phone/Email.";
            return RedirectToAction(nameof(Track), new { appNo });
        }

        var cnic = app.NormalizedCnic;
        var trk = app.TrackingId;
        ViewBag.SiblingApplications = await _db.Admissions.AsNoTracking()
            .Include(a => a.Course)
            .Include(a => a.Department)
            .Where(a => (!string.IsNullOrEmpty(cnic) && a.NormalizedCnic == cnic) ||
                        (!string.IsNullOrEmpty(trk) && a.TrackingId == trk))
            .OrderBy(a => a.Id)
            .ToListAsync();
        return View(app);
    }

    [HttpGet]
    public async Task<IActionResult> PortalCredentials(string? token)
    {
        var (app, state, message) = await _admissions.LookupCredentialShareAsync(token);
        ViewBag.State = state;
        ViewBag.Message = message;
        Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
        Response.Headers["Pragma"] = "no-cache";
        return View(app);
    }

    [HttpGet]
    public async Task<IActionResult> Track(string? appNo, string? token)
    {
        var vm = new PublicAdmissionTrackVm { ApplicationNo = appNo, Token = token };
        if (!string.IsNullOrWhiteSpace(appNo) && !string.IsNullOrWhiteSpace(token))
        {
            vm.Searched = true;
            var (app, err) = await _admissions.LookupForTrackingAsync(appNo, null, token);
            vm.Application = app;
            vm.ErrorMessage = err;
            if (app != null) await PopulateTrackingBundleAsync(vm, app);
        }
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Track(PublicAdmissionTrackVm input)
    {
        var vm = new PublicAdmissionTrackVm
        {
            ApplicationNo = input.ApplicationNo,
            VerificationValue = input.VerificationValue,
            Searched = true
        };

        var (app, err) = await _admissions.LookupForTrackingAsync(input.ApplicationNo, input.VerificationValue);
        vm.Application = app;
        vm.ErrorMessage = err;
        if (app != null)
        {
            vm.Token = app.TrackingToken;
            await PopulateTrackingBundleAsync(vm, app);
        }
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AcceptOffer(int offerId, string appNo, string token)
    {
        var (app, _) = await _admissions.LookupForTrackingAsync(appNo, null, token);
        if (app == null) return RedirectToAction(nameof(Track));

        var offer = await _db.AdmissionOffers
            .Include(o => o.Admission)
            .Include(o => o.Course)
            .FirstOrDefaultAsync(o => o.Id == offerId && (o.AdmissionId == app.Id || (app.TrackingId != null && o.Admission!.TrackingId == app.TrackingId)));
        if (offer == null)
        {
            TempData["Error"] = "Admission offer not found.";
            return RedirectToAction(nameof(Track), new { appNo, token });
        }
        if (offer.Status == AdmissionOfferStatus.Pending)
        {
            offer.Status = AdmissionOfferStatus.Accepted;
            offer.AcceptedAt = DateTime.UtcNow;
            if (offer.Admission != null)
            {
                offer.Admission.MeritLifecycleStatus = MeritEntryStatus.OfferAccepted;
            }
            var entries = await _db.MeritListEntries.Where(m => m.Id == offer.MeritListEntryId).ToListAsync();
            foreach (var me in entries) me.SelectionStatus = MeritEntryStatus.OfferAccepted;
            _db.AdmissionAuditLogs.Add(new AdmissionAuditLog
            {
                EntityType = "AdmissionOffer",
                EntityId = offer.Id,
                TrackingId = offer.Admission?.TrackingId,
                ApplicationNo = offer.Admission?.ApplicationNo,
                Action = "OfferAcceptedByApplicant",
                UpdatedValue = $"Offer {offer.OfferCode} accepted for {offer.Course?.Name}",
                PerformedByName = app.ApplicantName
            });
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Offer {offer.OfferCode} accepted! Please pay the admission challan before {offer.ExpiryDate:dd MMM yyyy}.";
        }
        return RedirectToAction(nameof(Track), new { appNo, token });
    }

    private async Task PopulateTrackingBundleAsync(PublicAdmissionTrackVm vm, Admission app)
    {
        PopulateCorrectionVmIfNeeded(vm, app);
        var cnic = app.NormalizedCnic;
        var trk = app.TrackingId;
        vm.SiblingApplications = await _db.Admissions.AsNoTracking()
            .Include(a => a.Department)
            .Include(a => a.Course)
            .Include(a => a.AdmissionCategory)
            .Include(a => a.Student)
            .Where(a => (!string.IsNullOrEmpty(cnic) && a.NormalizedCnic == cnic) ||
                        (!string.IsNullOrEmpty(trk) && a.TrackingId == trk))
            .OrderBy(a => a.Id)
            .ToListAsync();
        var appIds = vm.SiblingApplications.Count > 0 ? vm.SiblingApplications.Select(x => x.Id).ToList() : new List<int> { app.Id };
        vm.MeritEntries = await _db.MeritListEntries.AsNoTracking()
            .Include(m => m.MeritListRound!).ThenInclude(r => r.Course)
            .Include(m => m.AdmissionCategory)
            .Where(m => appIds.Contains(m.AdmissionId) && m.MeritListRound != null && m.MeritListRound.Status == MeritRoundStatus.Published)
            .OrderByDescending(m => m.Id)
            .ToListAsync();
        vm.Offers = await _db.AdmissionOffers.AsNoTracking()
            .Include(o => o.Course)
            .Include(o => o.AdmissionCategory)
            .Include(o => o.MeritListRound)
            .Where(o => appIds.Contains(o.AdmissionId))
            .OrderByDescending(o => o.Id)
            .ToListAsync();
        vm.Invoices = await _db.StudentFees.AsNoTracking()
            .Include(f => f.FeeStructure)
            .Include(f => f.Payments)
            .Where(f => (f.AdmissionId != null && appIds.Contains(f.AdmissionId.Value)) || (app.StudentId != null && f.StudentId == app.StudentId))
            .OrderByDescending(f => f.Id)
            .ToListAsync();

        var deptId = app.DepartmentId ?? app.Course?.DepartmentId;
        var deptCourseIds = deptId.HasValue
            ? await _db.Courses.AsNoTracking().Where(c => c.DepartmentId == deptId.Value).Select(c => c.Id).ToListAsync()
            : new List<int>();
        vm.ApplicableFeeStructures = await _db.FeeStructures.AsNoTracking()
            .Where(fs => !fs.IsDeleted && (fs.CourseId == null
                         || (app.CourseId != null && fs.CourseId == app.CourseId)
                         || (fs.CourseId != null && deptCourseIds.Contains(fs.CourseId.Value))))
            .OrderBy(fs => fs.Name)
            .ToListAsync();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitCorrection(CorrectionResubmitVm correction)
    {
        if (!ModelState.IsValid)
        {
            var (appInvalid, _) = await _admissions.LookupForTrackingAsync(correction.ApplicationNo, null, correction.Token);
            if (appInvalid == null) return RedirectToAction(nameof(Track));
            return View("Track", new PublicAdmissionTrackVm
            {
                ApplicationNo = correction.ApplicationNo,
                Token = correction.Token,
                Searched = true,
                Application = appInvalid,
                Correction = correction
            });
        }

        var res = await _admissions.SubmitCorrectionAsync(correction);
        if (!res.Ok)
        {
            ModelState.AddModelError("", res.Error ?? "Could not submit corrections.");
            var (appErr, _) = await _admissions.LookupForTrackingAsync(correction.ApplicationNo, null, correction.Token);
            if (appErr == null)
            {
                TempData["Error"] = res.Error ?? "Invalid application verification.";
                return RedirectToAction(nameof(Track));
            }
            return View("Track", new PublicAdmissionTrackVm
            {
                ApplicationNo = correction.ApplicationNo,
                Token = correction.Token,
                Searched = true,
                Application = appErr,
                Correction = correction
            });
        }

        TempData["Success"] = "Your corrected information and documents have been saved to PostgreSQL and sent back to the Admission Office for review.";
        return RedirectToAction(nameof(Track), new { appNo = correction.ApplicationNo, token = correction.Token });
    }

    [HttpGet]
    public async Task<IActionResult> Document(int id, string? appNo, string? token, bool download = false)
    {
        var doc = await _db.AdmissionDocuments
            .AsNoTracking()
            .Include(d => d.Admission)
            .FirstOrDefaultAsync(d => d.Id == id);
        if (doc?.Admission == null) return NotFound();

        bool authorized = false;
        if (User.Identity?.IsAuthenticated == true)
        {
            if (User.IsInRole(Roles.Admin))
            {
                authorized = true;
            }
            else if (User.IsInRole(Roles.HOD))
            {
                var uid = _me.UserId;
                var hodDeptId = await _db.Departments.Where(d => d.HodTeacher!.UserId == uid).Select(d => d.Id).FirstOrDefaultAsync();
                if (hodDeptId == 0)
                    hodDeptId = await _db.Teachers.Where(t => t.UserId == uid).Select(t => t.DepartmentId).FirstOrDefaultAsync();
                authorized = hodDeptId != 0 && doc.Admission.DepartmentId == hodDeptId;
            }
            else if (User.IsInRole(Roles.Student))
            {
                var st = await _me.StudentAsync();
                authorized = st != null && doc.Admission.StudentId == st.Id;
            }
        }

        if (!authorized && !string.IsNullOrWhiteSpace(appNo) && !string.IsNullOrWhiteSpace(token))
        {
            authorized = string.Equals(doc.Admission.ApplicationNo, appNo.Trim(), StringComparison.OrdinalIgnoreCase)
                         && AdmissionService.TokensMatch(doc.Admission.TrackingToken, token);
        }

        if (!authorized) return StatusCode(StatusCodes.Status403Forbidden);

        var fullPath = _admissions.ResolvePhysicalPath(doc.RelativeStoragePath);
        if (fullPath == null || !System.IO.File.Exists(fullPath)) return NotFound();

        Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
        Response.Headers["Pragma"] = "no-cache";
        Response.Headers["X-Content-Type-Options"] = "nosniff";

        if (download)
            return PhysicalFile(fullPath, doc.ContentType, doc.OriginalFileName);
        return PhysicalFile(fullPath, doc.ContentType);
    }

    private static void PopulateCorrectionVmIfNeeded(PublicAdmissionTrackVm vm, Admission app)
    {
        if (app.Status != AdmissionStatus.CorrectionRequested) return;
        vm.Correction = new CorrectionResubmitVm
        {
            ApplicationNo = app.ApplicationNo,
            Token = app.TrackingToken ?? "",
            ApplicantName = app.ApplicantName,
            FatherName = app.FatherName,
            Gender = app.Gender,
            DateOfBirth = app.DateOfBirth,
            Cnic = app.Cnic,
            Phone = app.Phone,
            GuardianPhone = app.GuardianPhone,
            Email = app.Email,
            City = app.City,
            Domicile = app.Domicile,
            Address = app.Address,
            PreviousQualification = app.PreviousQualification,
            PreviousInstitution = app.PreviousInstitution,
            BoardOrUniversity = app.BoardOrUniversity,
            PassingYear = app.PassingYear,
            PreviousRollNo = app.PreviousRollNo,
            TotalMarks = app.TotalMarks,
            ObtainedMarks = app.ObtainedMarks,
            PreviousPercentage = app.PreviousPercentage
        };
    }
}
