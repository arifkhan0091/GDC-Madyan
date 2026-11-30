using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.AdminArea;

[Area("Admin"), Authorize(Roles = Roles.Admin)]
public class AdmissionNotificationsController : Controller
{
    private readonly AppDbContext _db;
    private readonly AdmissionNotificationService _notif;

    public AdmissionNotificationsController(AppDbContext db, AdmissionNotificationService notif)
    {
        _db = db;
        _notif = notif;
    }

    public async Task<IActionResult> Index(NotificationChannel? channel, NotificationDeliveryStatus? status, string? q)
    {
        var query = _db.NotificationLogs.AsNoTracking().Include(n => n.Admission).AsQueryable();
        if (channel.HasValue) query = query.Where(n => n.Channel == channel.Value);
        if (status.HasValue) query = query.Where(n => n.DeliveryStatus == status.Value);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(n => EF.Functions.ILike(n.Recipient, $"%{term}%")
                                  || (n.Admission != null && EF.Functions.ILike(n.Admission.ApplicantName, $"%{term}%"))
                                  || (n.ApplicationNo != null && EF.Functions.ILike(n.ApplicationNo, $"%{term}%"))
                                  || (n.TrackingId != null && EF.Functions.ILike(n.TrackingId, $"%{term}%")));
        }

        var logs = await query.OrderByDescending(n => n.Id).Take(200).ToListAsync();
        ViewBag.Channel = channel;
        ViewBag.Status = status;
        ViewBag.Q = q;
        ViewBag.EmailEnabled = _notif.IsEmailEnabled;
        ViewBag.WhatsAppEnabled = _notif.IsWhatsAppEnabled;
        return View(logs);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Retry(int id)
    {
        var (ok, msg) = await _notif.RetryAsync(id);
        TempData[ok ? "Success" : "Error"] = msg;
        return RedirectToAction(nameof(Index));
    }
}
