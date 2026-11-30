using ClosedXML.Excel;
using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.AdminArea;

[Area("Admin"), Authorize(Roles = Roles.Admin)]
public class AdmissionReportsController : Controller
{
    private readonly AppDbContext _db;
    private readonly AdmissionSeatService _seats;
    private readonly AdmissionService _admissions;
    private readonly ReportService _reports;

    public AdmissionReportsController(AppDbContext db, AdmissionSeatService seats, AdmissionService admissions, ReportService reports)
    {
        _db = db;
        _seats = seats;
        _admissions = admissions;
        _reports = reports;
    }

    public async Task<IActionResult> Index(int? cycleId)
    {
        var cycles = await _db.AdmissionSessionCycles.AsNoTracking().OrderByDescending(c => c.Id).ToListAsync();
        cycleId ??= cycles.FirstOrDefault(c => c.Status == AdmissionSessionStatus.Open)?.Id ?? cycles.FirstOrDefault()?.Id;

        var seatStats = await _seats.GetSeatSummariesAsync(cycleId);
        var auditLogs = await _db.AdmissionAuditLogs.AsNoTracking().OrderByDescending(a => a.At).Take(100).ToListAsync();

        ViewBag.Cycles = cycles;
        ViewBag.CycleId = cycleId;
        ViewBag.SeatStats = seatStats;
        ViewBag.AuditLogs = auditLogs;
        return View();
    }

    public async Task<IActionResult> ExportComprehensiveExcel(int? cycleId)
    {
        var (apps, _) = await _admissions.QueryAsync(new AdminAdmissionFilterVm { AdmissionSessionCycleId = cycleId, Page = 1 }, pageSize: 10000);
        var seats = await _seats.GetSeatSummariesAsync(cycleId);

        using var wb = new XLWorkbook();
        var s1 = wb.Worksheets.Add("Applications");
        var h1 = new[] { "Tracking ID", "Application ID", "Applicant", "Father", "CNIC", "Department", "Program", "Category", "Matric %", "Inter %", "Source", "Verification", "Status", "Reg No" };
        for (int i = 0; i < h1.Length; i++) { s1.Cell(1, i + 1).Value = h1[i]; s1.Cell(1, i + 1).Style.Font.Bold = true; }
        int r = 2;
        foreach (var a in apps)
        {
            s1.Cell(r, 1).Value = a.TrackingId ?? "";
            s1.Cell(r, 2).Value = a.ApplicationNo;
            s1.Cell(r, 3).Value = a.ApplicantName;
            s1.Cell(r, 4).Value = a.FatherName;
            s1.Cell(r, 5).Value = a.Cnic ?? "";
            s1.Cell(r, 6).Value = a.Department?.Name ?? "";
            s1.Cell(r, 7).Value = a.Course?.Name ?? "";
            s1.Cell(r, 8).Value = a.AdmissionCategory?.Name ?? "Open Merit";
            s1.Cell(r, 9).Value = a.MatricPercentage?.ToString("0.00") ?? "-";
            s1.Cell(r, 10).Value = a.PreviousPercentage.ToString("0.00");
            s1.Cell(r, 11).Value = a.IsWalkIn ? "Walk-in" : "Online";
            s1.Cell(r, 12).Value = a.VerificationStatus.ToString();
            s1.Cell(r, 13).Value = a.Status.ToString();
            s1.Cell(r, 14).Value = a.RegistrationNo ?? "";
            r++;
        }
        s1.Columns().AdjustToContents();

        var s2 = wb.Worksheets.Add("Seat Utilization");
        var h2 = new[] { "Program", "Code", "Department", "Total Seats", "Enrolled", "Active Offers", "Remaining Seats" };
        for (int i = 0; i < h2.Length; i++) { s2.Cell(1, i + 1).Value = h2[i]; s2.Cell(1, i + 1).Style.Font.Bold = true; }
        r = 2;
        foreach (var p in seats)
        {
            s2.Cell(r, 1).Value = p.CourseName;
            s2.Cell(r, 2).Value = p.CourseCode;
            s2.Cell(r, 3).Value = p.DepartmentName;
            s2.Cell(r, 4).Value = p.TotalSeats;
            s2.Cell(r, 5).Value = p.EnrolledSeats;
            s2.Cell(r, 6).Value = p.ActiveOfferedSeats;
            s2.Cell(r, 7).Value = p.RemainingSeats;
            r++;
        }
        s2.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return File(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"AdmissionReports_{DateTime.Now:yyyyMMdd}.xlsx");
    }
}
