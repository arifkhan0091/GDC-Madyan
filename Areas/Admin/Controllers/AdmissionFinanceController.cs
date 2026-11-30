using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.AdminArea;

[Area("Admin"), Authorize(Roles = Roles.Admin)]
public class AdmissionFinanceController : Controller
{
    private readonly AppDbContext _db;
    private readonly NumberService _numbers;
    private readonly FileService _files;
    private readonly FeeService _fees;
    private readonly ReportService _reports;
    private readonly AdmissionNotificationService _notif;

    public AdmissionFinanceController(
        AppDbContext db,
        NumberService numbers,
        FileService files,
        FeeService fees,
        ReportService reports,
        AdmissionNotificationService notif)
    {
        _db = db;
        _numbers = numbers;
        _files = files;
        _fees = fees;
        _reports = reports;
        _notif = notif;
    }

    public async Task<IActionResult> Invoices(int? cycleId, FeeStatus? status, string? q)
    {
        var fq = _db.StudentFees.AsNoTracking()
            .Include(f => f.Admission).ThenInclude(a => a!.Course)
            .Include(f => f.Student)
            .Include(f => f.FeeStructure)
            .Include(f => f.Payments)
            .Where(f => f.IsAdmissionInvoice || f.AdmissionId != null);

        if (cycleId.HasValue) fq = fq.Where(f => f.AdmissionSessionCycleId == cycleId.Value);
        if (status.HasValue) fq = fq.Where(f => f.Status == status.Value);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            fq = fq.Where(f => EF.Functions.ILike(f.InvoiceNo, $"%{term}%")
                            || (f.Admission != null && (EF.Functions.ILike(f.Admission.ApplicationNo, $"%{term}%") || EF.Functions.ILike(f.Admission.ApplicantName, $"%{term}%"))));
        }

        var list = await fq.OrderByDescending(f => f.Id).Take(200).ToListAsync();
        ViewBag.Cycles = await _db.AdmissionSessionCycles.AsNoTracking().OrderByDescending(c => c.Id).ToListAsync();
        ViewBag.CycleId = cycleId;
        ViewBag.Status = status;
        ViewBag.Q = q;
        ViewBag.FeeStructures = await _db.FeeStructures.AsNoTracking().OrderBy(f => f.Name).ToListAsync();
        ViewBag.Applicants = await _db.Admissions.AsNoTracking()
            .Where(a => a.Status != AdmissionStatus.Rejected)
            .OrderByDescending(a => a.Id)
            .Take(100)
            .ToListAsync();
        return View(list);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> IssueInvoice(int admissionId, int feeStructureId, decimal amount, decimal discount, DateOnly dueDate, string? remarks)
    {
        var adm = await _db.Admissions.FindAsync(admissionId);
        if (adm == null) { TempData["Error"] = "Application not found."; return RedirectToAction(nameof(Invoices)); }
        if (discount > amount) { TempData["Error"] = "Concession/Discount cannot exceed fee amount."; return RedirectToAction(nameof(Invoices)); }

        var inv = new StudentFee
        {
            InvoiceNo = await _numbers.NextInvoiceNoAsync(),
            StudentId = adm.StudentId,
            AdmissionId = adm.Id,
            AdmissionSessionCycleId = adm.AdmissionSessionCycleId,
            IsAdmissionInvoice = true,
            FeeStructureId = feeStructureId,
            Amount = amount,
            Discount = discount,
            DueDate = dueDate,
            Status = (amount - discount) <= 0 ? FeeStatus.Paid : FeeStatus.Unpaid,
            Remarks = remarks?.Trim()
        };
        _db.StudentFees.Add(inv);
        _db.AdmissionAuditLogs.Add(new AdmissionAuditLog
        {
            EntityType = "StudentFee",
            ApplicationNo = adm.ApplicationNo,
            TrackingId = adm.TrackingId,
            Action = "AdmissionInvoiceIssued",
            UpdatedValue = $"{inv.InvoiceNo}: Net Rs {inv.NetAmount:N0}",
            PerformedByName = User.Identity?.Name ?? "Admin"
        });
        await _db.SaveChangesAsync();

        try
        {
            await _notif.DispatchAsync("AdmissionFeeChallanIssued", adm,
                $"Admission Fee Challan Issued — {inv.InvoiceNo}",
                $"Dear {adm.ApplicantName},\n\nAn admission fee challan ({inv.InvoiceNo}) of Net Rs {inv.NetAmount:N0} (Due: {dueDate:dd MMM yyyy}) has been generated for your application {adm.ApplicationNo}.\n\nView details via /Admissions/Track.",
                $"*GDC Madyan Fee Challan*\nInvoice: *{inv.InvoiceNo}*\nApplicant: {adm.ApplicantName}\nAmount Due: *Rs {inv.NetAmount:N0}* (Due {dueDate:dd MMM yyyy}).");
        }
        catch { }

        TempData["Success"] = $"Admission invoice {inv.InvoiceNo} generated.";
        return RedirectToAction(nameof(Invoices));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ApplyConcession(int feeId, decimal discount, string? remarks)
    {
        var f = await _db.StudentFees.FindAsync(feeId);
        if (f == null) return NotFound();
        if (discount < 0 || discount > f.Amount)
        {
            TempData["Error"] = "Concession amount must be between 0 and Invoice Amount.";
            return RedirectToAction(nameof(Invoices));
        }
        f.Discount = discount;
        if (!string.IsNullOrWhiteSpace(remarks)) f.Remarks = remarks.Trim();
        await _db.SaveChangesAsync();
        await _fees.RecalculateAsync(f.Id);
        TempData["Success"] = $"Concession of Rs {discount:N0} updated on {f.InvoiceNo}.";
        return RedirectToAction(nameof(Invoices));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordPayment(int studentFeeId, decimal amount, PaymentMethod method, DateOnly paidOn, IFormFile? evidenceFile, string? remarks)
    {
        var inv = await _db.StudentFees.Include(f => f.Payments).Include(f => f.Admission).FirstOrDefaultAsync(f => f.Id == studentFeeId);
        if (inv == null) { TempData["Error"] = "Invoice not found."; return RedirectToAction(nameof(Invoices)); }
        if (amount <= 0 || amount > inv.Balance)
        {
            TempData["Error"] = $"Payment amount must be between Rs 1 and outstanding balance (Rs {inv.Balance:N0}).";
            return RedirectToAction(nameof(Invoices));
        }

        string? evPath = null;
        if (evidenceFile is { Length: > 0 })
        {
            var (url, err) = await _files.SaveAsync(evidenceFile, "admission-payments", imagesOnly: false, recordMedia: false);
            if (err != null) { TempData["Error"] = err; return RedirectToAction(nameof(Invoices)); }
            evPath = url;
        }

        var receiptNo = await _numbers.NextReceiptNoAsync();
        var pay = new Payment
        {
            StudentFeeId = inv.Id,
            Amount = amount,
            PaidOn = paidOn,
            Method = method,
            ReceiptNo = receiptNo,
            ReceivedBy = User.Identity?.Name ?? "Admin",
            Remarks = remarks?.Trim(),
            EvidenceFilePath = evPath,
            IsVerified = true,
            VerifiedByName = User.Identity?.Name ?? "Admin",
            VerifiedAt = DateTime.UtcNow
        };
        _db.Payments.Add(pay);
        await _db.SaveChangesAsync();
        await _fees.RecalculateAsync(inv.Id);

        // Update linked Offer / Admission if paid
        if (inv.AdmissionOfferId.HasValue)
        {
            var ofr = await _db.AdmissionOffers.FindAsync(inv.AdmissionOfferId.Value);
            if (ofr != null && inv.Balance <= 0 && ofr.Status is AdmissionOfferStatus.Pending or AdmissionOfferStatus.Accepted)
            {
                ofr.Status = AdmissionOfferStatus.FeePaid;
            }
        }
        if (inv.Admission != null && inv.Balance <= 0 && inv.Admission.MeritLifecycleStatus is MeritEntryStatus.Selected or MeritEntryStatus.OfferAccepted or MeritEntryStatus.FeePending)
        {
            inv.Admission.MeritLifecycleStatus = MeritEntryStatus.OfferAccepted;
        }
        _db.AdmissionAuditLogs.Add(new AdmissionAuditLog
        {
            EntityType = "Payment",
            EntityId = pay.Id,
            ApplicationNo = inv.Admission?.ApplicationNo,
            TrackingId = inv.Admission?.TrackingId,
            Action = "AdmissionPaymentRecorded",
            UpdatedValue = $"{receiptNo}: Rs {amount:N0} ({method})",
            PerformedByName = User.Identity?.Name ?? "Admin"
        });
        await _db.SaveChangesAsync();

        if (inv.Admission != null)
        {
            try
            {
                await _notif.DispatchAsync("FeePaidConfirmed", inv.Admission,
                    $"Admission Payment Receipt — {receiptNo}",
                    $"Dear {inv.Admission.ApplicantName},\n\nPayment of Rs {amount:N0} for Invoice {inv.InvoiceNo} has been verified.\nReceipt No: {receiptNo}\nRemaining Balance: Rs {inv.Balance:N0}\n\nRegards,\nAccounts & Admissions Office — GDC Madyan",
                    $"*GDC Madyan Accounts*\nPayment Confirmed! Receipt: *{receiptNo}*\nAmount Paid: Rs {amount:N0}\nRemaining Balance: Rs {inv.Balance:N0}.");
            }
            catch { }
        }

        TempData["Success"] = $"Payment {receiptNo} (Rs {amount:N0}) recorded and verified.";
        return RedirectToAction(nameof(Payments));
    }

    public async Task<IActionResult> Payments()
    {
        var list = await _db.Payments.AsNoTracking()
            .Include(p => p.StudentFee!).ThenInclude(f => f.Admission)
            .Include(p => p.StudentFee!).ThenInclude(f => f.Student)
            .Include(p => p.StudentFee!).ThenInclude(f => f.FeeStructure)
            .Where(p => p.StudentFee != null && (p.StudentFee.IsAdmissionInvoice || p.StudentFee.AdmissionId != null))
            .OrderByDescending(p => p.Id)
            .Take(200)
            .ToListAsync();
        return View(list);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RefundPayment(int paymentId, string refundReason)
    {
        var p = await _db.Payments.Include(x => x.StudentFee!).ThenInclude(f => f.Admission).FirstOrDefaultAsync(x => x.Id == paymentId);
        if (p == null) return NotFound();
        p.IsRefunded = true;
        p.RefundAmount = p.Amount;
        p.RefundedAt = DateTime.UtcNow;
        p.RefundReason = string.IsNullOrWhiteSpace(refundReason) ? "Admission fee refund" : refundReason.Trim();
        await _db.SaveChangesAsync();
        await _fees.RecalculateAsync(p.StudentFeeId);
        _db.AdmissionAuditLogs.Add(new AdmissionAuditLog
        {
            EntityType = "Payment",
            EntityId = p.Id,
            ApplicationNo = p.StudentFee?.Admission?.ApplicationNo,
            Action = "PaymentRefunded",
            UpdatedValue = $"Refunded Rs {p.Amount:N0}: {p.RefundReason}",
            PerformedByName = User.Identity?.Name ?? "Admin"
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Payment {p.ReceiptNo} marked refunded.";
        return RedirectToAction(nameof(Payments));
    }

    public async Task<IActionResult> Receipt(int id)
    {
        var p = await _db.Payments.AsNoTracking()
            .Include(x => x.StudentFee!).ThenInclude(f => f.Student)
            .Include(x => x.StudentFee!).ThenInclude(f => f.Admission)
            .Include(x => x.StudentFee!).ThenInclude(f => f.FeeStructure)
            .Include(x => x.StudentFee!).ThenInclude(f => f.Payments)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (p?.StudentFee == null) return NotFound();
        var f = p.StudentFee;
        var name = f.Student?.FullName ?? f.Admission?.ApplicantName ?? "Applicant";
        var idStr = f.Student?.RegistrationNo ?? f.Admission?.ApplicationNo ?? "";
        var pdf = _reports.ReceiptPdf(p.ReceiptNo, name, idStr, f.InvoiceNo, f.FeeStructure?.Name ?? "Admission Fee", p.Amount, f.Balance, p.Method.ToString(), p.PaidOn, p.ReceivedBy);
        return File(pdf, "application/pdf", $"{p.ReceiptNo}.pdf");
    }
}
