using CollegeMS.Data;
using CollegeMS.Models;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Services;

/// <summary>Resolves teacher-targeted student notices without broad role-wide delivery.</summary>
public sealed class NoticeAudienceService
{
    private readonly AppDbContext _db;
    public NoticeAudienceService(AppDbContext db) => _db = db;

    public async Task<List<string>> StudentUserIdsForNoticeAsync(Notice notice)
    {
        var q = _db.Students.AsNoTracking().Where(s => s.UserId != null && s.Status == PersonStatus.Active);

        if (notice.DepartmentId.HasValue)
            q = q.Where(s => s.DepartmentId == notice.DepartmentId.Value);
        if (notice.SemesterId.HasValue)
            q = q.Where(s => s.SemesterId == notice.SemesterId.Value);

        if (!string.IsNullOrWhiteSpace(notice.CreatedByUserId))
        {
            var teacher = await _db.Teachers.AsNoTracking().FirstOrDefaultAsync(t => t.UserId == notice.CreatedByUserId);
            if (teacher != null)
            {
                // Scope to teacher's taught departments when notice didn't pick a specific department
                var deptIds = await _db.Subjects.AsNoTracking()
                    .Where(sub => sub.TeacherId == teacher.Id && sub.Course != null)
                    .Select(sub => sub.Course!.DepartmentId)
                    .Union(_db.Timetables.AsNoTracking()
                        .Where(tt => tt.TeacherId == teacher.Id && tt.Subject != null && tt.Subject.Course != null)
                        .Select(tt => tt.Subject!.Course!.DepartmentId))
                    .ToListAsync();
                if (!deptIds.Contains(teacher.DepartmentId)) deptIds.Add(teacher.DepartmentId);

                if (notice.DepartmentId.HasValue)
                {
                    // Teacher explicitly picked a department (+ optional semester, or All Semesters of that department)
                    q = q.Where(s => s.DepartmentId == notice.DepartmentId.Value);
                }
                else
                {
                    // Teacher picked All My Departments (+ optional semester)
                    q = q.Where(s => deptIds.Contains(s.DepartmentId));
                }
            }
        }

        return await q.Select(s => s.UserId!).Distinct().ToListAsync();
    }

    public async Task<List<string>> StudentUserIdsForTeacherAsync(string? teacherUserId)
    {
        if (string.IsNullOrWhiteSpace(teacherUserId)) return new();
        return await StudentUserIdsForNoticeAsync(new Notice { CreatedByUserId = teacherUserId, Audience = Audience.Students });
    }

    public async Task<bool> CanStudentSeeAsync(Notice notice, Student student)
    {
        if (notice.DepartmentId.HasValue && student.DepartmentId != notice.DepartmentId.Value)
            return false;
        if (notice.SemesterId.HasValue && student.SemesterId != notice.SemesterId.Value)
            return false;

        if (notice.Audience == Audience.Everyone) return true;
        if (notice.Audience != Audience.Students) return false;
        if (string.IsNullOrWhiteSpace(notice.CreatedByUserId)) return true;

        var teacher = await _db.Teachers.AsNoTracking().FirstOrDefaultAsync(t => t.UserId == notice.CreatedByUserId);
        if (teacher == null) return true;

        // If teacher explicitly targeted a department (and optional semester), already matched above
        if (notice.DepartmentId.HasValue) return true;

        // Otherwise check if student belongs to any department taught by this teacher
        if (student.DepartmentId == teacher.DepartmentId) return true;
        return await _db.Subjects.AnyAsync(sub => sub.TeacherId == teacher.Id && sub.Course!.DepartmentId == student.DepartmentId)
            || await _db.Timetables.AnyAsync(tt => tt.TeacherId == teacher.Id && tt.Subject!.Course!.DepartmentId == student.DepartmentId);
    }

    public async Task<List<Notice>> VisibleForStudentAsync(IEnumerable<Notice> notices, Student student)
    {
        var result = new List<Notice>();
        foreach (var notice in notices)
            if (await CanStudentSeeAsync(notice, student)) result.Add(notice);
        return result;
    }
}
