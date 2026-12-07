using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.AdminArea;

[Area("Admin"), Authorize(Roles = Roles.Admin)]
public class AdmissionSettingsController : Controller
{
    private readonly AppDbContext _db;
    private readonly SiteService _site;
    private readonly EmailService _email;
    private readonly WhatsAppService _wa;

    public AdmissionSettingsController(AppDbContext db, SiteService site, EmailService email, WhatsAppService wa)
    {
        _db = db;
        _site = site;
        _email = email;
        _wa = wa;
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.EmailNotificationsEnabled = !string.Equals(_site.Get("AdmissionEmailNotificationsEnabled", "true"), "false", StringComparison.OrdinalIgnoreCase);
        ViewBag.WhatsAppNotificationsEnabled = !string.Equals(_site.Get("AdmissionWhatsAppNotificationsEnabled", "true"), "false", StringComparison.OrdinalIgnoreCase);
        ViewBag.AdmissionsOpen = string.Equals(_site.Get("AdmissionsOpen", "true"), "true", StringComparison.OrdinalIgnoreCase);
        ViewBag.Announcement = _site.Get("AdmissionAnnouncementText", "Admissions Open 2026-2028");
        ViewBag.DefaultSeats = _site.Get("AdmissionDefaultTotalSeats", "30");
        ViewBag.AppFeeAmount = _site.Get("AdmissionApplicationFeeAmount", "500");
        ViewBag.ShowSessionSuffixOnBanner = string.Equals(_site.Get("ShowSessionSuffixOnBanner", "false"), "true", StringComparison.OrdinalIgnoreCase);
        ViewBag.ShowStatStudents = !string.Equals(_site.Get("ShowStatStudents", "true"), "false", StringComparison.OrdinalIgnoreCase);
        ViewBag.ShowStatTeachers = !string.Equals(_site.Get("ShowStatTeachers", "true"), "false", StringComparison.OrdinalIgnoreCase);
        ViewBag.ShowStatDepartments = !string.Equals(_site.Get("ShowStatDepartments", "true"), "false", StringComparison.OrdinalIgnoreCase);
        ViewBag.ShowStatPrograms = !string.Equals(_site.Get("ShowStatPrograms", "true"), "false", StringComparison.OrdinalIgnoreCase);
        ViewBag.AcademicCatalogBadge = _site.Get("AcademicCatalogBadge", "Live Academic Catalog");
        ViewBag.AcademicCatalogTitle = _site.Get("AcademicCatalogTitle", "Our Academic Programs");
        ViewBag.BankDetailsEnabled = !string.Equals(_site.Get("AdmissionBankDetailsEnabled", "true"), "false", StringComparison.OrdinalIgnoreCase);
        ViewBag.BankName = _site.Get("AdmissionBankName", "Bank of Khyber / National Bank of Pakistan");
        ViewBag.BankAccountTitle = _site.Get("AdmissionBankAccountTitle", "Principal Govt Degree College Madyan");
        ViewBag.BankAccountNumber = _site.Get("AdmissionBankAccountNumber", "0123-4567890-1");
        ViewBag.BankIban = _site.Get("AdmissionBankIban", "");
        ViewBag.BankBranch = _site.Get("AdmissionBankBranch", "Madyan Branch, Swat");
        ViewBag.PaymentInstructions = _site.Get("AdmissionPaymentInstructions", "Deposit the admission fee using the bank details above, write your Application ID & CNIC on the deposit slip, and present the paid challan at the Admission Office for final enrollment.");
        ViewBag.SmtpReady = _email.IsConfigured;
        ViewBag.WhatsAppReady = _wa.IsConfigured;

        ViewBag.AcademicSessions = await _db.AcademicSessions.AsNoTracking().Where(s => s.IsActive && !s.IsDeleted).OrderByDescending(s => s.StartDate).ToListAsync();
        ViewBag.CurrentSessionId = await _db.AcademicSessions.Where(s => s.IsCurrent && !s.IsDeleted).Select(s => (int?)s.Id).FirstOrDefaultAsync();

        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(
        bool emailNotificationsEnabled,
        bool whatsAppNotificationsEnabled,
        bool admissionsOpen,
        string announcement,
        int defaultSeats,
        decimal appFeeAmount,
        int? currentAcademicSessionId = null,
        string? newAcademicSessionName = null,
        bool showSessionSuffixOnBanner = false,
        bool showStatStudents = true,
        bool showStatTeachers = true,
        bool showStatDepartments = true,
        bool showStatPrograms = true,
        string? academicCatalogBadge = "Live Academic Catalog",
        string? academicCatalogTitle = "Our Academic Programs",
        bool bankDetailsEnabled = true,
        string? bankName = null,
        string? bankAccountTitle = null,
        string? bankAccountNumber = null,
        string? bankIban = null,
        string? bankBranch = null,
        string? paymentInstructions = null)
    {
        async Task Upsert(string group, string key, string value)
        {
            var s = await _db.WebsiteSettings.FirstOrDefaultAsync(x => x.Key == key);
            if (s == null)
            {
                _db.WebsiteSettings.Add(new WebsiteSetting { Group = group, Key = key, Value = value });
            }
            else
            {
                s.Value = value;
                s.UpdatedAt = DateTime.UtcNow;
            }
        }

        if (!string.IsNullOrWhiteSpace(newAcademicSessionName))
        {
            var trimmedName = newAcademicSessionName.Trim();
            var ses = await _db.AcademicSessions.FirstOrDefaultAsync(s => s.Name == trimmedName);
            if (ses == null)
            {
                ses = new AcademicSession
                {
                    Name = trimmedName,
                    StartDate = new DateOnly(DateTime.Today.Year, 9, 1),
                    EndDate = new DateOnly(DateTime.Today.Year + 2, 6, 30),
                    IsActive = true,
                    IsCurrent = true,
                    CreatedAt = DateTime.UtcNow,
                    IsDeleted = false
                };
                _db.AcademicSessions.Add(ses);
                await _db.SaveChangesAsync();
            }
            currentAcademicSessionId = ses.Id;
        }

        if (currentAcademicSessionId.HasValue && currentAcademicSessionId.Value > 0)
        {
            var allSessions = await _db.AcademicSessions.ToListAsync();
            foreach (var s in allSessions)
            {
                if (s.Id == currentAcademicSessionId.Value)
                {
                    s.IsCurrent = true;
                    s.IsActive = true;
                    s.UpdatedAt = DateTime.UtcNow;
                }
                else if (s.IsCurrent)
                {
                    s.IsCurrent = false;
                    s.UpdatedAt = DateTime.UtcNow;
                }
            }
        }

        await Upsert("Admissions", "AdmissionEmailNotificationsEnabled", emailNotificationsEnabled ? "true" : "false");
        await Upsert("Admissions", "AdmissionWhatsAppNotificationsEnabled", whatsAppNotificationsEnabled ? "true" : "false");
        await Upsert("PublicAdmissions", "AdmissionsOpen", admissionsOpen ? "true" : "false");
        await Upsert("PublicAdmissions", "AdmissionAnnouncementText", announcement?.Trim() ?? "Admissions Open 2026-2028");
        await Upsert("Admissions", "AdmissionDefaultTotalSeats", Math.Max(1, defaultSeats).ToString());
        await Upsert("Admissions", "AdmissionApplicationFeeAmount", Math.Max(0, appFeeAmount).ToString("0"));
        await Upsert("PublicAdmissions", "ShowSessionSuffixOnBanner", showSessionSuffixOnBanner ? "true" : "false");
        await Upsert("PublicAdmissions", "ShowStatStudents", showStatStudents ? "true" : "false");
        await Upsert("PublicAdmissions", "ShowStatTeachers", showStatTeachers ? "true" : "false");
        await Upsert("PublicAdmissions", "ShowStatDepartments", showStatDepartments ? "true" : "false");
        await Upsert("PublicAdmissions", "ShowStatPrograms", showStatPrograms ? "true" : "false");
        await Upsert("PublicAdmissions", "AcademicCatalogBadge", academicCatalogBadge?.Trim() ?? "Live Academic Catalog");
        await Upsert("PublicAdmissions", "AcademicCatalogTitle", academicCatalogTitle?.Trim() ?? "Our Academic Programs");
        await Upsert("Admissions", "AdmissionBankDetailsEnabled", bankDetailsEnabled ? "true" : "false");
        await Upsert("Admissions", "AdmissionBankName", bankName?.Trim() ?? "");
        await Upsert("Admissions", "AdmissionBankAccountTitle", bankAccountTitle?.Trim() ?? "");
        await Upsert("Admissions", "AdmissionBankAccountNumber", bankAccountNumber?.Trim() ?? "");
        await Upsert("Admissions", "AdmissionBankIban", bankIban?.Trim() ?? "");
        await Upsert("Admissions", "AdmissionBankBranch", bankBranch?.Trim() ?? "");
        await Upsert("Admissions", "AdmissionPaymentInstructions", paymentInstructions?.Trim() ?? "");

        _db.AdmissionAuditLogs.Add(new AdmissionAuditLog
        {
            EntityType = "AdmissionSettings",
            Action = "SettingsUpdated",
            UpdatedValue = $"EmailNotif={emailNotificationsEnabled}, WhatsAppNotif={whatsAppNotificationsEnabled}, PublicOpen={admissionsOpen}, DefaultSeats={defaultSeats}, CurrentSessionId={currentAcademicSessionId}, ShowSessionSuffix={showSessionSuffixOnBanner}",
            PerformedByName = User.Identity?.Name ?? "Admin"
        });
        await _db.SaveChangesAsync();
        _site.Invalidate();

        TempData["Success"] = "Admission module settings & active academic session saved successfully.";
        return RedirectToAction(nameof(Index));
    }
}
