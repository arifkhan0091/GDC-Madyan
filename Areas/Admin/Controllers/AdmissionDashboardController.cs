using ClosedXML.Excel;
using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CollegeMS.AdminArea;

public class AdmissionDashboardFilterVm
{
    public int? SessionCycleId { get; set; }
    public int? DepartmentId { get; set; }
    public int? CourseId { get; set; }
    public int? CategoryId { get; set; }
    public int? MeritRound { get; set; }
    public string? Status { get; set; }
}

public class AdmissionDashboardVm
{
    public AdmissionDashboardFilterVm Filter { get; set; } = new();
    public string ActiveSessionName { get; set; } = "-";
    public int TotalApplications { get; set; }
    public int OnlineApplications { get; set; }
    public int WalkInApplications { get; set; }
    public int VerifiedApplications { get; set; }
    public int PendingVerification { get; set; }
    public int RejectedApplications { get; set; }
    public int SelectedApplicants { get; set; }
    public int WaitingListApplicants { get; set; }
    public int EnrolledStudents { get; set; }
    public int TotalConfiguredSeats { get; set; }
    public int TotalRemainingSeats { get; set; }
    public decimal FeeCollected { get; set; }
    public decimal FeePending { get; set; }
    public int SentNotifications { get; set; }
    public int FailedNotifications { get; set; }

    public List<AdmissionSessionCycle> Sessions { get; set; } = new();
    public List<Department> Departments { get; set; } = new();
    public List<Course> Courses { get; set; } = new();
    public List<AdmissionCategory> Categories { get; set; } = new();
    public List<DepartmentProgramSeatSummaryVm> ProgramStats { get; set; } = new();
    public List<(string Category, string Code, int Applications, int Selected, int Enrolled)> CategoryStats { get; set; } = new();
    public List<(int RoundNumber, int RoundsCount, int SelectedCount, int WaitingCount, string LatestStatus)> MeritRoundStats { get; set; } = new();
    public List<Admission> RecentApplications { get; set; } = new();
}

[Area("Admin"), Authorize(Roles = Roles.Admin)]
public class AdmissionDashboardController : Controller
{
    private readonly AppDbContext _db;
    private readonly AdmissionSeatService _seats;
    private readonly SiteService _site;

    public AdmissionDashboardController(AppDbContext db, AdmissionSeatService seats, SiteService site)
    {
        _db = db;
        _seats = seats;
        _site = site;
    }

    private async Task<AdmissionDashboardVm> BuildVmAsync(AdmissionDashboardFilterVm filter)
    {
        var sessions = await _db.AdmissionSessionCycles.AsNoTracking().OrderByDescending(s => s.Id).ToListAsync();
        if (!filter.SessionCycleId.HasValue)
        {
            filter.SessionCycleId = sessions.FirstOrDefault(s => s.Status == AdmissionSessionStatus.Open)?.Id
                                 ?? sessions.FirstOrDefault()?.Id;
        }
        var activeCycle = sessions.FirstOrDefault(s => s.Id == filter.SessionCycleId);

        var appsQ = _db.Admissions.AsNoTracking()
            .Include(a => a.Department)
            .Include(a => a.Course)
            .Include(a => a.AdmissionCategory)
            .AsQueryable();

        if (filter.SessionCycleId.HasValue) appsQ = appsQ.Where(a => a.AdmissionSessionCycleId == filter.SessionCycleId);
        if (filter.DepartmentId.HasValue) appsQ = appsQ.Where(a => a.DepartmentId == filter.DepartmentId || (a.Course != null && a.Course.DepartmentId == filter.DepartmentId));
        if (filter.CourseId.HasValue) appsQ = appsQ.Where(a => a.CourseId == filter.CourseId);
        if (filter.CategoryId.HasValue) appsQ = appsQ.Where(a => a.AdmissionCategoryId == filter.CategoryId);
        if (filter.MeritRound.HasValue) appsQ = appsQ.Where(a => a.CurrentMeritRound == filter.MeritRound);
        if (!string.IsNullOrWhiteSpace(filter.Status) && Enum.TryParse<AdmissionStatus>(filter.Status, true, out var st))
            appsQ = appsQ.Where(a => a.Status == st);

        var apps = await appsQ.OrderByDescending(a => a.AppliedOn).ThenByDescending(a => a.Id).ToListAsync();
        var rejectedCount = await _db.Admissions.IgnoreQueryFilters().AsNoTracking()
            .Where(a => (a.Status == AdmissionStatus.Rejected || a.VerificationStatus == ApplicationVerificationStatus.Rejected)
                && (!filter.SessionCycleId.HasValue || a.AdmissionSessionCycleId == filter.SessionCycleId)
                && (!filter.DepartmentId.HasValue || a.DepartmentId == filter.DepartmentId || (a.Course != null && a.Course.DepartmentId == filter.DepartmentId))
                && (!filter.CourseId.HasValue || a.CourseId == filter.CourseId)
                && (!filter.CategoryId.HasValue || a.AdmissionCategoryId == filter.CategoryId))
            .CountAsync();
        var programStats = await _seats.GetSeatSummariesAsync(filter.SessionCycleId, filter.DepartmentId, filter.CourseId);

        var categories = await _db.AdmissionCategories.AsNoTracking().OrderBy(c => c.DisplayOrder).ToListAsync();
        var catStats = categories.Select(c => (
            Category: c.Name,
            Code: c.Code,
            Applications: apps.Count(a => a.AdmissionCategoryId == c.Id),
            Selected: apps.Count(a => a.AdmissionCategoryId == c.Id && a.MeritLifecycleStatus == MeritEntryStatus.Selected),
            Enrolled: apps.Count(a => a.AdmissionCategoryId == c.Id && a.Status == AdmissionStatus.Enrolled)
        )).ToList();

        var rounds = await _db.MeritListRounds.AsNoTracking()
            .Include(r => r.Entries)
            .Where(r => filter.SessionCycleId == null || r.AdmissionSessionCycleId == filter.SessionCycleId)
            .Where(r => filter.CourseId == null || r.CourseId == filter.CourseId)
            .ToListAsync();

        var roundStats = Enumerable.Range(1, 4).Select(rn =>
        {
            var rr = rounds.Where(r => r.RoundNumber == rn).ToList();
            return (
                RoundNumber: rn,
                RoundsCount: rr.Count,
                SelectedCount: rr.SelectMany(r => r.Entries).Count(e => e.SelectionStatus is MeritEntryStatus.Selected or MeritEntryStatus.OfferAccepted or MeritEntryStatus.FeePending or MeritEntryStatus.Enrolled),
                WaitingCount: rr.SelectMany(r => r.Entries).Count(e => e.SelectionStatus == MeritEntryStatus.Waiting),
                LatestStatus: rr.OrderByDescending(r => r.Id).FirstOrDefault()?.Status.ToString() ?? "Not Generated"
            );
        }).ToList();

        var invQ = _db.StudentFees.AsNoTracking()
            .Include(f => f.Payments)
            .Where(f => f.IsAdmissionInvoice && (filter.SessionCycleId == null || f.AdmissionSessionCycleId == filter.SessionCycleId));
        var invs = await invQ.ToListAsync();

        var notifStats = await _db.NotificationLogs.AsNoTracking()
            .GroupBy(n => n.DeliveryStatus)
            .Select(g => new { g.Key, C = g.Count() })
            .ToListAsync();

        return new AdmissionDashboardVm
        {
            Filter = filter,
            ActiveSessionName = activeCycle?.Name ?? "All Sessions",
            TotalApplications = apps.Count,
            OnlineApplications = apps.Count(a => !a.IsWalkIn),
            WalkInApplications = apps.Count(a => a.IsWalkIn),
            VerifiedApplications = apps.Count(a => a.VerificationStatus == ApplicationVerificationStatus.Verified),
            PendingVerification = apps.Count(a => a.VerificationStatus is ApplicationVerificationStatus.Pending or ApplicationVerificationStatus.UnderVerification),
            RejectedApplications = rejectedCount,
            SelectedApplicants = apps.Count(a => a.MeritLifecycleStatus == MeritEntryStatus.Selected || a.MeritLifecycleStatus == MeritEntryStatus.OfferAccepted),
            WaitingListApplicants = apps.Count(a => a.MeritLifecycleStatus == MeritEntryStatus.Waiting),
            EnrolledStudents = apps.Count(a => a.Status == AdmissionStatus.Enrolled),
            TotalConfiguredSeats = programStats.Sum(p => p.TotalSeats),
            TotalRemainingSeats = programStats.Sum(p => p.RemainingSeats),
            FeeCollected = invs.Sum(f => f.PaidAmount),
            FeePending = invs.Sum(f => Math.Max(0, f.Balance)),
            SentNotifications = notifStats.FirstOrDefault(x => x.Key == NotificationDeliveryStatus.Sent)?.C ?? 0,
            FailedNotifications = notifStats.FirstOrDefault(x => x.Key == NotificationDeliveryStatus.Failed)?.C ?? 0,
            Sessions = sessions,
            Departments = await _db.Departments.AsNoTracking().OrderBy(d => d.Name).ToListAsync(),
            Courses = await _db.Courses.AsNoTracking().Where(c => !c.IsArchived).OrderBy(c => c.Name).ToListAsync(),
            Categories = categories,
            ProgramStats = programStats,
            CategoryStats = catStats,
            MeritRoundStats = roundStats,
            RecentApplications = apps.Take(12).ToList()
        };
    }

    public async Task<IActionResult> Index([FromQuery] AdmissionDashboardFilterVm filter)
    {
        var vm = await BuildVmAsync(filter);
        return View(vm);
    }

    public async Task<IActionResult> ExportExcel([FromQuery] AdmissionDashboardFilterVm filter)
    {
        var vm = await BuildVmAsync(filter);
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Program Seat Summary");
        ws.Cell(1, 1).Value = $"Admission Dashboard Summary — {vm.ActiveSessionName}";
        ws.Range(1, 1, 1, 8).Merge().Style.Font.Bold = true;

        var headers = new[] { "Program", "Code", "Department", "Total Seats", "Enrolled", "Remaining", "Applications", "Status" };
        for (int i = 0; i < headers.Length; i++)
        {
            ws.Cell(3, i + 1).Value = headers[i];
            ws.Cell(3, i + 1).Style.Font.Bold = true;
            ws.Cell(3, i + 1).Style.Fill.BackgroundColor = XLColor.LightSteelBlue;
        }
        int r = 4;
        foreach (var p in vm.ProgramStats)
        {
            ws.Cell(r, 1).Value = p.CourseName;
            ws.Cell(r, 2).Value = p.CourseCode;
            ws.Cell(r, 3).Value = p.DepartmentName;
            ws.Cell(r, 4).Value = p.TotalSeats;
            ws.Cell(r, 5).Value = p.EnrolledSeats;
            ws.Cell(r, 6).Value = p.RemainingSeats;
            ws.Cell(r, 7).Value = p.TotalApplicationsCount;
            ws.Cell(r, 8).Value = p.IsEnabledForAdmission ? "Open" : "Closed";
            r++;
        }
        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return File(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"AdmissionDashboard_{DateTime.Now:yyyyMMdd}.xlsx");
    }

    public async Task<IActionResult> ExportPdf([FromQuery] AdmissionDashboardFilterVm filter)
    {
        var vm = await BuildVmAsync(filter);
        QuestPDF.Settings.License = LicenseType.Community;
        var college = _site.Get("CollegeName", "Government Degree College Madyan, Swat");

        var pdf = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(24);
                page.Header().Column(col =>
                {
                    col.Item().Text(college).Bold().FontSize(15).FontColor(Colors.Blue.Darken3);
                    col.Item().Text($"Admission Dashboard Report — {vm.ActiveSessionName}").FontSize(11);
                });
                page.Content().PaddingTop(10).Column(col =>
                {
                    col.Item().PaddingBottom(8).Text($"Total Apps: {vm.TotalApplications} | Online: {vm.OnlineApplications} | Walk-In: {vm.WalkInApplications} | Verified: {vm.VerifiedApplications} | Selected: {vm.SelectedApplicants} | Enrolled: {vm.EnrolledStudents} | Total Seats: {vm.TotalConfiguredSeats} | Remaining Seats: {vm.TotalRemainingSeats}").FontSize(9);
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(3); c.RelativeColumn(1); c.RelativeColumn(2);
                            c.RelativeColumn(1); c.RelativeColumn(1); c.RelativeColumn(1); c.RelativeColumn(1);
                        });
                        t.Header(h =>
                        {
                            foreach (var hdr in new[] { "Program", "Code", "Department", "Total", "Enrolled", "Remaining", "Applied" })
                                h.Cell().Background(Colors.Blue.Darken3).Padding(5).Text(hdr).FontColor(Colors.White).Bold().FontSize(9);
                        });
                        foreach (var p in vm.ProgramStats)
                        {
                            t.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(p.CourseName).FontSize(9);
                            t.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(p.CourseCode).FontSize(9);
                            t.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(p.DepartmentName).FontSize(9);
                            t.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(p.TotalSeats.ToString()).FontSize(9);
                            t.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(p.EnrolledSeats.ToString()).FontSize(9);
                            t.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(p.RemainingSeats.ToString()).FontSize(9);
                            t.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(p.TotalApplicationsCount.ToString()).FontSize(9);
                        }
                    });
                });
                page.Footer().AlignRight().Text($"Generated {DateTime.Now:dd MMM yyyy HH:mm}").FontSize(8);
            });
        }).GeneratePdf();

        return File(pdf, "application/pdf", $"AdmissionDashboard_{DateTime.Now:yyyyMMdd}.pdf");
    }
}
