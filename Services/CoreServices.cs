using System.Security.Claims;
using CollegeMS.Data;
using CollegeMS.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CollegeMS.Services;

public class AuditService
{
    private readonly AppDbContext _db;
    private readonly IHttpContextAccessor _http;
    public AuditService(AppDbContext db, IHttpContextAccessor http) { _db = db; _http = http; }

    public async Task LogAsync(string action, string entity, string? details = null, string? userName = null)
    {
        var ctx = _http.HttpContext;
        _db.AuditLogs.Add(new AuditLog
        {
            UserName = userName ?? ctx?.User?.Identity?.Name ?? "system",
            Action = action,
            Entity = entity,
            Details = details is { Length: > 1000 } ? details[..1000] : details,
            IpAddress = ctx?.Connection.RemoteIpAddress?.ToString()
        });
        await _db.SaveChangesAsync();
    }
}

public class FileService
{
    private readonly IWebHostEnvironment _env;
    private readonly AppDbContext _db;
    public static readonly string[] ImageExt = { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".ico", ".svg" };
    public static readonly string[] DocExt = { ".pdf", ".jpg", ".jpeg", ".png", ".doc", ".docx", ".zip" };
    public const long MaxBytes = 15 * 1024 * 1024;

    public FileService(IWebHostEnvironment env, AppDbContext db) { _env = env; _db = db; }

    /// <summary>Validates and stores an upload. Returns (url, error).</summary>
    public async Task<(string? Url, string? Error)> SaveAsync(IFormFile file, string folder, bool imagesOnly, bool recordMedia = false)
    {
        if (file.Length == 0) return (null, "Empty file.");
        if (file.Length > MaxBytes) return (null, $"File '{file.FileName}' exceeds the 15 MB limit.");
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var allowed = imagesOnly ? ImageExt : DocExt.Concat(ImageExt).ToArray();
        if (!allowed.Contains(ext)) return (null, $"File type '{ext}' is not allowed.");
        if (ext != ".svg" && ext != ".ico" && ImageExt.Contains(ext) && !await LooksLikeImage(file))
            return (null, "File content is not a valid image.");

        var dir = Path.Combine(_env.WebRootPath, "uploads", folder);
        Directory.CreateDirectory(dir);
        var name = $"{Guid.NewGuid():N}{ext}";
        await using (var fs = new FileStream(Path.Combine(dir, name), FileMode.Create))
            await file.CopyToAsync(fs);
        var url = $"/uploads/{folder}/{name}";
        if (recordMedia)
        {
            _db.MediaFiles.Add(new MediaFile { FileName = Path.GetFileName(file.FileName), Path = url, ContentType = file.ContentType, Size = file.Length });
            await _db.SaveChangesAsync();
        }
        return (url, null);
    }

    private static async Task<bool> LooksLikeImage(IFormFile f)
    {
        var buf = new byte[12];
        await using var s = f.OpenReadStream();
        var n = await s.ReadAsync(buf);
        if (n < 4) return false;
        bool jpg = buf[0] == 0xFF && buf[1] == 0xD8;
        bool png = buf[0] == 0x89 && buf[1] == 0x50 && buf[2] == 0x4E && buf[3] == 0x47;
        bool gif = buf[0] == 0x47 && buf[1] == 0x49 && buf[2] == 0x46;
        bool webp = n >= 12 && buf[0] == 0x52 && buf[1] == 0x49 && buf[8] == 0x57 && buf[9] == 0x45;
        return jpg || png || gif || webp;
    }
}

/// <summary>Cached access to dynamic website settings stored in PostgreSQL.</summary>
public class SiteService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IMemoryCache _cache;
    public SiteService(IServiceScopeFactory scopes, IMemoryCache cache) { _scopes = scopes; _cache = cache; }

    public IReadOnlyDictionary<string, string> All()
    {
        return _cache.GetOrCreate("site-settings", e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            return db.WebsiteSettings.AsNoTracking().ToDictionary(s => s.Key, s => s.Value ?? "");
        })!;
    }

    public List<WebsiteMenu> Menus()
    {
        return _cache.GetOrCreate("site-menus", e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            return db.WebsiteMenus.AsNoTracking().Where(m => m.IsActive).OrderBy(m => m.SortOrder).ThenBy(m => m.Id).ToList();
        })!;
    }

    public string Get(string key, string fallback = "") => All().TryGetValue(key, out var v) && !string.IsNullOrEmpty(v) ? v : fallback;
    public void Invalidate() { _cache.Remove("site-settings"); _cache.Remove("site-menus"); }
}

public class NumberService
{
    private readonly AppDbContext _db;
    public NumberService(AppDbContext db) { _db = db; }

    private async Task AcquireTransactionLockIfActiveAsync(long lockKey)
    {
        if (_db.Database.CurrentTransaction != null)
            await _db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({lockKey})");
    }

    public async Task<string> NextApplicationNoAsync()
    {
        var year = DateTime.Today.Year;
        for (int i = 0; i < 25; i++)
        {
            var no = $"ADM-{year}-{AdmissionIdHelper.RandomCode(8)}";
            var exists = await _db.Admissions.IgnoreQueryFilters().AnyAsync(a => a.ApplicationNo == no);
            if (!exists) return no;
        }
        return $"ADM-{year}-{AdmissionIdHelper.RandomCode(10)}";
    }

    public async Task<string> NextRegistrationNoAsync()
    {
        await AcquireTransactionLockIfActiveAsync(72001);
        var prefix = $"GDCM-{DateTime.Today.Year}-";
        var last = await _db.Students.IgnoreQueryFilters().Where(s => s.RegistrationNo!.StartsWith(prefix))
            .Select(s => s.RegistrationNo!).ToListAsync();
        var max = last.Select(x => int.TryParse(x[prefix.Length..], out var n) ? n : 0).DefaultIfEmpty(0).Max();
        return prefix + (max + 1).ToString("0000");
    }

    public async Task<string> NextTeacherCodeAsync()
    {
        await AcquireTransactionLockIfActiveAsync(72004);
        const string prefix = "TCH-";
        var last = await _db.Teachers.IgnoreQueryFilters()
            .Where(t => t.TeacherCode != null && t.TeacherCode.StartsWith(prefix))
            .Select(t => t.TeacherCode!)
            .ToListAsync();
        var max = last.Select(x => int.TryParse(x[prefix.Length..], out var n) ? n : 0).DefaultIfEmpty(0).Max();
        var code = prefix + (max + 1).ToString("0000");
        while (await _db.Teachers.IgnoreQueryFilters().AnyAsync(t => t.TeacherCode == code))
            code = prefix + (++max + 1).ToString("0000");
        return code;
    }

    public async Task<string> NextInvoiceNoAsync()
    {
        await AcquireTransactionLockIfActiveAsync(72003);
        var n = await _db.StudentFees.IgnoreQueryFilters().CountAsync() + 1;
        var no = $"INV-{DateTime.Today:yyyyMM}-{n:00000}";
        while (await _db.StudentFees.IgnoreQueryFilters().AnyAsync(f => f.InvoiceNo == no)) no = $"INV-{DateTime.Today:yyyyMM}-{++n:00000}";
        return no;
    }

    public async Task<string> NextReceiptNoAsync()
    {
        var n = await _db.Payments.IgnoreQueryFilters().CountAsync() + 1;
        var no = $"RCP-{DateTime.Today:yyyyMM}-{n:00000}";
        while (await _db.Payments.IgnoreQueryFilters().AnyAsync(f => f.ReceiptNo == no)) no = $"RCP-{DateTime.Today:yyyyMM}-{++n:00000}";
        return no;
    }
}

public static class GradeHelper
{
    public static string Grade(decimal pct) => pct switch
    {
        >= 85 => "A+", >= 80 => "A", >= 75 => "B+", >= 70 => "B", >= 65 => "C+", >= 60 => "C", >= 55 => "D+", >= 50 => "D", _ => "F"
    };

    /// <summary>HEC Pakistan 4.00 GPA scale from percentage.</summary>
    public static decimal GradePoint(decimal pct) => pct switch
    {
        >= 85 => 4.00m,
        >= 80 => 3.70m,
        >= 75 => 3.30m,
        >= 70 => 3.00m,
        >= 65 => 2.70m,
        >= 60 => 2.30m,
        >= 55 => 2.00m,
        >= 50 => 1.70m,
        >= 40 => 1.00m,
        _ => 0.00m
    };

    public const decimal PassPercentage = 40;
}

public static class MoneyFormatter
{
    public static string Compact(decimal amount, string prefix = "Rs ")
    {
        var abs = Math.Abs(amount);
        var sign = amount < 0 ? "-" : "";
        if (abs >= 1_000_000_000m)
            return $"{prefix}{sign}{TrimTrailingZeros(abs / 1_000_000_000m)}B";
        if (abs >= 1_000_000m)
            return $"{prefix}{sign}{TrimTrailingZeros(abs / 1_000_000m)}M";
        if (abs >= 1_000m)
            return $"{prefix}{sign}{TrimTrailingZeros(abs / 1_000m)}K";
        return $"{prefix}{amount:N0}";
    }

    public static string Exact(decimal amount, string prefix = "Rs ") => $"{prefix}{amount:N0}";

    private static string TrimTrailingZeros(decimal val)
    {
        var rounded = Math.Round(val, val >= 100m ? 0 : val >= 10m ? 1 : 2);
        return rounded.ToString("0.##");
    }
}

/// <summary>Resolves the Teacher / Student record that belongs to the logged-in user.</summary>
public class CurrentPerson
{
    private readonly AppDbContext _db;
    private readonly IHttpContextAccessor _http;
    public CurrentPerson(AppDbContext db, IHttpContextAccessor http) { _db = db; _http = http; }
    public string? UserId => _http.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
    public Task<Teacher?> TeacherAsync() => _db.Teachers.Include(t => t.Department).FirstOrDefaultAsync(t => t.UserId == UserId);
    public async Task<Student?> StudentAsync()
    {
        var uid = UserId;
        if (!string.IsNullOrEmpty(uid))
        {
            var s = await _db.Students.Include(s => s.Department).Include(s => s.Course).Include(s => s.Semester).Include(s => s.Section).FirstOrDefaultAsync(s => s.UserId == uid);
            if (s != null) return s;
        }

        var uname = _http.HttpContext?.User.Identity?.Name;
        if (!string.IsNullOrEmpty(uname))
        {
            var s = await _db.Students.Include(s => s.Department).Include(s => s.Course).Include(s => s.Semester).Include(s => s.Section)
                .FirstOrDefaultAsync(s => s.RegistrationNo == uname || s.RollNo == uname);
            if (s != null)
            {
                if (!string.IsNullOrEmpty(uid) && s.UserId != uid)
                {
                    s.UserId = uid;
                    await _db.SaveChangesAsync();
                }
                return s;
            }
        }
        return null;
    }
}

public class AccountProvisioner
{
    private readonly UserManager<ApplicationUser> _um;
    public AccountProvisioner(UserManager<ApplicationUser> um) { _um = um; }
    public const string DefaultPassword = "College@123";

    public async Task<(ApplicationUser? User, string? Error)> CreateAsync(string userName, string email, string fullName, string role, string? password = null)
    {
        var existing = await _um.FindByNameAsync(userName);
        if (existing != null) return (existing, null);
        var user = new ApplicationUser { UserName = userName, Email = string.IsNullOrWhiteSpace(email) ? $"{userName.ToLower()}@gdcmadyan.edu.pk" : email, FullName = fullName, EmailConfirmed = true };
        var r = await _um.CreateAsync(user, password ?? DefaultPassword);
        if (!r.Succeeded) return (null, string.Join("; ", r.Errors.Select(e => e.Description)));
        await _um.AddToRoleAsync(user, role);
        return (user, null);
    }
}

public static class NotificationCategoryHelper
{
    public static readonly (string Key, string Label, string Icon, string BadgeClass)[] Categories =
    {
        ("All", "All Notifications", "bi-bell-fill", "text-bg-dark"),
        ("Admissions", "Admissions", "bi-person-plus-fill", "text-bg-primary"),
        ("Contact", "Contact Messages", "bi-envelope-paper-fill", "text-bg-info"),
        ("Exams", "Exams & Results", "bi-award-fill", "text-bg-success"),
        ("Attendance", "Attendance & Alerts", "bi-calendar-check-fill", "text-bg-danger"),
        ("Timetable", "Timetable & Classes", "bi-clock-fill", "text-bg-warning"),
        ("Fees", "Fees & Finance", "bi-cash-coin", "text-bg-secondary"),
        ("Notices", "Notices & General", "bi-megaphone-fill", "text-bg-primary")
    };

    public static string InferCategory(Notification n)
    {
        if (!string.IsNullOrWhiteSpace(n.Category))
            return n.Category;
        var t = (n.Title + " " + n.Url).ToLowerInvariant();
        if (t.Contains("contact message") || t.Contains("/contactmessages") || t.Contains("/admin/notifications"))
            return "Contact";
        if (t.Contains("admission") || t.Contains("application") || t.Contains("welcome to") || t.Contains("/admissions"))
            return "Admissions";
        if (t.Contains("exam") || t.Contains("result") || t.Contains("mark") || t.Contains("paper"))
            return "Exams";
        if (t.Contains("struck off") || t.Contains("re-admit") || t.Contains("absent") || t.Contains("cancelled") || t.Contains("attendance"))
            return "Attendance";
        if (t.Contains("timetable") || t.Contains("subject assigned") || t.Contains("period"))
            return "Timetable";
        if (t.Contains("fee") || t.Contains("invoice") || t.Contains("payment") || t.Contains("scholarship"))
            return "Fees";
        return "Notices";
    }

    public static (string Label, string Icon, string BadgeClass) Meta(string cat)
    {
        var hit = Categories.FirstOrDefault(c => string.Equals(c.Key, cat, StringComparison.OrdinalIgnoreCase));
        return string.IsNullOrEmpty(hit.Key)
            ? ("Notices & General", "bi-megaphone-fill", "text-bg-primary")
            : (hit.Label, hit.Icon, hit.BadgeClass);
    }
}

public class EmailService
{
    private readonly SiteService _site;
    private readonly AuditService _audit;
    public EmailService(SiteService site, AuditService audit) { _site = site; _audit = audit; }

    public async Task<(bool SentViaSmtp, string StatusMessage)> SendEmailAsync(string toEmail, string toName, string subject, string bodyText)
    {
        var host = _site.Get("SmtpHost", "").Trim();
        var portStr = _site.Get("SmtpPort", "587").Trim();
        var user = _site.Get("SmtpUser", "").Trim();
        var pass = _site.Get("SmtpPassword", "").Trim();
        var fromEmail = _site.Get("SmtpFromEmail", _site.Get("Email", "info@gdcmadyan.edu.pk")).Trim();
        var collegeName = _site.Get("CollegeName", "Government Degree College Madyan, Swat");

        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(pass))
        {
            await _audit.LogAsync("EmailQueued", "Email", $"To: {toEmail} | Subject: {subject}");
            return (false, $"Reply saved & logged for {toEmail}. (Configure SMTP in System Settings for automatic background delivery, or click 'Open in Mail App' to send via your email client.)");
        }

        try
        {
            int port = int.TryParse(portStr, out var p) ? p : 587;
            using var client = new System.Net.Mail.SmtpClient(host, port)
            {
                EnableSsl = true,
                Credentials = new System.Net.NetworkCredential(user, pass),
                Timeout = 12000
            };
            using var mail = new System.Net.Mail.MailMessage
            {
                From = new System.Net.Mail.MailAddress(string.IsNullOrWhiteSpace(fromEmail) ? user : fromEmail, collegeName),
                Subject = subject,
                Body = bodyText,
                IsBodyHtml = false
            };
            mail.To.Add(new System.Net.Mail.MailAddress(toEmail, toName));
            await client.SendMailAsync(mail);
            await _audit.LogAsync("EmailSent", "Email", $"Sent SMTP email to {toEmail} | Subject: {subject}");
            return (true, $"Email successfully sent to {toEmail} via SMTP ({host}).");
        }
        catch (Exception ex)
        {
            await _audit.LogAsync("EmailError", "Email", $"SMTP failed for {toEmail}: {ex.Message}");
            return (false, $"Reply saved in database, but SMTP server returned: {ex.Message}");
        }
    }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_site.Get("SmtpHost", "").Trim())
        && !string.IsNullOrWhiteSpace(_site.Get("SmtpUser", "").Trim())
        && !string.IsNullOrWhiteSpace(_site.Get("SmtpPassword", "").Trim());
}

public class WhatsAppService
{
    private readonly SiteService _site;
    private readonly AuditService _audit;
    public WhatsAppService(SiteService site, AuditService audit) { _site = site; _audit = audit; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_site.Get("WhatsAppApiUrl", "").Trim())
        && !string.IsNullOrWhiteSpace(_site.Get("WhatsAppAccessToken", "").Trim());

    public static string NormalizeE164(string? rawPhone)
    {
        var digits = new string((rawPhone ?? "").Where(char.IsDigit).ToArray());
        if (digits.StartsWith("00") && digits.Length > 4) digits = digits[2..];
        if (digits.StartsWith("03") && digits.Length == 11) digits = "92" + digits[1..];
        return digits;
    }

    public async Task<(bool SentViaApi, string StatusMessage)> SendOtpAsync(string toPhone, string toName, string otp)
    {
        var apiUrl = _site.Get("WhatsAppApiUrl", "").Trim();
        var token = _site.Get("WhatsAppAccessToken", "").Trim();
        var phoneId = _site.Get("WhatsAppPhoneNumberId", "").Trim();
        var collegeName = _site.Get("CollegeName", "Government Degree College Madyan, Swat");
        var e164 = NormalizeE164(toPhone);

        if (string.IsNullOrWhiteSpace(e164))
            return (false, "No valid WhatsApp/Phone number is registered on this account.");

        if (string.IsNullOrWhiteSpace(apiUrl) || string.IsNullOrWhiteSpace(token))
        {
            await _audit.LogAsync("WhatsAppNotConfigured", "WhatsApp", $"OTP requested for +{e164}, but WhatsApp API credentials are not configured.");
            return (false, "WhatsApp Business API is not configured. Required credentials in Admin > System Settings: WhatsAppApiUrl (e.g. https://graph.facebook.com/v20.0/{PHONE_NUMBER_ID}/messages), WhatsAppPhoneNumberId, and WhatsAppAccessToken.");
        }

        try
        {
            var resolvedUrl = !string.IsNullOrWhiteSpace(phoneId)
                ? apiUrl.Replace("{PHONE_NUMBER_ID}", phoneId, StringComparison.OrdinalIgnoreCase)
                : apiUrl;
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
            http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            var payload = new
            {
                messaging_product = "whatsapp",
                to = e164,
                type = "text",
                text = new
                {
                    body = $"*{collegeName}*\n\nDear {toName}, your 6-digit Password Reset OTP is: *{otp}*\n\nThis code is valid for 10 minutes. Do not share this code with anyone."
                }
            };
            var json = System.Text.Json.JsonSerializer.Serialize(payload);
            using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
            var res = await http.PostAsync(resolvedUrl, content);
            if (res.IsSuccessStatusCode)
            {
                await _audit.LogAsync("WhatsAppSent", "WhatsApp", $"Sent WhatsApp OTP to +{e164}");
                return (true, $"A 6-digit OTP has been sent to your registered WhatsApp number (+{e164}).");
            }
            var body = await res.Content.ReadAsStringAsync();
            await _audit.LogAsync("WhatsAppError", "WhatsApp", $"API returned {(int)res.StatusCode} for +{e164}");
            return (false, $"WhatsApp API returned HTTP {(int)res.StatusCode}. Verify WhatsAppApiUrl, WhatsAppPhoneNumberId, and WhatsAppAccessToken in System Settings.");
        }
        catch (Exception ex)
        {
            await _audit.LogAsync("WhatsAppError", "WhatsApp", $"WhatsApp API error for +{e164}: {ex.Message}");
            return (false, $"WhatsApp API request failed: {ex.Message}");
        }
    }

    public async Task<(bool SentViaApi, string StatusMessage)> SendTextMessageAsync(string toPhone, string messageBody)
    {
        var apiUrl = _site.Get("WhatsAppApiUrl", "").Trim();
        var token = _site.Get("WhatsAppAccessToken", "").Trim();
        var phoneId = _site.Get("WhatsAppPhoneNumberId", "").Trim();
        var e164 = NormalizeE164(toPhone);

        if (string.IsNullOrWhiteSpace(e164))
            return (false, "No valid WhatsApp/Phone number is registered on this record.");

        if (string.IsNullOrWhiteSpace(apiUrl) || string.IsNullOrWhiteSpace(token))
        {
            await _audit.LogAsync("WhatsAppNotConfigured", "WhatsApp", $"Message queued for +{e164}, WhatsApp API credentials are not configured.");
            return (false, "WhatsApp Business API is not configured in System Settings.");
        }

        try
        {
            var resolvedUrl = !string.IsNullOrWhiteSpace(phoneId)
                ? apiUrl.Replace("{PHONE_NUMBER_ID}", phoneId, StringComparison.OrdinalIgnoreCase)
                : apiUrl;
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
            http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            var payload = new
            {
                messaging_product = "whatsapp",
                to = e164,
                type = "text",
                text = new { body = messageBody }
            };
            var json = System.Text.Json.JsonSerializer.Serialize(payload);
            using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
            var res = await http.PostAsync(resolvedUrl, content);
            if (res.IsSuccessStatusCode)
            {
                await _audit.LogAsync("WhatsAppSent", "WhatsApp", $"Sent WhatsApp message to +{e164}");
                return (true, $"Delivered via WhatsApp API to +{e164}.");
            }
            await _audit.LogAsync("WhatsAppError", "WhatsApp", $"API returned {(int)res.StatusCode} for +{e164}");
            return (false, $"WhatsApp API returned HTTP {(int)res.StatusCode}.");
        }
        catch (Exception ex)
        {
            await _audit.LogAsync("WhatsAppError", "WhatsApp", $"WhatsApp API error for +{e164}: {ex.Message}");
            return (false, $"WhatsApp API request failed: {ex.Message}");
        }
    }
}
