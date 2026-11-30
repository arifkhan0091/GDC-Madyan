using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Services;

public sealed class ExamCalendarService
{
    private readonly AppDbContext _db;
    public ExamCalendarService(AppDbContext db) => _db = db;

    public async Task<ExamCalendarVm> BuildAsync(string area, string controller, int? examinationId = null, int? departmentId = null, bool isHod = false)
    {
        var exams = await _db.Examinations.AsNoTracking()
            .Include(x => x.Course)
            .OrderByDescending(x => x.StartDate)
            .ThenBy(x => x.Name)
            .ToListAsync();

        var selectedExam = examinationId.HasValue
            ? exams.FirstOrDefault(x => x.Id == examinationId.Value) ?? exams.FirstOrDefault()
            : exams.FirstOrDefault();
        var selectedExamId = selectedExam?.Id;

        var allDepartments = await _db.Departments.AsNoTracking()
            .OrderBy(x => x.Name)
            .ToListAsync();
        var departments = isHod && departmentId.HasValue
            ? allDepartments.Where(d => d.Id == departmentId.Value).ToList()
            : allDepartments;

        var examSchedules = selectedExamId.HasValue
            ? await _db.ExamSchedules.AsNoTracking()
                .Include(x => x.Examination)
                .Include(x => x.Subject!).ThenInclude(x => x.Course!).ThenInclude(x => x.Department)
                .Include(x => x.Subject!).ThenInclude(x => x.Semester)
                .Include(x => x.Classroom)
                .Include(x => x.Invigilator)
                .Where(x => x.ExaminationId == selectedExamId.Value)
                .OrderBy(x => x.Date)
                .ThenBy(x => x.StartTime)
                .ThenBy(x => x.Subject!.Semester!.Number)
                .ToListAsync()
            : new List<ExamSchedule>();

        var allScheduledPairs = await _db.ExamSchedules.AsNoTracking()
            .Select(x => new { x.ExaminationId, x.SubjectId })
            .Distinct()
            .ToListAsync();
        var allScheduledKeys = allScheduledPairs.Select(x => $"{x.ExaminationId}:{x.SubjectId}").ToList();

        var allExamRawSchedules = await _db.ExamSchedules.AsNoTracking()
            .Include(x => x.Examination)
            .Include(x => x.Subject!).ThenInclude(x => x.Course!).ThenInclude(x => x.Department)
            .Where(x => x.Examination != null && x.Subject != null && x.Subject.Course != null && x.Subject.Course.Department != null
                && (!isHod || !departmentId.HasValue || x.Subject.Course.DepartmentId == departmentId.Value))
            .ToListAsync();

        var allExamDeptStatuses = allExamRawSchedules
            .GroupBy(x => new { x.ExaminationId, DepartmentId = x.Subject!.Course!.DepartmentId })
            .Select(g =>
            {
                var first = g.First();
                var creator = g.OrderBy(p => p.CreatedAt).FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.CreatedByRole))
                              ?? g.OrderBy(p => p.CreatedAt).First();
                var announcer = g.Where(p => p.IsAnnounced).OrderByDescending(p => p.AnnouncedAt).FirstOrDefault();
                return new DepartmentScheduleStatusVm
                {
                    DepartmentId = g.Key.DepartmentId,
                    DepartmentName = first.Subject!.Course!.Department!.Name,
                    DepartmentCode = first.Subject.Course.Department.Code,
                    ExaminationId = g.Key.ExaminationId,
                    ExaminationName = first.Examination?.Name ?? "",
                    ExaminationStartDate = first.Examination?.StartDate ?? default,
                    PaperCount = g.Count(),
                    AnnouncedCount = g.Count(p => p.IsAnnounced),
                    CreatedByName = creator.CreatedByName,
                    CreatedByRole = creator.CreatedByRole ?? "Staff",
                    CreatedAt = creator.CreatedAt,
                    AnnouncedByName = announcer?.AnnouncedByName,
                    AnnouncedByRole = announcer?.AnnouncedByRole,
                    AnnouncedAt = announcer?.AnnouncedAt
                };
            }).ToList();

        var byDept = examSchedules
            .Where(x => x.Subject?.Course != null)
            .GroupBy(x => x.Subject!.Course!.DepartmentId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var deptStatuses = departments.Select(d =>
        {
            var papers = byDept.GetValueOrDefault(d.Id) ?? new List<ExamSchedule>();
            var creator = papers.OrderBy(p => p.CreatedAt).FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.CreatedByRole))
                          ?? papers.OrderBy(p => p.CreatedAt).FirstOrDefault();
            var announcer = papers.Where(p => p.IsAnnounced).OrderByDescending(p => p.AnnouncedAt).FirstOrDefault();
            return new DepartmentScheduleStatusVm
            {
                DepartmentId = d.Id,
                DepartmentName = d.Name,
                DepartmentCode = d.Code,
                ExaminationId = selectedExamId ?? 0,
                ExaminationName = selectedExam?.Name ?? "",
                ExaminationStartDate = selectedExam?.StartDate ?? default,
                PaperCount = papers.Count,
                AnnouncedCount = papers.Count(p => p.IsAnnounced),
                CreatedByName = creator?.CreatedByName,
                CreatedByRole = creator?.CreatedByRole ?? (papers.Count > 0 ? "Staff" : null),
                CreatedAt = creator?.CreatedAt,
                AnnouncedByName = announcer?.AnnouncedByName,
                AnnouncedByRole = announcer?.AnnouncedByRole,
                AnnouncedAt = announcer?.AnnouncedAt
            };
        }).ToList();

        var visibleSchedules = departmentId.HasValue
            ? examSchedules.Where(x => x.Subject?.Course?.DepartmentId == departmentId.Value).ToList()
            : new List<ExamSchedule>();

        var allCoursesQuery = _db.Courses.AsNoTracking().OrderBy(x => x.Name).AsQueryable();
        if (isHod && departmentId.HasValue) allCoursesQuery = allCoursesQuery.Where(x => x.DepartmentId == departmentId.Value);
        var allCourses = await allCoursesQuery.ToListAsync();

        var allSubjectsQuery = _db.Subjects.AsNoTracking()
            .Include(x => x.Course)
            .Include(x => x.Semester)
            .Where(x => x.SemesterId != null)
            .OrderBy(x => x.Course!.Name).ThenBy(x => x.Semester!.Number).ThenBy(x => x.Name)
            .AsQueryable();
        if (isHod && departmentId.HasValue) allSubjectsQuery = allSubjectsQuery.Where(x => x.Course!.DepartmentId == departmentId.Value);
        var allSubjects = await allSubjectsQuery.ToListAsync();

        var allTeachersQuery = _db.Teachers.AsNoTracking()
            .Include(x => x.Department)
            .Where(x => x.Status == PersonStatus.Active)
            .OrderBy(x => x.FullName)
            .AsQueryable();
        if (isHod && departmentId.HasValue) allTeachersQuery = allTeachersQuery.Where(x => x.DepartmentId == departmentId.Value);
        var allTeachers = await allTeachersQuery.ToListAsync();

        var filteredCourses = departmentId.HasValue ? allCourses.Where(x => x.DepartmentId == departmentId.Value).ToList() : allCourses;
        var filteredSubjects = departmentId.HasValue ? allSubjects.Where(x => x.Course?.DepartmentId == departmentId.Value).ToList() : allSubjects;
        var filteredTeachers = departmentId.HasValue ? allTeachers.Where(x => x.DepartmentId == departmentId.Value).ToList() : allTeachers;

        var scheduledIdsForSelectedExam = examSchedules.Select(x => x.SubjectId).ToHashSet();
        var unscheduledCount = departmentId.HasValue && selectedExam != null
            ? filteredSubjects.Count(s =>
                (selectedExam.CourseId == null || s.CourseId == selectedExam.CourseId)
                && (selectedExam.SemesterId == null || s.SemesterId == selectedExam.SemesterId)
                && !scheduledIdsForSelectedExam.Contains(s.Id))
            : 0;

        return new ExamCalendarVm
        {
            Area = area,
            Controller = controller,
            IsHod = isHod,
            ExaminationId = selectedExamId,
            DepartmentId = departmentId,
            Days = visibleSchedules.GroupBy(x => x.Date).Select(g => new ExamCalendarDayVm { Date = g.Key, Papers = g.ToList() }).OrderBy(x => x.Date).ToList(),
            Examinations = exams,
            Sessions = await _db.AcademicSessions.AsNoTracking().OrderByDescending(s => s.StartDate).ToListAsync(),
            Departments = departments,
            Courses = filteredCourses,
            Subjects = filteredSubjects,
            Teachers = filteredTeachers,
            AllCourses = allCourses,
            AllSubjects = allSubjects,
            AllTeachers = allTeachers,
            DepartmentStatuses = deptStatuses,
            AllExamDeptStatuses = allExamDeptStatuses,
            CurrentDeptStatus = departmentId.HasValue ? deptStatuses.FirstOrDefault(x => x.DepartmentId == departmentId.Value) : null,
            AllScheduledKeys = allScheduledKeys,
            UnscheduledSubjectCount = unscheduledCount,
            Classrooms = await _db.Classrooms.AsNoTracking().OrderBy(x => x.Name).ToListAsync(),
            Semesters = await _db.Semesters.AsNoTracking().OrderBy(x => x.Number).ToListAsync()
        };
    }
}
