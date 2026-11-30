using CollegeMS.Data;
using CollegeMS.Models;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Services;

public class DepartmentProgramSeatSummaryVm
{
    public int AdmissionSessionCycleId { get; set; }
    public string SessionName { get; set; } = "";
    public int DepartmentId { get; set; }
    public string DepartmentName { get; set; } = "";
    public string DepartmentCode { get; set; } = "";
    public int CourseId { get; set; }
    public string CourseName { get; set; } = "";
    public string CourseCode { get; set; } = "";
    public string DegreeLevel { get; set; } = "BS";
    public int TotalSeats { get; set; }
    public int EnrolledSeats { get; set; }
    public int ActiveOfferedSeats { get; set; }
    public int RemainingSeats => Math.Max(0, TotalSeats - EnrolledSeats);
    public int UnreservedMeritSeats => Math.Max(0, TotalSeats - EnrolledSeats - ActiveOfferedSeats);
    public int TotalApplicationsCount { get; set; }
    public bool IsEnabledForAdmission { get; set; }
    public List<CategorySeatQuotaVm> Quotas { get; set; } = new();
}

public class CategorySeatQuotaVm
{
    public int AdmissionCategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public string CategoryCode { get; set; } = "";
    public int AllocatedSeats { get; set; }
    public int EnrolledSeats { get; set; }
    public int OfferedSeats { get; set; }
    public int RemainingSeats => Math.Max(0, AllocatedSeats - EnrolledSeats);
    public bool IsVisible { get; set; } = true;
    public string? HiddenInRoundsCsv { get; set; }
}

public class AdmissionSeatService
{
    private readonly AppDbContext _db;

    public AdmissionSeatService(AppDbContext db) => _db = db;

    public async Task<List<DepartmentProgramSeatSummaryVm>> GetSeatSummariesAsync(int? cycleId = null, int? departmentId = null, int? courseId = null, bool onlyOpenPrograms = false)
    {
        AdmissionSessionCycle? cycle = null;
        if (cycleId.HasValue)
        {
            cycle = await _db.AdmissionSessionCycles.AsNoTracking().FirstOrDefaultAsync(c => c.Id == cycleId.Value);
        }
        else
        {
            cycle = await _db.AdmissionSessionCycles.AsNoTracking()
                .Where(c => c.Status == AdmissionSessionStatus.Open && c.IsApplicationsOpen)
                .OrderByDescending(c => c.Id)
                .FirstOrDefaultAsync()
                ?? await _db.AdmissionSessionCycles.AsNoTracking().OrderByDescending(c => c.Id).FirstOrDefaultAsync();
        }

        if (cycle == null) return new();

        var configsQ = _db.AdmissionSessionPrograms.AsNoTracking()
            .Include(p => p.Course!).ThenInclude(c => c.Department)
            .Where(p => p.AdmissionSessionCycleId == cycle.Id && p.Course != null && !p.Course.IsDeleted && !p.Course.IsArchived);

        if (onlyOpenPrograms)
            configsQ = configsQ.Where(p => p.IsEnabled && p.Course!.IsActive && p.Course!.IsAdmissionOpen);
        if (departmentId.HasValue)
            configsQ = configsQ.Where(p => p.Course!.DepartmentId == departmentId.Value);
        if (courseId.HasValue)
            configsQ = configsQ.Where(p => p.CourseId == courseId.Value);

        var configs = await configsQ
            .OrderBy(p => p.Course!.Department!.Name)
            .ThenBy(p => p.Course!.Name)
            .ToListAsync();

        var quotas = await _db.SeatQuotas.AsNoTracking()
            .Include(q => q.AdmissionCategory)
            .Where(q => q.AdmissionSessionCycleId == cycle.Id && q.AdmissionCategory != null && !q.AdmissionCategory.IsDeleted)
            .OrderBy(q => q.AdmissionCategory!.DisplayOrder)
            .ToListAsync();

        var apps = await _db.Admissions.AsNoTracking()
            .Where(a => a.AdmissionSessionCycleId == cycle.Id && a.CourseId != null)
            .Select(a => new
            {
                CourseId = a.CourseId!.Value,
                a.AdmissionCategoryId,
                a.Status,
                a.StudentId
            })
            .ToListAsync();

        var activeOffers = await _db.AdmissionOffers.AsNoTracking()
            .Where(o => o.MeritListRound != null
                     && o.MeritListRound.AdmissionSessionCycleId == cycle.Id
                     && (o.Status == AdmissionOfferStatus.Pending || o.Status == AdmissionOfferStatus.Accepted || o.Status == AdmissionOfferStatus.FeePaid))
            .Select(o => new { o.CourseId, o.AdmissionCategoryId })
            .ToListAsync();

        // Count linked academic session enrolled students so even historical/direct enrollments reduce remaining seats when tied to the session
        var linkedStudentCounts = new Dictionary<int, int>();
        if (cycle.AcademicSessionId.HasValue)
        {
            linkedStudentCounts = await _db.Students.AsNoTracking()
                .Where(s => s.AcademicSessionId == cycle.AcademicSessionId.Value && s.Status == PersonStatus.Active)
                .GroupBy(s => s.CourseId)
                .Select(g => new { g.Key, C = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.C);
        }

        var result = new List<DepartmentProgramSeatSummaryVm>();
        foreach (var cfg in configs)
        {
            var c = cfg.Course!;
            var courseApps = apps.Where(a => a.CourseId == cfg.CourseId).ToList();
            var enrolledFromAdmissions = courseApps.Count(a => a.Status == AdmissionStatus.Enrolled || a.StudentId != null);
            var enrolledFromStudents = linkedStudentCounts.GetValueOrDefault(cfg.CourseId);
            var enrolledTotal = Math.Max(enrolledFromAdmissions, enrolledFromStudents);

            var courseOffers = activeOffers.Where(o => o.CourseId == cfg.CourseId).ToList();
            var courseQuotas = quotas.Where(q => q.CourseId == cfg.CourseId).Select(q => new CategorySeatQuotaVm
            {
                AdmissionCategoryId = q.AdmissionCategoryId,
                CategoryName = q.AdmissionCategory!.Name,
                CategoryCode = q.AdmissionCategory.Code,
                AllocatedSeats = q.AllocatedSeats,
                EnrolledSeats = courseApps.Count(a => a.AdmissionCategoryId == q.AdmissionCategoryId && (a.Status == AdmissionStatus.Enrolled || a.StudentId != null)),
                OfferedSeats = courseOffers.Count(o => o.AdmissionCategoryId == q.AdmissionCategoryId),
                IsVisible = q.IsVisible,
                HiddenInRoundsCsv = q.HiddenInRoundsCsv
            }).ToList();

            result.Add(new DepartmentProgramSeatSummaryVm
            {
                AdmissionSessionCycleId = cycle.Id,
                SessionName = cycle.Name,
                DepartmentId = c.DepartmentId,
                DepartmentName = c.Department?.Name ?? "-",
                DepartmentCode = c.Department?.Code ?? "-",
                CourseId = c.Id,
                CourseName = c.Name,
                CourseCode = c.Code,
                DegreeLevel = c.DegreeLevel,
                TotalSeats = cfg.TotalSeats,
                EnrolledSeats = enrolledTotal,
                ActiveOfferedSeats = courseOffers.Count,
                TotalApplicationsCount = courseApps.Count,
                IsEnabledForAdmission = cfg.IsEnabled && c.IsActive && c.IsAdmissionOpen,
                Quotas = courseQuotas
            });
        }

        return result;
    }
}
