using System.Security.Claims;
using System.Text.Json;
using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.AdminArea;

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class AdmissionsController : Controller
{
    private const string EnrolledFlashKey = "EnrolledCredentialsJson";
    private readonly AppDbContext _db;
    private readonly AdmissionService _admissions;
    private readonly ReportService _reports;
    private readonly AuditService _audit;
    private readonly EmailService _email;
    private readonly SiteService _site;
    private readonly RecycleBinService _recycleBin;

    public AdmissionsController(AppDbContext db, AdmissionService admissions, ReportService reports, AuditService audit, EmailService email, SiteService site, RecycleBinService recycleBin)
    {
        _db = db;
        _admissions = admissions;
        _reports = reports;
        _audit = audit;
        _email = email;
        _site = site;
        _recycleBin = recycleBin;
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    private string CurrentUserName => User.Identity?.Name ?? "Admin";

    public async Task<IActionResult> Index([FromQuery] AdminAdmissionFilterVm filter)
    {
        filter.Page = Math.Max(1, filter.Page);
        const int pageSize = 20;
        var (items, totalFiltered) = await _admissions.QueryAsync(filter, forcedDepartmentId: null, pageSize: pageSize);
        var stats = await _admissions.GetStatsAsync(filter.DepartmentId, filter.SessionId, filter.From, filter.To);
        var recycleBinCount = await _admissions.GetRecycleBinCountAsync(null);

        var vm = new AdminAdmissionIndexVm
        {
            Stats = stats,
            Filter = filter,
            Items = items,
            TotalFiltered = totalFiltered,
            RecycleBinCount = recycleBinCount,
            Page = filter.Page,
            TotalPages = Math.Max(1, (int)Math.Ceiling(totalFiltered / (double)pageSize)),
            Departments = await _db.Departments.AsNoTracking().OrderBy(d => d.Name).ToListAsync(),
            Courses = await _db.Courses.AsNoTracking().Include(c => c.Department).OrderBy(c => c.Name).ToListAsync(),
            Sessions = await _db.AcademicSessions.AsNoTracking().OrderByDescending(s => s.IsCurrent).ThenByDescending(s => s.StartDate).ToListAsync(),
            IsHodReadOnly = false
        };
        return View("Index", vm);
    }

    public Task<IActionResult> Online([FromQuery] AdminAdmissionFilterVm filter)
    {
        filter.Category = "online";
        ViewBag.PageTitleOverride = "Online Applications";
        return Index(filter);
    }

    public Task<IActionResult> WalkIn([FromQuery] AdminAdmissionFilterVm filter)
    {
        filter.Category = "walkin";
        ViewBag.PageTitleOverride = "Walk-in Applications";
        return Index(filter);
    }

    public Task<IActionResult> RecycleBin([FromQuery] AdminAdmissionFilterVm filter)
    {
        filter.RecycleBin = true;
        ViewBag.PageTitleOverride = "Admissions Recycle Bin";
        return Index(filter);
    }

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Verification([FromQuery] AdminAdmissionFilterVm filter)
    {
        filter.Page = Math.Max(1, filter.Page);
        const int pageSize = 25;
        var (items, totalFiltered) = await _admissions.QueryAsync(filter, forcedDepartmentId: null, pageSize: pageSize);
        var stats = await _admissions.GetStatsAsync(filter.DepartmentId, filter.SessionId, filter.From, filter.To);

        // Identify CNIC duplicates across non-rejected applications
        var dupCnics = await _db.Admissions.AsNoTracking()
            .Where(a => a.NormalizedCnic != null && a.NormalizedCnic != "" && a.Status != AdmissionStatus.Rejected)
            .GroupBy(a => new { a.NormalizedCnic, a.CourseId })
            .Where(g => g.Count() > 1)
            .Select(g => g.Key.NormalizedCnic!)
            .ToListAsync();
        ViewBag.DuplicateCnics = dupCnics.ToHashSet();

        var vm = new AdminAdmissionIndexVm
        {
            Stats = stats,
            Filter = filter,
            Items = items,
            TotalFiltered = totalFiltered,
            Page = filter.Page,
            TotalPages = Math.Max(1, (int)Math.Ceiling(totalFiltered / (double)pageSize)),
            Departments = await _db.Departments.AsNoTracking().OrderBy(d => d.Name).ToListAsync(),
            Courses = await _db.Courses.AsNoTracking().Include(c => c.Department).OrderBy(c => c.Name).ToListAsync(),
            Sessions = await _db.AcademicSessions.AsNoTracking().OrderByDescending(s => s.IsCurrent).ThenByDescending(s => s.StartDate).ToListAsync(),
            IsHodReadOnly = false
        };
        return View(vm);
    }

    [Authorize(Roles = Roles.Admin), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyStatus(int id, ApplicationVerificationStatus verificationStatus, string? notes, string? returnUrl)
    {
        var res = await _admissions.VerifyApplicationStatusAsync(id, verificationStatus, notes, CurrentUserId, CurrentUserName);
        TempData[res.Ok ? "Success" : "Error"] = res.Ok ? $"Application verification updated to {verificationStatus}." : res.Error;
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Details(int id)
    {
        var app = await _admissions.GetDetailsByIdAsync(id, includeDeleted: true);
        if (app == null) return NotFound();

        var deptId = app.DepartmentId ?? app.Course?.DepartmentId ?? 0;
        var semesters = await _db.Semesters.AsNoTracking().OrderBy(s => s.Number).ToListAsync();
        var sessions = await _db.AcademicSessions.AsNoTracking().OrderByDescending(s => s.IsCurrent).ThenByDescending(s => s.StartDate).ToListAsync();
        var sections = await _db.Sections.AsNoTracking().Where(s => s.DepartmentId == deptId).OrderBy(s => s.Name).ToListAsync();

        var defaultSemId = app.SemesterId ?? semesters.FirstOrDefault(s => s.Number == 1)?.Id ?? semesters.FirstOrDefault()?.Id ?? 0;
        var defaultSesId = app.AcademicSessionId ?? sessions.FirstOrDefault(s => s.IsCurrent)?.Id ?? sessions.FirstOrDefault()?.Id ?? 0;

        var deptCourses = await _db.Courses.AsNoTracking()
            .Where(c => c.DepartmentId == deptId)
            .OrderBy(c => c.Name)
            .ToListAsync();
        var deptCourseIds = deptCourses.Select(c => c.Id).ToList();
        var defaultCourseId = app.CourseId
            ?? deptCourses.OrderByDescending(c => c.DurationYears).ThenBy(c => c.Id).FirstOrDefault()?.Id;

        var feeStructures = await _db.FeeStructures.AsNoTracking()
            .Where(fs => fs.CourseId == null
                         || (app.CourseId != null && fs.CourseId == app.CourseId)
                         || (fs.CourseId != null && deptCourseIds.Contains(fs.CourseId.Value)))
            .OrderBy(fs => fs.Name)
            .ToListAsync();

        var matchingSubjectCount = defaultCourseId.HasValue
            ? await _db.Subjects.CountAsync(s => s.CourseId == defaultCourseId.Value && (s.SemesterId == null || s.SemesterId == defaultSemId))
            : 0;

        var appCnic = app.NormalizedCnic;
        var appTrk = app.TrackingId;
        var siblingApps = await _db.Admissions.AsNoTracking()
            .Include(a => a.Department)
            .Include(a => a.Course)
            .Include(a => a.AdmissionCategory)
            .Include(a => a.Student)
            .Where(a => a.Id != app.Id &&
                ((!string.IsNullOrEmpty(appCnic) && a.NormalizedCnic == appCnic) ||
                 (!string.IsNullOrEmpty(appTrk) && a.TrackingId == appTrk)))
            .OrderBy(a => a.Id)
            .ToListAsync();

        var enrolledSibling = siblingApps.FirstOrDefault(a => a.Status == AdmissionStatus.Enrolled);

        EnrolledCredentialsFlashVm? flashCreds = null;
        if (TempData[EnrolledFlashKey] is string json && !string.IsNullOrWhiteSpace(json))
        {
            try { flashCreds = JsonSerializer.Deserialize<EnrolledCredentialsFlashVm>(json); } catch { }
        }

        var vm = new AdminAdmissionDetailsVm
        {
            Application = app,
            DepartmentCourses = deptCourses,
            Semesters = semesters,
            DepartmentSections = sections,
            Sessions = sessions,
            ApplicableFeeStructures = feeStructures,
            MatchingSubjectCount = matchingSubjectCount,
            StudentSummary = await _admissions.GetStudentSummaryAsync(app.StudentId),
            SiblingApplications = siblingApps,
            EnrolledSiblingApplication = enrolledSibling,
            EnrollForm = new AdminEnrollInputVm
            {
                AdmissionId = app.Id,
                CourseId = defaultCourseId,
                SemesterId = defaultSemId,
                SectionId = app.SectionId,
                AcademicSessionId = defaultSesId,
                AutoEnrollSubjects = true,
                FeeStructureIds = feeStructures.Select(f => f.Id).ToList(),
                AdminNotes = app.AdminNotes
            },
            IsHodReadOnly = false,
            BankDetailsEnabled = _site.Get("AdmissionBankDetailsEnabled", "true") == "true",
            JustEnrolledCredentials = flashCreds
        };
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await PopulateCreateListsAsync();
        var curSesId = await _db.AcademicSessions.Where(s => s.IsCurrent).Select(s => (int?)s.Id).FirstOrDefaultAsync();
        var openCycle = await _db.AdmissionSessionCycles.AsNoTracking().Where(c => c.Status == AdmissionSessionStatus.Open).OrderByDescending(c => c.Id).FirstOrDefaultAsync();
        var openCat = await _db.AdmissionCategories.AsNoTracking().Where(c => c.IsActive && c.Code == "OPEN").FirstOrDefaultAsync();
        return View(new PublicAdmissionInputVm
        {
            AcademicSessionId = openCycle?.AcademicSessionId ?? curSesId,
            AdmissionSessionCycleId = openCycle?.Id,
            AdmissionCategoryId = openCat?.Id
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PublicAdmissionInputVm model)
    {
        if (!ModelState.IsValid)
        {
            await PopulateCreateListsAsync();
            return View(model);
        }
        var res = await _admissions.SubmitApplicationAsync(model, CurrentUserName, Roles.Admin, CurrentUserId);
        if (!res.Ok || res.Admission == null)
        {
            ModelState.AddModelError("", res.Error ?? "Failed to create application.");
            await PopulateCreateListsAsync();
            return View(model);
        }
        TempData["Success"] = $"Application {res.Admission.ApplicationNo} created and saved to PostgreSQL.";
        return RedirectToAction(nameof(Details), new { id = res.Admission.Id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkUnderReview(int id, string? adminNotes)
    {
        var res = await _admissions.MarkUnderReviewAsync(id, adminNotes, CurrentUserId, CurrentUserName);
        TempData[res.Ok ? "Success" : "Error"] = res.Ok ? "Application marked Under Review." : res.Error;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestCorrections(int id, string correctionNotes)
    {
        var res = await _admissions.RequestCorrectionsAsync(id, correctionNotes, CurrentUserId, CurrentUserName);
        TempData[res.Ok ? "Success" : "Error"] = res.Ok ? "Correction request saved and visible on applicant status tracker." : res.Error;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id, string? adminNotes)
    {
        var res = await _admissions.ApproveOnlyAsync(id, adminNotes, CurrentUserId, CurrentUserName);
        TempData[res.Ok ? "Success" : "Error"] = res.Ok
            ? "Application marked Approved (not directly enrolled). Fee payment & bank details are shown to the applicant if enabled; enroll separately after fee verification."
            : res.Error;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Enroll(int id, AdminEnrollInputVm input)
    {
        input.AdmissionId = id;
        input.ApproveAndEnroll = false;
        var res = await _admissions.EnrollApprovedApplicationAsync(input, CurrentUserId, CurrentUserName);
        if (!res.Ok)
        {
            TempData["Error"] = res.Error ?? "Student enrollment failed.";
            return RedirectToAction(nameof(Details), new { id });
        }
        if (res.Credentials != null)
            TempData[EnrolledFlashKey] = JsonSerializer.Serialize(res.Credentials);
        TempData["Success"] = $"Student registered successfully! Registration No: {res.Credentials?.RegistrationNo}.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ApproveAndEnroll(int id)
    {
        TempData["Error"] = "Direct Approve & Enroll is disabled. Please click Approve first, then Enroll separately once fee payment is completed.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, string rejectionReason)
    {
        var res = await _admissions.RejectAsync(id, rejectionReason, CurrentUserId, CurrentUserName);
        TempData[res.Ok ? "Success" : "Error"] = res.Ok ? "Application rejected and moved to the Admissions Recycle Bin." : res.Error;
        return res.Ok ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int id, string? returnUrl = null)
    {
        var res = await _admissions.RestoreFromRecycleBinAsync(id, CurrentUserId, CurrentUserName);
        TempData[res.Ok ? "Success" : "Error"] = res.Ok ? "Application restored from Recycle Bin back to active applications." : res.Error;
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        return res.Ok ? RedirectToAction(nameof(Details), new { id }) : RedirectToAction(nameof(RecycleBin));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> PermanentDelete(int id, string? returnUrl = null)
    {
        var (ok, err) = await _recycleBin.PermanentlyDeleteAdmissionAsync(id);
        if (ok)
        {
            await _audit.LogAsync("PermanentDelete", "Admission", $"Admission #{id} permanently deleted from Recycle Bin", CurrentUserName);
            TempData["Success"] = "Application permanently deleted from PostgreSQL.";
        }
        else
        {
            TempData["Error"] = err ?? "Could not permanently delete application.";
        }
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        return RedirectToAction(nameof(RecycleBin));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> BulkRestore(int[] ids, string? returnUrl = null)
    {
        ids = (ids ?? Array.Empty<int>()).Distinct().ToArray();
        if (ids.Length == 0)
        {
            TempData["Error"] = "Select at least one application first.";
            return (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(RecycleBin));
        }
        int okCount = 0;
        var errs = new List<string>();
        foreach (var id in ids)
        {
            var res = await _admissions.RestoreFromRecycleBinAsync(id, CurrentUserId, CurrentUserName);
            if (res.Ok) okCount++; else if (!string.IsNullOrWhiteSpace(res.Error)) errs.Add(res.Error);
        }
        if (okCount > 0) TempData["Success"] = $"{okCount} application(s) restored.";
        if (errs.Count > 0) TempData["Error"] = string.Join(" ", errs.Distinct());
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        return RedirectToAction(nameof(RecycleBin));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> BulkPermanentDelete(int[] ids, string? returnUrl = null)
    {
        ids = (ids ?? Array.Empty<int>()).Distinct().ToArray();
        if (ids.Length == 0)
        {
            TempData["Error"] = "Select at least one application first.";
            return (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(RecycleBin));
        }
        int okCount = 0;
        var errs = new List<string>();
        foreach (var id in ids)
        {
            var (ok, err) = await _recycleBin.PermanentlyDeleteAdmissionAsync(id, CurrentUserName);
            if (ok) okCount++; else if (!string.IsNullOrWhiteSpace(err)) errs.Add(err);
        }
        if (okCount > 0)
        {
            await _audit.LogAsync("BulkPermanentDelete", "Admission", $"{okCount} application(s) permanently deleted from Recycle Bin", CurrentUserName);
            TempData["Success"] = $"{okCount} application(s) permanently deleted.";
        }
        if (errs.Count > 0) TempData["Error"] = string.Join(" ", errs.Distinct());
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        return RedirectToAction(nameof(RecycleBin));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditFeeStructure(int id, int admissionId, string name, decimal amount, FeeFrequency frequency, int? courseId, int? academicSessionId, string? description)
    {
        var fs = await _db.FeeStructures.FirstOrDefaultAsync(x => x.Id == id);
        if (fs == null)
        {
            TempData["Error"] = "Fee structure was not found.";
            return RedirectToAction(nameof(Details), new { id = admissionId });
        }
        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["Error"] = "Please enter a Fee Title / Structure Name.";
            return RedirectToAction(nameof(Details), new { id = admissionId });
        }
        if (amount < 0)
        {
            TempData["Error"] = "Fee amount cannot be negative.";
            return RedirectToAction(nameof(Details), new { id = admissionId });
        }
        fs.Name = name.Trim();
        fs.Amount = amount;
        fs.Frequency = frequency;
        fs.CourseId = courseId.HasValue && courseId.Value > 0 ? courseId.Value : null;
        fs.AcademicSessionId = academicSessionId.HasValue && academicSessionId.Value > 0 ? academicSessionId.Value : null;
        fs.Description = string.IsNullOrWhiteSpace(description) ? fs.Description : description.Trim();
        fs.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("EditFeeStructure", "FeeStructure", $"Fee structure #{fs.Id} '{fs.Name}' updated to PKR {fs.Amount:N0}", CurrentUserName);
        TempData["Success"] = $"Fee structure \"{fs.Name}\" (PKR {fs.Amount:N0}) updated.";
        return RedirectToAction(nameof(Details), new { id = admissionId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateFeeStructure(int admissionId, string name, decimal amount, FeeFrequency frequency, int? courseId, int? academicSessionId, string? description)
    {
        var app = await _db.Admissions.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.Id == admissionId);
        if (app == null) return NotFound();
        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["Error"] = "Please enter a Fee Title / Structure Name.";
            return RedirectToAction(nameof(Details), new { id = admissionId });
        }
        if (amount < 0)
        {
            TempData["Error"] = "Fee amount cannot be negative.";
            return RedirectToAction(nameof(Details), new { id = admissionId });
        }
        var fs = new FeeStructure
        {
            Name = name.Trim(),
            Amount = amount,
            Frequency = frequency,
            AdmissionFeeHeadType = AdmissionFeeHeadType.AdmissionFee,
            AdmissionSessionCycleId = app.AdmissionSessionCycleId,
            CourseId = courseId.HasValue && courseId.Value > 0 ? courseId.Value : null,
            AcademicSessionId = academicSessionId.HasValue && academicSessionId.Value > 0 ? academicSessionId.Value : app.AcademicSessionId,
            Description = string.IsNullOrWhiteSpace(description) ? $"Created from Admission {app.ApplicationNo}" : description.Trim()
        };
        _db.FeeStructures.Add(fs);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("CreateFeeStructure", "FeeStructure", $"Fee structure '{fs.Name}' (PKR {fs.Amount:N0}) created from Admission {app.ApplicationNo}", CurrentUserName);
        TempData["Success"] = $"Fee structure \"{fs.Name}\" (PKR {fs.Amount:N0}) created. It is now available in enrollment & applicant fee details.";
        return RedirectToAction(nameof(Details), new { id = admissionId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reopen(int id, string? adminNotes)
    {
        var res = await _admissions.MarkUnderReviewAsync(id, adminNotes ?? "Reopened by administrator.", CurrentUserId, CurrentUserName);
        TempData[res.Ok ? "Success" : "Error"] = res.Ok ? "Application reopened and moved to Under Review." : res.Error;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyDocument(int admissionId, int documentId, bool verified, string? reviewNote)
    {
        var res = await _admissions.ToggleDocumentVerifiedAsync(admissionId, documentId, verified, reviewNote, CurrentUserName);
        TempData[res.Ok ? "Success" : "Error"] = res.Ok ? (verified ? "Document verified." : "Document verification cleared.") : res.Error;
        return RedirectToAction(nameof(Details), new { id = admissionId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SendCredentialsWhatsApp(int id)
    {
        var (ok, token, expiresAt, app, err) = await _admissions.IssueCredentialShareLinkAsync(id, "WhatsApp", CurrentUserName);
        if (!ok || app == null || string.IsNullOrEmpty(token))
        {
            TempData["Error"] = err ?? "Unable to generate 10-minute WhatsApp credential link.";
            return RedirectToAction(nameof(Details), new { id });
        }
        var cleanPhone = new string((app.Phone ?? "").Where(char.IsDigit).ToArray());
        if (cleanPhone.StartsWith("03") && cleanPhone.Length == 11) cleanPhone = "92" + cleanPhone[1..];
        if (string.IsNullOrEmpty(cleanPhone))
        {
            TempData["Error"] = "Applicant does not have a valid phone number for WhatsApp.";
            return RedirectToAction(nameof(Details), new { id });
        }
        var credUrl = Url.Action("PortalCredentials", "Admissions", new { area = "", token }, Request.Scheme) ?? "";
        var msg =
            $"Congratulations {app.ApplicantName}! Your admission ({app.ApplicationNo}) at GDC Madyan Swat is enrolled.\n" +
            $"Registration No: {app.RegistrationNo}\n" +
            $"Open your Student Portal Login Credentials (VALID FOR 10 MINUTES ONLY):\n{credUrl}\n" +
            $"Note: This WhatsApp link expires in 10 minutes. You can also view credentials on the Applicant Tracker before your first login.";
        return Redirect($"https://wa.me/{cleanPhone}?text={Uri.EscapeDataString(msg)}");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SendCredentialsEmail(int id)
    {
        var (ok, token, expiresAt, app, err) = await _admissions.IssueCredentialShareLinkAsync(id, "Email", CurrentUserName);
        if (!ok || app == null || string.IsNullOrEmpty(token))
        {
            TempData["Error"] = err ?? "Unable to generate 10-minute Email credential link.";
            return RedirectToAction(nameof(Details), new { id });
        }
        if (string.IsNullOrWhiteSpace(app.Email))
        {
            TempData["Error"] = "Applicant does not have an email address on record.";
            return RedirectToAction(nameof(Details), new { id });
        }
        var credUrl = Url.Action("PortalCredentials", "Admissions", new { area = "", token }, Request.Scheme) ?? "";
        var body =
            $"Dear {app.ApplicantName},\n\n" +
            $"Congratulations! Your admission ({app.ApplicationNo}) at Government Degree College Madyan, Swat is officially enrolled.\n\n" +
            $"Registration No (Username): {app.RegistrationNo}\n" +
            $"Secure Credential Link (VALID FOR 10 MINUTES ONLY): {credUrl}\n\n" +
            $"IMPORTANT: This email credential link expires automatically in 10 minutes ({expiresAt:HH:mm} UTC) and becomes invalid once you sign in.\n" +
            $"You can also view your credentials on the Applicant Status Tracker before your first login.\n\n" +
            $"Regards,\nAdmissions Office — GDC Madyan, Swat";
        var (sent, statusMsg) = await _email.SendEmailAsync(
            app.Email,
            app.ApplicantName,
            $"Student Portal Credentials (10-Min Link) — {app.RegistrationNo}",
            body);
        TempData["Success"] = sent
            ? $"10-minute credential link emailed to {app.Email}."
            : $"10-minute credential link generated (valid until {expiresAt?.ToLocalTime():HH:mm}). {statusMsg}";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var res = await _admissions.SoftDeletePendingAsync(id, CurrentUserName);
        TempData[res.Ok ? "Success" : "Error"] = res.Ok ? "Application moved to Recycle Bin." : res.Error;
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin,HOD")]
    [HttpGet]
    public async Task<IActionResult> Document(int id, bool download = false)
    {
        var doc = await _db.AdmissionDocuments.AsNoTracking().Include(d => d.Admission).FirstOrDefaultAsync(d => d.Id == id);
        if (doc?.Admission == null) return NotFound();

        if (!User.IsInRole(Roles.Admin) && User.IsInRole(Roles.HOD))
        {
            var uid = CurrentUserId;
            var deptId = await _db.Departments.Where(d => d.HodTeacher!.UserId == uid).Select(d => d.Id).FirstOrDefaultAsync();
            if (deptId == 0)
                deptId = await _db.Teachers.Where(t => t.UserId == uid).Select(t => t.DepartmentId).FirstOrDefaultAsync();
            if (deptId == 0 || doc.Admission.DepartmentId != deptId)
                return Forbid();
        }

        var physicalPath = _admissions.ResolvePhysicalPath(doc.RelativeStoragePath);
        if (physicalPath == null || !System.IO.File.Exists(physicalPath)) return NotFound();

        await _audit.LogAsync("ViewAdmissionDocument", "AdmissionDocument", $"{doc.Admission.ApplicationNo} {doc.DocumentType} ({doc.OriginalFileName})", CurrentUserName);
        Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
        Response.Headers["Pragma"] = "no-cache";
        Response.Headers["X-Content-Type-Options"] = "nosniff";

        if (download)
            return PhysicalFile(physicalPath, doc.ContentType, doc.OriginalFileName);
        return PhysicalFile(physicalPath, doc.ContentType);
    }

    public async Task<IActionResult> ExportExcel([FromQuery] AdminAdmissionFilterVm filter)
    {
        var table = await BuildExportTableAsync(filter);
        await _audit.LogAsync("Export", "Admission", "Admissions Excel export", CurrentUserName);
        return File(_reports.ToExcel(table), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"admissions-{DateTime.Now:yyyyMMdd}.xlsx");
    }

    public async Task<IActionResult> ExportPdf([FromQuery] AdminAdmissionFilterVm filter)
    {
        var table = await BuildExportTableAsync(filter);
        await _audit.LogAsync("Export", "Admission", "Admissions PDF export", CurrentUserName);
        return File(_reports.ToPdf(table), "application/pdf", $"admissions-{DateTime.Now:yyyyMMdd}.pdf");
    }

    private async Task<ReportTable> BuildExportTableAsync(AdminAdmissionFilterVm filter)
    {
        filter.Page = 1;
        var (items, _) = await _admissions.QueryAsync(filter, forcedDepartmentId: null, pageSize: 5000);
        return new ReportTable
        {
            Title = "Admission Applications Report",
            Subtitle = filter.Status.HasValue ? $"Status: {AdmissionService.StatusLabel(filter.Status.Value)}" : "All statuses",
            Columns = new() { "Application ID", "Applicant Name", "Father Name", "CNIC", "Phone", "Department", "Program", "Session", "Prev %", "Applied On", "Status", "Reg No" },
            Rows = items.Select(a => new[]
            {
                a.ApplicationNo,
                a.ApplicantName,
                a.FatherName,
                a.Cnic ?? "-",
                a.Phone,
                a.Department?.Name ?? a.Course?.Department?.Name ?? "-",
                a.Course?.Name ?? "-",
                a.AcademicSession?.Name ?? "-",
                a.PreviousPercentage.ToString("0.00") + "%",
                a.AppliedOn.ToString("dd MMM yyyy"),
                AdmissionService.StatusLabel(a.Status),
                a.RegistrationNo ?? "-"
            }).ToList(),
            Summary = new()
            {
                ("Total records", items.Count.ToString()),
                ("Enrolled", items.Count(x => x.Status == AdmissionStatus.Enrolled).ToString()),
                ("Approved (pending enrollment)", items.Count(x => x.Status == AdmissionStatus.Approved).ToString()),
                ("New / Under Review", items.Count(x => x.Status is AdmissionStatus.Pending or AdmissionStatus.UnderReview).ToString())
            }
        };
    }

    private async Task PopulateCreateListsAsync()
    {
        ViewBag.Departments = await _db.Departments.AsNoTracking().Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync();
        ViewBag.Courses = await _db.Courses.AsNoTracking().Include(c => c.Department).Where(c => c.IsActive && !c.IsArchived).OrderBy(c => c.Department!.Name).ThenBy(c => c.Name).ToListAsync();
        ViewBag.Sessions = await _db.AcademicSessions.AsNoTracking().OrderByDescending(s => s.IsCurrent).ThenByDescending(s => s.StartDate).ToListAsync();
        ViewBag.AdmissionSessionCycles = await _db.AdmissionSessionCycles.AsNoTracking().OrderByDescending(s => s.Id).ToListAsync();
        ViewBag.AdmissionCategories = await _db.AdmissionCategories.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.DisplayOrder).ToListAsync();
    }
}
