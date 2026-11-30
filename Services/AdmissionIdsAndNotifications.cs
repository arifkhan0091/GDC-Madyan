using System.Security.Cryptography;
using CollegeMS.Data;
using CollegeMS.Models;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Services;

public class AdmissionIdHelper
{
    private const string Alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
    private readonly AppDbContext _db;

    public AdmissionIdHelper(AppDbContext db) => _db = db;

    public static string RandomCode(int length)
    {
        Span<char> buf = stackalloc char[length];
        Span<byte> rnd = stackalloc byte[length];
        RandomNumberGenerator.Fill(rnd);
        for (int i = 0; i < length; i++)
            buf[i] = Alphabet[rnd[i] % Alphabet.Length];
        return new string(buf);
    }

    public async Task<string> GenerateTrackingIdAsync()
    {
        for (int i = 0; i < 20; i++)
        {
            var id = $"TRK-{RandomCode(4)}-{RandomCode(4)}-{RandomCode(2)}";
            var exists = await _db.AdmissionApplicantProfiles.IgnoreQueryFilters().AnyAsync(p => p.TrackingId == id)
                      || await _db.Admissions.IgnoreQueryFilters().AnyAsync(a => a.TrackingId == id);
            if (!exists) return id;
        }
        return $"TRK-{RandomCode(5)}-{RandomCode(5)}";
    }

    public async Task<string> GenerateApplicationNoAsync()
    {
        var year = DateTime.Today.Year;
        for (int i = 0; i < 25; i++)
        {
            var no = $"ADM-{year}-{RandomCode(8)}";
            var exists = await _db.Admissions.IgnoreQueryFilters().AnyAsync(a => a.ApplicationNo == no);
            if (!exists) return no;
        }
        return $"ADM-{year}-{RandomCode(10)}";
    }

    public async Task<string> GenerateStudentUniqueIdAsync()
    {
        for (int i = 0; i < 20; i++)
        {
            var id = $"STU-{RandomCode(4)}-{RandomCode(4)}";
            var exists = await _db.Students.IgnoreQueryFilters().AnyAsync(s => s.StudentUniqueId == id);
            if (!exists) return id;
        }
        return $"STU-{RandomCode(5)}-{RandomCode(4)}";
    }

    public async Task<string> GenerateOfferCodeAsync()
    {
        for (int i = 0; i < 20; i++)
        {
            var code = $"OFR-{RandomCode(4)}-{RandomCode(4)}";
            var exists = await _db.AdmissionOffers.IgnoreQueryFilters().AnyAsync(o => o.OfferCode == code);
            if (!exists) return code;
        }
        return $"OFR-{RandomCode(5)}-{RandomCode(4)}";
    }

    public static string MaskCnic(string? cnic)
    {
        if (string.IsNullOrWhiteSpace(cnic)) return "N/A";
        var digits = new string(cnic.Where(char.IsDigit).ToArray());
        if (digits.Length < 4) return "***";
        return $"*****-*******-{digits[^1]}";
    }

    public static string MaskPhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return "N/A";
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        if (digits.Length < 4) return "***";
        return $"***-*****{digits[^3..]}";
    }
}

public class AdmissionNotificationService
{
    private readonly AppDbContext _db;
    private readonly EmailService _email;
    private readonly WhatsAppService _wa;
    private readonly SiteService _site;

    public AdmissionNotificationService(AppDbContext db, EmailService email, WhatsAppService wa, SiteService site)
    {
        _db = db;
        _email = email;
        _wa = wa;
        _site = site;
    }

    public bool IsEmailEnabled => !string.Equals(_site.Get("AdmissionEmailNotificationsEnabled", "true"), "false", StringComparison.OrdinalIgnoreCase);
    public bool IsWhatsAppEnabled => !string.Equals(_site.Get("AdmissionWhatsAppNotificationsEnabled", "true"), "false", StringComparison.OrdinalIgnoreCase);

    // Strictly allowed email events per college policy: only major decision/enrollment milestones send outgoing emails
    private static readonly HashSet<string> AllowedEmailEvents = new(StringComparer.OrdinalIgnoreCase)
    {
        "AdmissionApproved",
        "ApplicationApproved",
        "ApplicationRejected",
        "AdmissionRejected",
        "EnrollmentConfirmed",
        "EnrollmentRejected",
        "EnrollmentDeclined"
    };

    public async Task DispatchAsync(
        string eventType,
        Admission admission,
        string subject,
        string emailBody,
        string whatsAppBody,
        int? meritListRoundId = null)
    {
        var recipientEmail = admission.Email?.Trim();
        var recipientPhone = !string.IsNullOrWhiteSpace(admission.Phone) ? admission.Phone.Trim() : admission.GuardianPhone?.Trim();

        var isEmailEligible = AllowedEmailEvents.Contains(eventType);

        if (!string.IsNullOrWhiteSpace(recipientEmail))
        {
            var log = new AdmissionNotificationLog
            {
                AdmissionId = admission.Id,
                MeritListRoundId = meritListRoundId,
                TrackingId = admission.TrackingId,
                ApplicationNo = admission.ApplicationNo,
                NotificationType = eventType,
                Channel = NotificationChannel.Email,
                Recipient = recipientEmail,
                Subject = subject,
                Message = emailBody,
                DeliveryStatus = !isEmailEligible 
                    ? NotificationDeliveryStatus.Disabled 
                    : (IsEmailEnabled ? NotificationDeliveryStatus.Pending : NotificationDeliveryStatus.Disabled),
                FailureReason = !isEmailEligible 
                    ? "Routine milestone recorded for internal tracking and timeline. Outgoing email not required." 
                    : (IsEmailEnabled ? null : "Disabled in Admission Notification Settings."),
                LastTriedAt = DateTime.UtcNow
            };
            if (isEmailEligible && IsEmailEnabled)
            {
                var (sent, msg) = await _email.SendEmailAsync(recipientEmail, admission.ApplicantName, subject, emailBody);
                log.DeliveryStatus = sent ? NotificationDeliveryStatus.Sent : NotificationDeliveryStatus.Failed;
                log.FailureReason = sent ? null : msg;
                if (sent) log.SentAt = DateTime.UtcNow;
            }
            _db.NotificationLogs.Add(log);
        }

        if (!string.IsNullOrWhiteSpace(recipientPhone))
        {
            var log = new AdmissionNotificationLog
            {
                AdmissionId = admission.Id,
                MeritListRoundId = meritListRoundId,
                TrackingId = admission.TrackingId,
                ApplicationNo = admission.ApplicationNo,
                NotificationType = eventType,
                Channel = NotificationChannel.WhatsApp,
                Recipient = recipientPhone,
                Subject = subject,
                Message = whatsAppBody,
                DeliveryStatus = IsWhatsAppEnabled ? NotificationDeliveryStatus.Pending : NotificationDeliveryStatus.Disabled,
                FailureReason = IsWhatsAppEnabled ? null : "Disabled in Admission Notification Settings.",
                LastTriedAt = DateTime.UtcNow
            };
            if (IsWhatsAppEnabled)
            {
                var (sent, msg) = await _wa.SendTextMessageAsync(recipientPhone, whatsAppBody);
                log.DeliveryStatus = sent ? NotificationDeliveryStatus.Sent : NotificationDeliveryStatus.Failed;
                log.FailureReason = sent ? null : msg;
                if (sent) log.SentAt = DateTime.UtcNow;
            }
            _db.NotificationLogs.Add(log);
        }

        await _db.SaveChangesAsync();
    }

    public async Task<(bool Ok, string Message)> RetryAsync(int logId)
    {
        var log = await _db.NotificationLogs.Include(l => l.Admission).FirstOrDefaultAsync(x => x.Id == logId);
        if (log == null) return (false, "Notification log entry not found.");

        log.RetryCount++;
        log.LastTriedAt = DateTime.UtcNow;
        var recipientName = log.Admission?.ApplicantName ?? log.Recipient;

        if (log.Channel == NotificationChannel.Email)
        {
            if (!AllowedEmailEvents.Contains(log.NotificationType))
            {
                return (false, $"Email dispatch is restricted for routine lifecycle event '{log.NotificationType}'.");
            }
            if (!IsEmailEnabled)
            {
                log.DeliveryStatus = NotificationDeliveryStatus.Disabled;
                log.FailureReason = "Email notifications are currently disabled in Admission Settings.";
                await _db.SaveChangesAsync();
                return (false, log.FailureReason);
            }
            var (sent, msg) = await _email.SendEmailAsync(log.Recipient, recipientName, log.Subject ?? "Admission Update", log.Message);
            log.DeliveryStatus = sent ? NotificationDeliveryStatus.Sent : NotificationDeliveryStatus.Failed;
            log.FailureReason = sent ? null : msg;
            if (sent) log.SentAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return (sent, msg);
        }
        else
        {
            if (!IsWhatsAppEnabled)
            {
                log.DeliveryStatus = NotificationDeliveryStatus.Disabled;
                log.FailureReason = "WhatsApp notifications are currently disabled in Admission Settings.";
                await _db.SaveChangesAsync();
                return (false, log.FailureReason);
            }
            var (sent, msg) = await _wa.SendTextMessageAsync(log.Recipient, log.Message);
            log.DeliveryStatus = sent ? NotificationDeliveryStatus.Sent : NotificationDeliveryStatus.Failed;
            log.FailureReason = sent ? null : msg;
            if (sent) log.SentAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return (sent, msg);
        }
    }
}
