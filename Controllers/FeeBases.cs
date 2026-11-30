using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Controllers;


public abstract class FeeStructuresBase : CrudController<FeeStructure> { protected override string Title => "Fee Structures"; }

public abstract class ScholarshipsBase : CrudController<Scholarship> { protected override string Title => "Scholarships & Discounts"; }

public abstract class StudentFeesBase : CrudController<StudentFee>
{
    protected override string Title => "Student Fees (Invoices)";
    protected virtual bool CanGenerateInvoices => CanCreate;
    protected override string[]? ListProps => new[] { "InvoiceNo", "StudentId", "FeeStructureId", "Amount", "Discount", "DueDate", "Status" };
    protected override List<RowAction> RowActions => new() { new("Record payment", "Create", "bi-cash-coin", "btn-success", false, null, "Status", "!Paid", "Payments", "StudentFeeId") };
    protected override List<RowAction> ToolbarActions => new() { new("Generate invoices", "Generate", "bi-receipt", "btn-primary") };
    protected override async Task<List<CrudFilter>> ExtraFiltersAsync()
    {
        var semesters = await Db.Semesters.AsNoTracking().OrderBy(s => s.Number).ToListAsync();
        return new List<CrudFilter>
        {
            new CrudFilter
            {
                Name = "SemesterId",
                Label = "Semester",
                Options = semesters.Select(s => new SelectListItem(s.Name, s.Id.ToString())).ToList()
            }
        };
    }
    protected override Task<IQueryable<StudentFee>> ScopeAsync(IQueryable<StudentFee> q)
    {
        if (int.TryParse(Request.Query["SemesterId"], out var semId) && semId > 0)
            q = q.Where(f => f.Student != null && f.Student.SemesterId == semId);
        return Task.FromResult(q);
    }
    protected override async Task BeforeSaveAsync(StudentFee e, bool isNew) { if (isNew) e.InvoiceNo = await Svc<NumberService>().NextInvoiceNoAsync(); }
    protected override Task<string?> ValidateAsync(StudentFee e, bool isNew) => Task.FromResult<string?>(e.Discount > e.Amount ? "Discount cannot exceed the amount." : null);
    protected override async Task AfterSaveAsync(StudentFee e, bool isNew) => await Svc<FeeService>().RecalculateAsync(e.Id);

    public async Task<IActionResult> Generate()
    {
        if (!CanGenerateInvoices) return Forbid();
        ViewBag.Structures = await Db.FeeStructures.AsNoTracking().OrderBy(f => f.Name).ToListAsync();
        ViewBag.Departments = await Db.Departments.AsNoTracking().OrderBy(f => f.Name).ToListAsync();
        ViewBag.Area = AreaName;
        return View("~/Views/Shared/Fees/Generate.cshtml");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Generate(int feeStructureId, DateOnly dueDate, int? departmentId)
    {
        if (!CanGenerateInvoices) return Forbid();
        var n = await Svc<FeeService>().GenerateInvoicesAsync(feeStructureId, dueDate, departmentId);
        await Audit.LogAsync("GenerateInvoices", "StudentFee", $"{n} invoices for structure {feeStructureId}");
        TempData["Success"] = n == 0 ? "No new invoices were needed (already generated or no matching students)." : $"{n} invoices generated.";
        return RedirectToAction(nameof(Index));
    }
}

public abstract class PaymentsBase : CrudController<Payment>
{
    protected override string Title => "Payments";
    protected override bool CanEdit => false; protected override bool CanDelete => false;
    protected override string[]? ListProps => new[] { "ReceiptNo", "StudentFeeId", "Amount", "PaidOn", "Method", "ReceivedBy" };
    protected override List<RowAction> RowActions => new() { new("Receipt", "Receipt", "bi-file-earmark-pdf", "btn-outline-danger") };
    protected override async Task<List<CrudFilter>> ExtraFiltersAsync()
    {
        var semesters = await Db.Semesters.AsNoTracking().OrderBy(s => s.Number).ToListAsync();
        return new List<CrudFilter>
        {
            new CrudFilter
            {
                Name = "SemesterId",
                Label = "Semester",
                Options = semesters.Select(s => new SelectListItem(s.Name, s.Id.ToString())).ToList()
            }
        };
    }
    protected override Task<IQueryable<Payment>> ScopeAsync(IQueryable<Payment> q)
    {
        if (int.TryParse(Request.Query["SemesterId"], out var semId) && semId > 0)
            q = q.Where(p => p.StudentFee != null && p.StudentFee.Student != null && p.StudentFee.Student.SemesterId == semId);
        return Task.FromResult(q);
    }
    protected override Task OnCreatedDefaults(Payment e) { e.ReceivedBy = User.Identity?.Name; return Task.CompletedTask; }
    protected override async Task<string?> ValidateAsync(Payment e, bool isNew)
    {
        var fee = await Db.StudentFees.Include(f => f.Payments).FirstOrDefaultAsync(f => f.Id == e.StudentFeeId);
        if (fee == null) return "Invoice not found.";
        if (e.Amount > fee.Balance) return $"Amount exceeds the outstanding balance (Rs {fee.Balance:N0}).";
        if (e.PaidOn > DateOnly.FromDateTime(DateTime.Today)) return "Payment date cannot be in the future.";
        return null;
    }
    protected override async Task BeforeSaveAsync(Payment e, bool isNew) { if (isNew) e.ReceiptNo = await Svc<NumberService>().NextReceiptNoAsync(); }
    protected override async Task AfterSaveAsync(Payment e, bool isNew)
    {
        await Svc<FeeService>().RecalculateAsync(e.StudentFeeId);
        var uid = await Db.StudentFees.Where(f => f.Id == e.StudentFeeId && f.Student != null).Select(f => f.Student!.UserId).FirstOrDefaultAsync();
        if (isNew && uid != null) { Db.Notifications.Add(new Notification { UserId = uid, Title = "Payment received", Message = $"Rs {e.Amount:N0} received. Receipt {e.ReceiptNo}", Url = "/Student/Fees" }); await Db.SaveChangesAsync(); }
    }
    public async Task<IActionResult> Receipt(int id)
    {
        var p = await Db.Payments.Include(x => x.StudentFee!).ThenInclude(f => f.Student).Include(x => x.StudentFee!).ThenInclude(f => f.Admission).Include(x => x.StudentFee!).ThenInclude(f => f.FeeStructure).Include(x => x.StudentFee!).ThenInclude(f => f.Payments).FirstOrDefaultAsync(x => x.Id == id);
        if (p == null) return NotFound();
        var f = p.StudentFee!;
        var payerName = f.Student?.FullName ?? f.Admission?.ApplicantName ?? "Applicant";
        var payerReg = f.Student?.RegistrationNo ?? f.Admission?.ApplicationNo ?? "";
        var pdf = Reports.ReceiptPdf(p.ReceiptNo, payerName, payerReg, f.InvoiceNo, f.FeeStructure!.Name, p.Amount, f.Balance, p.Method.ToString(), p.PaidOn, p.ReceivedBy);
        return File(pdf, "application/pdf", $"{p.ReceiptNo}.pdf");
    }
}


