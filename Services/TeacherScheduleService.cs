using CollegeMS.Data;
using CollegeMS.Models;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Services;

public class TeacherScheduleService
{
    private readonly AppDbContext _db;
    public TeacherScheduleService(AppDbContext db) => _db = db;

    public async Task<TeacherScheduleVm?> GetTeacherScheduleAsync(int teacherId, string area, string? day = null, int? departmentId = null)
    {
        var teacherQuery = _db.Teachers.AsNoTracking().Include(t => t.Department).Where(t => t.Id == teacherId);
        List<int>? deptTeacherIds = null;
        if (departmentId != null)
        {
            deptTeacherIds = await Controllers.TeacherDepartmentHelper.GetTeacherIdsForDepartmentAsync(_db, departmentId.Value);
            teacherQuery = teacherQuery.Where(t => deptTeacherIds.Contains(t.Id));
        }
        var teacher = await teacherQuery.FirstOrDefaultAsync();
        if (teacher == null) return null;

        // 1. All active subject assignments for this teacher.
        // If departmentId is specified (HOD viewing), scope strictly to subjects belonging to that department!
        var assignedSubjectsQuery = _db.Subjects.AsNoTracking().Where(s => s.TeacherId == teacherId);
        if (departmentId != null)
            assignedSubjectsQuery = assignedSubjectsQuery.Where(s => s.Course != null && s.Course.DepartmentId == departmentId.Value);
        var assignedSubjectIds = await assignedSubjectsQuery.Select(s => s.Id).ToListAsync();

        var ttQuery = _db.Timetables.AsNoTracking()
            .Include(t => t.Subject).ThenInclude(s => s!.Course).ThenInclude(c => c!.Department)
            .Include(t => t.Subject).ThenInclude(s => s!.Semester)
            .Include(t => t.Section)
            .Include(t => t.Classroom)
            .Where(t => t.Subject != null && ((t.TeacherId == teacherId && (t.Subject.TeacherId == null || t.Subject.TeacherId == teacherId))
                        || assignedSubjectIds.Contains(t.SubjectId)));
        if (departmentId != null)
            ttQuery = ttQuery.Where(t => t.Subject != null && t.Subject.Course != null && t.Subject.Course.DepartmentId == departmentId.Value);

        var ttRows = await ttQuery
            .OrderBy(t => t.StartTime).ThenBy(t => t.Period)
            .ToListAsync();

        // 2. Direct Subject assignments where Subject.TeacherId == teacherId
        var directSubsQuery = _db.Subjects.AsNoTracking()
            .Include(s => s.Course).ThenInclude(c => c!.Department)
            .Include(s => s.Semester)
            .Where(s => s.TeacherId == teacherId);
        if (departmentId != null)
            directSubsQuery = directSubsQuery.Where(s => s.Course != null && s.Course.DepartmentId == departmentId.Value);
        var directSubs = await directSubsQuery.ToListAsync();

        // Collect all distinct subject IDs
        var subjectMap = new Dictionary<int, Subject>();
        foreach (var s in directSubs) subjectMap[s.Id] = s;
        foreach (var t in ttRows)
        {
            if (t.Subject != null && !subjectMap.ContainsKey(t.SubjectId))
            {
                subjectMap[t.SubjectId] = t.Subject;
            }
        }

        var assignedItems = new List<TeacherAssignedSubjectItem>();
        foreach (var s in subjectMap.Values.OrderBy(x => x.Code))
        {
            var slotsForSub = ttRows.Where(t => t.SubjectId == s.Id).ToList();
            var sections = slotsForSub.Where(t => t.Section != null).Select(t => t.Section!.Name).Distinct().ToList();
            var slotStrings = slotsForSub.Select(t => 
                $"{t.Day} · Period {t.Period} ({t.StartTime:HH:mm} - {t.EndTime:HH:mm})" +
                (t.Section != null ? $" · Sec: {t.Section.Name}" : "") +
                (t.Classroom != null ? $" · Room: {t.Classroom.Name}" : "")
            ).ToList();

            assignedItems.Add(new TeacherAssignedSubjectItem
            {
                SubjectId = s.Id,
                Code = s.Code,
                Name = s.Name,
                CreditHours = s.CreditHours,
                CourseName = s.Course?.Name ?? "-",
                SemesterName = s.Semester?.Name ?? (s.SemesterId != null ? $"Semester {s.SemesterId}" : "-"),
                Sections = sections,
                WeeklyClassesCount = slotsForSub.Count,
                ScheduleSlots = slotStrings
            });
        }

        // 3. Group by Day
        var weekDays = new List<DayOfWeek> { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday };
        if (ttRows.Any(t => t.Day == DayOfWeek.Sunday)) weekDays.Add(DayOfWeek.Sunday);

        var today = DateTime.Today.DayOfWeek;
        var dayGroups = new List<TeacherScheduleDayGroup>();
        foreach (var d in weekDays)
        {
            dayGroups.Add(new TeacherScheduleDayGroup
            {
                Day = d,
                IsToday = d == today,
                Classes = ttRows.Where(t => t.Day == d).OrderBy(t => t.StartTime).ThenBy(t => t.Period).ToList()
            });
        }

        var selectedDay = Enum.TryParse<DayOfWeek>(day, true, out var parsedDay) && weekDays.Contains(parsedDay)
            ? parsedDay
            : (dayGroups.FirstOrDefault(g => g.Day == today && g.Classes.Count > 0)?.Day
               ?? dayGroups.FirstOrDefault(g => g.Classes.Count > 0)?.Day
               ?? (weekDays.Contains(today) ? today : DayOfWeek.Monday));

        // 4. All teachers dropdown for quick navigation
        var allTeachersQ = _db.Teachers.AsNoTracking().AsQueryable();
        if (departmentId != null && deptTeacherIds != null)
            allTeachersQ = allTeachersQ.Where(t => deptTeacherIds.Contains(t.Id));

        var allTeachers = await allTeachersQ.OrderBy(t => t.FullName)
            .Select(t => new SelectListItem($"{t.FullName} ({t.Designation ?? "Teacher"})", t.Id.ToString(), t.Id == teacherId))
            .ToListAsync();

        var teachingDepts = subjectMap.Values
            .Select(s => s.Course?.Department?.Name)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (departmentId == null)
        {
            var allDeptIds = await Controllers.TeacherDepartmentHelper.GetDepartmentIdsForTeacherAsync(_db, teacherId);
            if (allDeptIds.Count > 0)
            {
                var allDeptNames = await _db.Departments.AsNoTracking()
                    .Where(d => d.IsActive && allDeptIds.Contains(d.Id))
                    .Select(d => d.Name)
                    .ToListAsync();
                foreach (var dn in allDeptNames)
                {
                    if (!teachingDepts.Contains(dn, StringComparer.OrdinalIgnoreCase))
                        teachingDepts.Add(dn);
                }
            }
        }
        teachingDepts = teachingDepts
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n)
            .ToList();
        if (teachingDepts.Count == 0 && departmentId != null)
        {
            var hodDeptName = await _db.Departments.AsNoTracking().Where(d => d.Id == departmentId.Value).Select(d => d.Name).FirstOrDefaultAsync();
            if (!string.IsNullOrWhiteSpace(hodDeptName)) teachingDepts.Add(hodDeptName);
        }
        if (teachingDepts.Count == 0 && !string.IsNullOrWhiteSpace(teacher.Department?.Name))
            teachingDepts.Add(teacher.Department.Name);

        return new TeacherScheduleVm
        {
            Teacher = teacher,
            Area = area,
            Controller = "Subjects",
            BackUrl = $"/{area}/Teachers",
            Subjects = assignedItems,
            Days = dayGroups,
            SelectedDay = selectedDay,
            AllTeachers = allTeachers,
            TeachingDepartments = teachingDepts,
            CanManage = true
        };
    }
}
