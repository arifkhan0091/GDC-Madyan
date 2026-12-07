using CollegeMS.Data;
using CollegeMS.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Services;

public class RecycleBinService
{
    public const int RetentionDays = 30;

    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<RecycleBinService> _logger;

    public RecycleBinService(
        AppDbContext db,
        UserManager<ApplicationUser> users,
        IWebHostEnvironment env,
        ILogger<RecycleBinService> logger)
    {
        _db = db;
        _users = users;
        _env = env;
        _logger = logger;
    }

    public async Task<(bool Ok, string? Error)> PermanentlyDeleteStudentAsync(int studentId, string actorName = "System")
    {
        var s = await _db.Students.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == studentId);
        if (s == null) return (false, "Student record not found.");

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var userId = s.UserId;
            var label = $"{s.RegistrationNo ?? s.RollNo} — {s.FullName}";

            var linkedAdmissions = await _db.Admissions.IgnoreQueryFilters()
                .Where(a => a.StudentId == studentId)
                .ToListAsync();
            foreach (var a in linkedAdmissions) a.StudentId = null;

            var fees = await _db.StudentFees.IgnoreQueryFilters()
                .Where(f => f.StudentId == studentId)
                .ToListAsync();
            var feeIds = fees.Select(f => f.Id).ToList();
            if (feeIds.Count > 0)
            {
                var payments = await _db.Payments.IgnoreQueryFilters()
                    .Where(p => feeIds.Contains(p.StudentFeeId))
                    .ToListAsync();
                _db.Payments.RemoveRange(payments);
            }
            _db.StudentFees.RemoveRange(fees);

            _db.Scholarships.RemoveRange(await _db.Scholarships.IgnoreQueryFilters().Where(x => x.StudentId == studentId).ToListAsync());
            _db.Enrollments.RemoveRange(await _db.Enrollments.IgnoreQueryFilters().Where(x => x.StudentId == studentId).ToListAsync());
            _db.Attendances.RemoveRange(await _db.Attendances.IgnoreQueryFilters().Where(x => x.StudentId == studentId).ToListAsync());
            _db.Marks.RemoveRange(await _db.Marks.IgnoreQueryFilters().Where(x => x.StudentId == studentId).ToListAsync());
            _db.Results.RemoveRange(await _db.Results.IgnoreQueryFilters().Where(x => x.StudentId == studentId).ToListAsync());
            _db.BookIssues.RemoveRange(await _db.BookIssues.IgnoreQueryFilters().Where(x => x.StudentId == studentId).ToListAsync());
            _db.SemesterPromotionStudents.RemoveRange(await _db.SemesterPromotionStudents.IgnoreQueryFilters().Where(x => x.StudentId == studentId).ToListAsync());
            _db.StudentPromotionHistories.RemoveRange(await _db.StudentPromotionHistories.IgnoreQueryFilters().Where(x => x.StudentId == studentId).ToListAsync());
            _db.StudentStatusHistories.RemoveRange(await _db.StudentStatusHistories.IgnoreQueryFilters().Where(x => x.StudentId == studentId).ToListAsync());

            s.UserId = null;
            await _db.SaveChangesAsync();

            _db.Students.Remove(s);
            _db.AuditLogs.Add(new AuditLog
            {
                UserName = actorName,
                Action = "PermanentDelete",
                Entity = "Student",
                Details = $"Permanently deleted Student #{studentId} ({label}) from database"
            });
            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            if (!string.IsNullOrEmpty(userId))
            {
                var stillLinked = await _db.Teachers.IgnoreQueryFilters().AnyAsync(t => t.UserId == userId)
                                  || await _db.Students.IgnoreQueryFilters().AnyAsync(st => st.UserId == userId);
                if (!stillLinked)
                {
                    var u = await _users.FindByIdAsync(userId);
                    if (u != null && !await _users.IsInRoleAsync(u, Roles.Admin))
                        await _users.DeleteAsync(u);
                }
            }
            return (true, null);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            _logger.LogError(ex, "Failed permanent deletion of Student {StudentId}", studentId);
            return (false, "Could not permanently delete student: " + (ex.InnerException?.Message ?? ex.Message));
        }
    }

    public async Task<(bool Ok, string? Error)> PermanentlyDeleteTeacherAsync(int teacherId, string actorName = "System")
    {
        var t = await _db.Teachers.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == teacherId);
        if (t == null) return (false, "Teacher record not found.");

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var userId = t.UserId;
            var label = $"{t.TeacherCode} — {t.FullName}";

            foreach (var d in await _db.Departments.IgnoreQueryFilters().Where(d => d.HodTeacherId == teacherId).ToListAsync())
                d.HodTeacherId = null;
            foreach (var sub in await _db.Subjects.IgnoreQueryFilters().Where(s => s.TeacherId == teacherId).ToListAsync())
                sub.TeacherId = null;
            foreach (var att in await _db.Attendances.IgnoreQueryFilters().Where(a => a.MarkedByTeacherId == teacherId).ToListAsync())
                att.MarkedByTeacherId = null;
            foreach (var es in await _db.ExamSchedules.IgnoreQueryFilters().Where(e => e.InvigilatorTeacherId == teacherId).ToListAsync())
                es.InvigilatorTeacherId = null;
            foreach (var cmp in await _db.Complaints.IgnoreQueryFilters().Where(c => c.TargetTeacherId == teacherId).ToListAsync())
                cmp.TargetTeacherId = null;

            _db.Timetables.RemoveRange(await _db.Timetables.IgnoreQueryFilters().Where(tt => tt.TeacherId == teacherId).ToListAsync());
            _db.TeacherAbsences.RemoveRange(await _db.TeacherAbsences.IgnoreQueryFilters().Where(ta => ta.TeacherId == teacherId).ToListAsync());

            t.UserId = null;
            await _db.SaveChangesAsync();

            _db.Teachers.Remove(t);
            _db.AuditLogs.Add(new AuditLog
            {
                UserName = actorName,
                Action = "PermanentDelete",
                Entity = "Teacher",
                Details = $"Permanently deleted Teacher #{teacherId} ({label}) from database"
            });
            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            if (!string.IsNullOrEmpty(userId))
            {
                var stillLinked = await _db.Teachers.IgnoreQueryFilters().AnyAsync(x => x.UserId == userId)
                                  || await _db.Students.IgnoreQueryFilters().AnyAsync(st => st.UserId == userId);
                if (!stillLinked)
                {
                    var u = await _users.FindByIdAsync(userId);
                    if (u != null && !await _users.IsInRoleAsync(u, Roles.Admin))
                        await _users.DeleteAsync(u);
                }
            }
            return (true, null);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            _logger.LogError(ex, "Failed permanent deletion of Teacher {TeacherId}", teacherId);
            return (false, "Could not permanently delete teacher: " + (ex.InnerException?.Message ?? ex.Message));
        }
    }

    public async Task<(bool Ok, string? Error)> PermanentlyDeleteAdmissionAsync(int admissionId, string actorName = "System")
    {
        var a = await _db.Admissions.IgnoreQueryFilters()
            .Include(x => x.Documents)
            .FirstOrDefaultAsync(x => x.Id == admissionId);
        if (a == null) return (false, "Admission application not found.");
        if (a.Status == AdmissionStatus.Enrolled || a.StudentId != null)
            return (false, "Cannot permanently delete an enrolled application linked to a student.");

        var docPaths = new List<string>();
        var docRoot = Path.GetFullPath(Path.Combine(_env.ContentRootPath, "App_Data", "admissions-docs"));
        foreach (var d in a.Documents)
        {
            var full = Path.GetFullPath(Path.Combine(docRoot, (d.RelativeStoragePath ?? "").Replace('/', Path.DirectorySeparatorChar)));
            if (full.StartsWith(docRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                docPaths.Add(full);
        }

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var fees = await _db.StudentFees.IgnoreQueryFilters().Where(f => f.AdmissionId == admissionId).ToListAsync();
            foreach (var f in fees) f.AdmissionId = null;

            _db.AdmissionOffers.RemoveRange(await _db.AdmissionOffers.IgnoreQueryFilters().Where(o => o.AdmissionId == admissionId).ToListAsync());
            _db.MeritListEntries.RemoveRange(await _db.MeritListEntries.IgnoreQueryFilters().Where(m => m.AdmissionId == admissionId).ToListAsync());
            _db.NotificationLogs.RemoveRange(await _db.NotificationLogs.IgnoreQueryFilters().Where(n => n.AdmissionId == admissionId).ToListAsync());
            _db.AdmissionStatusHistories.RemoveRange(await _db.AdmissionStatusHistories.IgnoreQueryFilters().Where(h => h.AdmissionId == admissionId).ToListAsync());
            _db.AdmissionDocuments.RemoveRange(await _db.AdmissionDocuments.IgnoreQueryFilters().Where(d => d.AdmissionId == admissionId).ToListAsync());

            _db.Admissions.Remove(a);
            _db.AuditLogs.Add(new AuditLog
            {
                UserName = actorName,
                Action = "PermanentDelete",
                Entity = "Admission",
                Details = $"Permanently deleted Admission #{admissionId} ({a.ApplicationNo} — {a.ApplicantName}) from database"
            });
            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            foreach (var p in docPaths)
            {
                try { if (File.Exists(p)) File.Delete(p); } catch { }
            }
            return (true, null);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            _logger.LogError(ex, "Failed permanent deletion of Admission {AdmissionId}", admissionId);
            return (false, "Could not permanently delete admission: " + (ex.InnerException?.Message ?? ex.Message));
        }
    }

    public async Task<int> PurgeExpiredAsync(CancellationToken ct = default)
    {
        var cutoff = DateTime.UtcNow.AddDays(-RetentionDays);
        int purged = 0;

        var expiredStudentIds = await _db.Students.IgnoreQueryFilters()
            .Where(s => s.IsDeleted && s.DeletedAt != null && s.DeletedAt <= cutoff)
            .Select(s => s.Id)
            .ToListAsync(ct);

        foreach (var sid in expiredStudentIds)
        {
            var (ok, _) = await PermanentlyDeleteStudentAsync(sid, "System (30-Day Auto Purge)");
            if (ok) purged++;
        }

        var expiredTeacherIds = await _db.Teachers.IgnoreQueryFilters()
            .Where(t => t.IsDeleted && t.DeletedAt != null && t.DeletedAt <= cutoff)
            .Select(t => t.Id)
            .ToListAsync(ct);

        foreach (var tid in expiredTeacherIds)
        {
            var (ok, _) = await PermanentlyDeleteTeacherAsync(tid, "System (30-Day Auto Purge)");
            if (ok) purged++;
        }

        return purged;
    }
}

public class RecycleBinCleanupService : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<RecycleBinCleanupService> _logger;

    public RecycleBinCleanupService(IServiceScopeFactory scopes, ILogger<RecycleBinCleanupService> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromHours(6));
        do
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var svc = scope.ServiceProvider.GetRequiredService<RecycleBinService>();
                var purged = await svc.PurgeExpiredAsync(stoppingToken);
                if (purged > 0)
                    _logger.LogInformation("RecycleBinCleanupService permanently purged {Count} expired record(s).", purged);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "RecycleBinCleanupService failed during scheduled purge.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
