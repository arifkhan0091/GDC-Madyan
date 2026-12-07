using CollegeMS.Data;
using CollegeMS.Models;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Services;

/// <summary>Resolves role-aware student notice audience: Admin (all or selected dept), HOD (own dept only), Teacher (only students in classes taught by that teacher).</summary>
public sealed class NoticeAudienceService
{
    private readonly AppDbContext _db;
    public NoticeAudienceService(AppDbContext db) => _db = db;

    private enum NoticeSenderScope { Admin, Hod, Teacher }

    private async Task<(NoticeSenderScope Scope, int? HodDeptId, int? TeacherId)> ResolveSenderScopeAsync(Notice notice)
    {
        var label = notice.CreatedByName ?? "";
        if (label.EndsWith("(Admin)", StringComparison.OrdinalIgnoreCase))
            return (NoticeSenderScope.Admin, null, null);

        int? teacherId = null;
        int? hodDeptId = notice.DepartmentId;

        if (!string.IsNullOrWhiteSpace(notice.CreatedByUserId))
        {
            var isAdmin = await _db.UserRoles.AsNoTracking()
                .Join(_db.Roles.AsNoTracking().Where(r => r.Name == Roles.Admin), ur => ur.RoleId, r => r.Id, (ur, r) => ur.UserId)
                .AnyAsync(uid => uid == notice.CreatedByUserId);
            if (isAdmin && !label.EndsWith("(HOD)", StringComparison.OrdinalIgnoreCase) && !label.EndsWith("(Teacher)", StringComparison.OrdinalIgnoreCase))
                return (NoticeSenderScope.Admin, null, null);

            var teacher = await _db.Teachers.AsNoTracking()
                .FirstOrDefaultAsync(t => t.UserId == notice.CreatedByUserId);
            teacherId = teacher?.Id;

            if (label.EndsWith("(Teacher)", StringComparison.OrdinalIgnoreCase))
                return (NoticeSenderScope.Teacher, null, teacherId);

            var isHod = label.EndsWith("(HOD)", StringComparison.OrdinalIgnoreCase) || await _db.UserRoles.AsNoTracking()
                .Join(_db.Roles.AsNoTracking().Where(r => r.Name == Roles.HOD), ur => ur.RoleId, r => r.Id, (ur, r) => ur.UserId)
                .AnyAsync(uid => uid == notice.CreatedByUserId);

            if (isHod)
            {
                if (!hodDeptId.HasValue)
                {
                    var dId = await _db.Departments.AsNoTracking()
                        .Where(d => d.HodTeacher != null && d.HodTeacher.UserId == notice.CreatedByUserId)
                        .Select(d => d.Id)
                        .FirstOrDefaultAsync();
                    hodDeptId = dId != 0 ? dId : teacher?.DepartmentId;
                }
                return (NoticeSenderScope.Hod, hodDeptId, teacherId);
            }

            if (teacherId.HasValue)
                return (NoticeSenderScope.Teacher, null, teacherId);
        }

        if (label.EndsWith("(HOD)", StringComparison.OrdinalIgnoreCase))
            return (NoticeSenderScope.Hod, hodDeptId, null);
        if (label.EndsWith("(Teacher)", StringComparison.OrdinalIgnoreCase))
            return (NoticeSenderScope.Teacher, null, null);

        return (NoticeSenderScope.Admin, null, null);
    }

    private IQueryable<Student> FilterStudentsForTeacherClasses(IQueryable<Student> q, int teacherId)
    {
        // Students taking a class with this teacher in their current semester:
        // 1) Assigned subject matching student's course & current semester (and section if timetable restricts sections),
        // 2) Timetable entry taught by this teacher matching student's course, current semester & section, or
        // 3) Current-semester enrollment in a subject taught by this teacher.
        return q.Where(s =>
            _db.Subjects.Any(sub =>
                sub.TeacherId == teacherId
                && sub.CourseId == s.CourseId
                && (sub.SemesterId == null || s.SemesterId == null || sub.SemesterId == s.SemesterId)
                && (s.SectionId == null
                    || !_db.Timetables.Any(tt => tt.SubjectId == sub.Id && tt.SectionId != null)
                    || _db.Timetables.Any(tt => tt.SubjectId == sub.Id && tt.TeacherId == teacherId && (tt.SectionId == null || tt.SectionId == s.SectionId))))
            || _db.Timetables.Any(tt =>
                tt.TeacherId == teacherId
                && tt.Subject != null
                && tt.Subject.CourseId == s.CourseId
                && (tt.Subject.SemesterId == null || s.SemesterId == null || tt.Subject.SemesterId == s.SemesterId)
                && (tt.SectionId == null || s.SectionId == null || tt.SectionId == s.SectionId))
            || _db.Enrollments.Any(en =>
                en.StudentId == s.Id
                && en.Subject != null
                && (en.Subject.SemesterId == null || s.SemesterId == null || en.Subject.SemesterId == s.SemesterId)
                && (en.Subject.TeacherId == teacherId
                    || _db.Timetables.Any(tt => tt.SubjectId == en.SubjectId && tt.TeacherId == teacherId && (tt.SectionId == null || s.SectionId == null || tt.SectionId == s.SectionId)))));
    }

    public async Task<List<string>> StudentUserIdsForNoticeAsync(Notice notice)
    {
        if (notice.Audience != Audience.Everyone && notice.Audience != Audience.Students)
            return new List<string>();

        var q = _db.Students.AsNoTracking().Where(s => s.UserId != null && s.Status == PersonStatus.Active);

        if (notice.DepartmentId.HasValue)
            q = q.Where(s => s.DepartmentId == notice.DepartmentId.Value);
        if (notice.SemesterId.HasValue)
            q = q.Where(s => s.SemesterId == notice.SemesterId.Value);

        var (scope, hodDeptId, teacherId) = await ResolveSenderScopeAsync(notice);
        if (scope == NoticeSenderScope.Hod)
        {
            if (!hodDeptId.HasValue || hodDeptId.Value <= 0)
                return new List<string>();
            q = q.Where(s => s.DepartmentId == hodDeptId.Value);
        }
        else if (scope == NoticeSenderScope.Teacher)
        {
            if (!teacherId.HasValue)
                return new List<string>();
            q = FilterStudentsForTeacherClasses(q, teacherId.Value);
        }

        return await q.Select(s => s.UserId!).Distinct().ToListAsync();
    }

    public async Task<List<string>> StudentUserIdsForTeacherAsync(string? teacherUserId)
    {
        if (string.IsNullOrWhiteSpace(teacherUserId)) return new();
        return await StudentUserIdsForNoticeAsync(new Notice { CreatedByUserId = teacherUserId, CreatedByName = "(Teacher)", Audience = Audience.Students });
    }

    public async Task<bool> CanStudentSeeAsync(Notice notice, Student student)
    {
        if (notice.Audience != Audience.Everyone && notice.Audience != Audience.Students)
            return false;
        if (notice.DepartmentId.HasValue && student.DepartmentId != notice.DepartmentId.Value)
            return false;
        if (notice.SemesterId.HasValue && student.SemesterId != notice.SemesterId.Value)
            return false;

        var (scope, hodDeptId, teacherId) = await ResolveSenderScopeAsync(notice);
        if (scope == NoticeSenderScope.Admin)
            return true;

        if (scope == NoticeSenderScope.Hod)
            return hodDeptId.HasValue && hodDeptId.Value > 0 && student.DepartmentId == hodDeptId.Value;

        if (!teacherId.HasValue)
            return false;

        return await FilterStudentsForTeacherClasses(
            _db.Students.AsNoTracking().Where(s => s.Id == student.Id),
            teacherId.Value).AnyAsync();
    }

    public async Task<List<Notice>> VisibleForStudentAsync(IEnumerable<Notice> notices, Student student)
    {
        var result = new List<Notice>();
        foreach (var notice in notices)
            if (await CanStudentSeeAsync(notice, student)) result.Add(notice);
        return result;
    }
}
