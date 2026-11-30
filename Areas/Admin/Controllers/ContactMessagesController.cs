using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.AdminArea;

[Area("Admin"), Authorize(Roles = Roles.Staff)]
public class ContactMessagesController : Controller
{
    private readonly AppDbContext _db;
    private readonly EmailService _email;
    private readonly AuditService _audit;

    public ContactMessagesController(AppDbContext db, EmailService email, AuditService audit)
    {
        _db = db;
        _email = email;
        _audit = audit;
    }

    [HttpGet("/Admin/Notifications")]
    public IActionResult LegacyNotifications() => RedirectToAction(nameof(Index));

    private async Task SyncLegacyContactNotificationsAsync()
    {
        var legacy = await _db.Notifications
            .Where(n => n.Url == "/Admin/Notifications" || n.Title.StartsWith("Contact message from "))
            .OrderBy(n => n.Id)
            .ToListAsync();
        bool changed = false;
        foreach (var n in legacy)
        {
            if (n.Url != null && n.Url.StartsWith("/Admin/ContactMessages/Details/", StringComparison.OrdinalIgnoreCase))
                continue;

            var senderName = n.Title.StartsWith("Contact message from ", StringComparison.OrdinalIgnoreCase)
                ? n.Title["Contact message from ".Length..].Trim()
                : "Website Visitor";
            var lines = (n.Message ?? "").Split('\n');
            var contactLine = lines.LastOrDefault(l => l.Contains("Email:", StringComparison.OrdinalIgnoreCase)) ?? "";
            var bodyMsg = lines.Length > 1 ? string.Join("\n", lines.Take(lines.Length - 1)).Trim() : (n.Message ?? "");
            string parsedEmail = "visitor@example.com", parsedPhone = "";
            if (contactLine.Contains("Email:", StringComparison.OrdinalIgnoreCase))
            {
                var afterEmail = contactLine[(contactLine.IndexOf("Email:", StringComparison.OrdinalIgnoreCase) + 6)..].Trim();
                var phoneIdx = afterEmail.IndexOf("Phone:", StringComparison.OrdinalIgnoreCase);
                if (phoneIdx >= 0)
                {
                    parsedEmail = afterEmail[..phoneIdx].Trim();
                    parsedPhone = afterEmail[(phoneIdx + 6)..].Trim();
                }
                else parsedEmail = afterEmail;
            }
            var cm = await _db.ContactMessages.FirstOrDefaultAsync(c => c.Name == senderName && c.Message == bodyMsg);
            if (cm == null)
            {
                cm = new ContactMessage
                {
                    Name = string.IsNullOrWhiteSpace(senderName) ? "Website Visitor" : senderName,
                    Email = string.IsNullOrWhiteSpace(parsedEmail) ? "visitor@example.com" : parsedEmail,
                    Phone = string.IsNullOrWhiteSpace(parsedPhone) || parsedPhone == "-" ? null : parsedPhone,
                    Subject = $"Website Inquiry from {senderName}",
                    Message = string.IsNullOrWhiteSpace(bodyMsg) ? (n.Message ?? "Contact Inquiry") : bodyMsg,
                    IsRead = n.IsRead,
                    CreatedAt = n.CreatedAt
                };
                _db.ContactMessages.Add(cm);
                await _db.SaveChangesAsync();
            }
            n.Url = $"/Admin/ContactMessages/Details/{cm.Id}";
            n.Category = "Contact";
            changed = true;
        }
        if (changed) await _db.SaveChangesAsync();
    }

    public async Task<IActionResult> Index(string? status = null, string? q = null)
    {
        await SyncLegacyContactNotificationsAsync();
        IQueryable<ContactMessage> query = _db.ContactMessages.AsNoTracking();
        if (string.Equals(status, "unread", StringComparison.OrdinalIgnoreCase))
            query = query.Where(c => !c.IsRead);
        else if (string.Equals(status, "replied", StringComparison.OrdinalIgnoreCase))
            query = query.Where(c => c.RepliedAt != null);
        else if (string.Equals(status, "pending", StringComparison.OrdinalIgnoreCase))
            query = query.Where(c => c.RepliedAt == null);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var pattern = $"%{q.Trim()}%";
            query = query.Where(c =>
                EF.Functions.ILike(c.Name, pattern) ||
                EF.Functions.ILike(c.Email, pattern) ||
                (c.Phone != null && EF.Functions.ILike(c.Phone, pattern)) ||
                EF.Functions.ILike(c.Message, pattern));
        }

        var list = await query.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id).ToListAsync();
        ViewBag.Status = status ?? "all";
        ViewBag.Q = q;
        ViewBag.TotalCount = await _db.ContactMessages.CountAsync();
        ViewBag.UnreadCount = await _db.ContactMessages.CountAsync(c => !c.IsRead);
        ViewBag.RepliedCount = await _db.ContactMessages.CountAsync(c => c.RepliedAt != null);
        return View(list);
    }

    public async Task<IActionResult> Details(int id)
    {
        await SyncLegacyContactNotificationsAsync();
        var msg = await _db.ContactMessages.FirstOrDefaultAsync(c => c.Id == id);
        if (msg == null) return NotFound();
        if (!msg.IsRead)
        {
            msg.IsRead = true;
            msg.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }
        return View(msg);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reply(int id, string? replySubject, string replyMessage)
    {
        var msg = await _db.ContactMessages.FirstOrDefaultAsync(c => c.Id == id);
        if (msg == null) return NotFound();
        if (string.IsNullOrWhiteSpace(replyMessage))
        {
            TempData["Error"] = "Please write a reply message before sending.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var subject = string.IsNullOrWhiteSpace(replySubject)
            ? $"Re: {msg.Subject ?? "Your Inquiry at GDC Madyan, Swat"}"
            : replySubject.Trim();
        var body =
            $"Dear {msg.Name},\n\n" +
            $"{replyMessage.Trim()}\n\n" +
            $"--- Original Message ({msg.CreatedAt.ToLocalTime():dd MMM yyyy HH:mm}) ---\n" +
            $"{msg.Message}\n\n" +
            $"Regards,\nAdministration Office — Government Degree College Madyan, Swat";

        var (sent, statusNote) = await _email.SendEmailAsync(msg.Email, msg.Name, subject, body);

        msg.IsRead = true;
        msg.ReplySubject = subject;
        msg.AdminReply = replyMessage.Trim();
        msg.RepliedByName = User.Identity?.Name ?? "Admin";
        msg.RepliedAt = DateTime.UtcNow;
        msg.EmailSent = sent;
        msg.EmailStatusNote = statusNote;
        msg.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        await _audit.LogAsync("ContactMessageReplied", "ContactMessage", $"Replied to {msg.Name} <{msg.Email}> (Msg #{msg.Id}): {statusNote}");
        TempData["Success"] = sent
            ? $"Reply sent directly to {msg.Email}!"
            : $"Reply saved for {msg.Name} ({msg.Email}). {statusNote}";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var msg = await _db.ContactMessages.FirstOrDefaultAsync(c => c.Id == id);
        if (msg == null) return NotFound();
        msg.IsDeleted = true;
        msg.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("ContactMessageDeleted", "ContactMessage", $"Deleted message #{id} from {msg.Name} <{msg.Email}>");
        TempData["Success"] = "Contact message deleted.";
        return RedirectToAction(nameof(Index));
    }
}
