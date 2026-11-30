using CollegeMS.Models;
using CollegeMS.Services;

namespace CollegeMS.ViewModels;

public sealed class ExamCalendarDayVm
{
    public DateOnly Date { get; set; }
    public List<ExamSchedule> Papers { get; set; } = new();
}

public sealed class DepartmentScheduleStatusVm
{
    public int DepartmentId { get; set; }
    public string DepartmentName { get; set; } = "";
    public string DepartmentCode { get; set; } = "";
    public int ExaminationId { get; set; }
    public string ExaminationName { get; set; } = "";
    public DateOnly ExaminationStartDate { get; set; }
    public int PaperCount { get; set; }
    public int AnnouncedCount { get; set; }
    public bool HasSchedule => PaperCount > 0;
    public bool IsFullyAnnounced => PaperCount > 0 && AnnouncedCount == PaperCount;
    public bool HasUnannouncedPapers => PaperCount > 0 && AnnouncedCount < PaperCount;
    public string? CreatedByName { get; set; }
    public string? CreatedByRole { get; set; }
    public DateTime? CreatedAt { get; set; }
    public string? AnnouncedByName { get; set; }
    public string? AnnouncedByRole { get; set; }
    public DateTime? AnnouncedAt { get; set; }
}

public sealed class ExamCalendarVm
{
    public string Area { get; set; } = "Admin";
    public string Controller { get; set; } = "ExamSchedules";
    public bool IsHod { get; set; }
    public bool RequireDepartmentSelection => !IsHod && !DepartmentId.HasValue;
    public List<ExamCalendarDayVm> Days { get; set; } = new();
    public List<Examination> Examinations { get; set; } = new();
    public List<Department> Departments { get; set; } = new();
    public List<Course> Courses { get; set; } = new();
    public List<Subject> Subjects { get; set; } = new();
    public List<Classroom> Classrooms { get; set; } = new();
    public List<Teacher> Teachers { get; set; } = new();
    public List<Semester> Semesters { get; set; } = new();
    public List<AcademicSession> Sessions { get; set; } = new();
    public List<Course> AllCourses { get; set; } = new();
    public List<Subject> AllSubjects { get; set; } = new();
    public List<Teacher> AllTeachers { get; set; } = new();
    public List<DepartmentScheduleStatusVm> DepartmentStatuses { get; set; } = new();
    public List<DepartmentScheduleStatusVm> AllExamDeptStatuses { get; set; } = new();
    public DepartmentScheduleStatusVm? CurrentDeptStatus { get; set; }
    public List<string> AllScheduledKeys { get; set; } = new();
    public int UnscheduledSubjectCount { get; set; }
    public int? ExaminationId { get; set; }
    public int? DepartmentId { get; set; }
    public int TotalPapers => Days.Sum(x => x.Papers.Count);
}

public sealed class ExamBulkGridVm
{
    public string Area { get; set; } = "Admin";
    public string Controller { get; set; } = "ExamSchedules";
    public int? ExaminationId { get; set; }
    public int? SelectedDepartmentId { get; set; }
    public bool ExamFixed { get; set; }
    public string ExamName { get; set; } = "";
    public bool StartOpen { get; set; }
    public string RedirectUrl { get; set; } = "";
    public List<object> Exams { get; set; } = new();
    public List<object> Departments { get; set; } = new();
    public List<object> Courses { get; set; } = new();
    public List<object> Sessions { get; set; } = new();
    public List<object> Semesters { get; set; } = new();
    public List<object> Subjects { get; set; } = new();
    public List<object> Teachers { get; set; } = new();
    public List<object> Classrooms { get; set; } = new();
    public List<string> Scheduled { get; set; } = new();   // "examId:subjectId"
    public List<object> DeptStatuses { get; set; } = new();

    public static string CleanSemName(string? name, int num)
    {
        if (string.IsNullOrWhiteSpace(name)) return $"Semester {num}";
        var t = name.Trim();
        if (t.StartsWith("Semester", StringComparison.OrdinalIgnoreCase)) return t;
        return $"Semester {num} · {t}";
    }

    static object Exam(Examination e) => new { e.Id, e.Name, Start = e.StartDate.ToString("yyyy-MM-dd"), End = e.EndDate.ToString("yyyy-MM-dd"), e.DepartmentId, e.CourseId, e.SemesterId };
    static object Sub(Subject s) => new
    {
        s.Id,
        s.Name,
        s.Code,
        DepartmentId = s.Course?.DepartmentId,
        s.CourseId,
        s.SemesterId,
        s.TeacherId,
        SemNumber = s.Semester?.Number,
        SessionId = s.Semester?.AcademicSessionId,
        IsLab = (s.Code != null && s.Code.EndsWith("L", StringComparison.OrdinalIgnoreCase)) || (s.Name != null && s.Name.Contains("Lab", StringComparison.OrdinalIgnoreCase))
    };
    static object Room(Classroom c) => new { c.Id, c.Name, c.Capacity };
    static object DeptStatus(DepartmentScheduleStatusVm d) => new
    {
        ExamId = d.ExaminationId,
        d.DepartmentId,
        d.DepartmentName,
        d.PaperCount,
        CreatedByRole = d.CreatedByRole ?? "Staff",
        CreatedByName = d.CreatedByName ?? "",
        d.IsFullyAnnounced
    };

    public static ExamBulkGridVm FromCalendar(ExamCalendarVm m, string redirectTemplate)
    {
        var courses = m.DepartmentId.HasValue ? m.Courses : m.AllCourses;
        var subjects = m.DepartmentId.HasValue ? m.Subjects : m.AllSubjects;
        var teachers = m.DepartmentId.HasValue ? m.Teachers : m.AllTeachers;
        var deptHodMap = m.Departments.Where(d => d.HodTeacherId.HasValue).ToDictionary(d => d.Id, d => d.HodTeacherId!.Value);
        return new()
        {
            Area = m.Area,
            Controller = m.Controller,
            ExaminationId = m.ExaminationId ?? m.Examinations.FirstOrDefault()?.Id,
            SelectedDepartmentId = m.DepartmentId,
            RedirectUrl = redirectTemplate,
            Exams = m.Examinations.Select(Exam).ToList(),
            Sessions = m.Sessions.Select(s => (object)new { s.Id, s.Name, s.IsCurrent }).ToList(),
            Semesters = m.Semesters.Select(x => (object)new { x.Id, Name = CleanSemName(x.Name, x.Number), x.Number, SessionId = x.AcademicSessionId }).ToList(),
            Departments = m.Departments.Where(d => !m.DepartmentId.HasValue || d.Id == m.DepartmentId.Value).Select(d => (object)new { d.Id, d.Name, d.Code, HodTeacherId = deptHodMap.GetValueOrDefault(d.Id, 0) }).ToList(),
            Courses = courses.Select(c => (object)new { c.Id, c.Name, c.Code, c.DepartmentId }).ToList(),
            Subjects = subjects.Select(Sub).ToList(),
            Teachers = teachers.Select(t => (object)new
            {
                t.Id,
                Name = t.FullName + (deptHodMap.TryGetValue(t.DepartmentId, out var hId) && hId == t.Id ? " (HOD)" : ""),
                t.DepartmentId,
                IsHod = deptHodMap.TryGetValue(t.DepartmentId, out var hid) && hid == t.Id
            }).ToList(),
            Classrooms = m.Classrooms.Select(Room).ToList(),
            Scheduled = m.AllScheduledKeys,
            DeptStatuses = (m.AllExamDeptStatuses.Count > 0 ? m.AllExamDeptStatuses : m.DepartmentStatuses).Where(x => x.HasSchedule).Select(DeptStatus).ToList()
        };
    }

    public static ExamBulkGridVm FromPlanner(ExaminationPlannerVm m, string redirectUrl)
    {
        var deptId = m.Filters.DepartmentId;
        var depts = deptId.HasValue ? m.AllDepartments.Where(d => d.Id == deptId.Value).ToList() : m.AllDepartments;
        var courses = deptId.HasValue ? m.AllCourses.Where(c => c.DepartmentId == deptId.Value).ToList() : m.AllCourses;
        var subjects = deptId.HasValue ? m.AllAvailableSubjects.Where(s => s.Course?.DepartmentId == deptId.Value).ToList() : m.AllAvailableSubjects;
        var deptHodMap = m.AllDepartments.Where(d => d.HodTeacherId.HasValue).ToDictionary(d => d.Id, d => d.HodTeacherId!.Value);
        var teachers = deptId.HasValue ? m.AllInvigilators.Where(t => t.DepartmentId == deptId.Value).ToList() : m.AllInvigilators;
        return new()
        {
            Area = m.Area,
            Controller = m.Controller,
            ExaminationId = m.Examination.Id,
            SelectedDepartmentId = deptId,
            ExamFixed = true,
            StartOpen = deptId.HasValue && !(m.CurrentDeptStatus?.HasSchedule ?? false),
            RedirectUrl = redirectUrl,
            ExamName = m.Examination.Name,
            Exams = new List<object> { Exam(m.Examination) },
            Sessions = m.Sessions.Select(s => (object)new { s.Id, s.Name, s.IsCurrent }).ToList(),
            Semesters = m.Semesters.Select(x => (object)new { x.Id, Name = CleanSemName(x.Name, x.Number), x.Number, SessionId = x.AcademicSessionId }).ToList(),
            Departments = depts.Select(d => (object)new { d.Id, d.Name, d.Code, HodTeacherId = deptHodMap.GetValueOrDefault(d.Id, 0) }).ToList(),
            Courses = courses.Select(c => (object)new { c.Id, c.Name, c.Code, c.DepartmentId }).ToList(),
            Subjects = subjects.Select(Sub).ToList(),
            Teachers = teachers.Select(t => (object)new
            {
                t.Id,
                Name = t.FullName + (deptHodMap.TryGetValue(t.DepartmentId, out var hId) && hId == t.Id ? " (HOD)" : ""),
                t.DepartmentId,
                IsHod = deptHodMap.TryGetValue(t.DepartmentId, out var hid) && hid == t.Id
            }).ToList(),
            Classrooms = m.Classrooms.Select(Room).ToList(),
            Scheduled = m.ScheduledSubjectIds.Select(id => $"{m.Examination.Id}:{id}").ToList(),
            DeptStatuses = m.DepartmentStatuses.Where(x => x.HasSchedule).Select(DeptStatus).ToList()
        };
    }
}

public sealed class SessionActiveSemesterInfoVm
{
    public int SessionId { get; set; }
    public string SessionName { get; set; } = "";
    public bool IsCurrent { get; set; }
    public int? ActiveSemesterId { get; set; }
    public int? ActiveSemesterNumber { get; set; }
    public string? ActiveSemesterName { get; set; }
    public int ActiveStudentCount { get; set; }
    public int TheorySubjectCount { get; set; }
    public int LabSubjectCount { get; set; }
}

public sealed class AutoExamGenerateRequest
{
    public int ExaminationId { get; set; }
    public List<int> SessionIds { get; set; } = new();
    public List<int> DepartmentIds { get; set; } = new();
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public int DurationMinutes { get; set; } = 180;
    public string MorningStartTime { get; set; } = "09:00";
    public string MorningEndTime { get; set; } = "12:00";
    public bool EnableAfternoonShift { get; set; } = false;
    public string AfternoonStartTime { get; set; } = "13:30";
    public string AfternoonEndTime { get; set; } = "16:30";
    public List<int> OffDays { get; set; } = new() { 5, 0 }; // 5=Friday, 0=Sunday
    public string? Holidays { get; set; }
    public string DefaultInvigilator { get; set; } = "HOD"; // "HOD", "FACULTY", "NONE"
    public bool OverwriteExisting { get; set; } = false;
}

public sealed class AutoExamPreviewPaperVm
{
    public string TempId { get; set; } = "";
    public int SubjectId { get; set; }
    public string SubjectCode { get; set; } = "";
    public string SubjectName { get; set; } = "";
    public int DepartmentId { get; set; }
    public string DepartmentName { get; set; } = "";
    public string DepartmentCode { get; set; } = "";
    public int CourseId { get; set; }
    public string CourseCode { get; set; } = "";
    public string CourseName { get; set; } = "";
    public int SessionId { get; set; }
    public string SessionName { get; set; } = "";
    public int SemesterId { get; set; }
    public int SemesterNumber { get; set; }
    public string SemesterName { get; set; } = "";
    public DateOnly Date { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public string ShiftName { get; set; } = "Morning";
    public int? ClassroomId { get; set; }
    public string? ClassroomName { get; set; }
    public int? InvigilatorId { get; set; }
    public string? InvigilatorName { get; set; }
    public bool IsHodInvigilator { get; set; }
    public decimal TotalMarks { get; set; } = 100;
    public string? Warning { get; set; }
}

public sealed class AutoExamPreviewResultVm
{
    public int ExaminationId { get; set; }
    public string ExaminationName { get; set; } = "";
    public int TotalPapers { get; set; }
    public int TotalSessions { get; set; }
    public int TotalDepartments { get; set; }
    public int ExcludedLabsCount { get; set; }
    public List<string> ExcludedLabNames { get; set; } = new();
    public List<string> ActiveSemestersSummary { get; set; } = new();
    public List<AutoExamPreviewPaperVm> Papers { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public bool HasExistingAnnounced { get; set; }
    public int ExistingAnnouncedCount { get; set; }
    public bool HasExistingDraft { get; set; }
    public int ExistingDraftCount { get; set; }
    public bool CanSave { get; set; } = true;
}

public sealed class AutoExamSavePaperItem
{
    public int SubjectId { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public int? ClassroomId { get; set; }
    public int? InvigilatorTeacherId { get; set; }
    public decimal TotalMarks { get; set; } = 100;
}

public sealed class AutoExamSaveRequest
{
    public int ExaminationId { get; set; }
    public List<int> DepartmentIds { get; set; } = new();
    public List<int> SessionIds { get; set; } = new();
    public bool OverwriteExisting { get; set; } = false;
    public bool PublishNow { get; set; } = false;
    public List<AutoExamSavePaperItem> Papers { get; set; } = new();
}

public sealed class AutoExamWizardInitVm
{
    public int ExaminationId { get; set; }
    public string ExaminationName { get; set; } = "";
    public DateOnly ExamStartDate { get; set; }
    public DateOnly ExamEndDate { get; set; }
    public bool IsHod { get; set; }
    public string Area { get; set; } = "Admin";
    public string Controller { get; set; } = "Examinations";
    public int? HodDepartmentId { get; set; }
    public string? HodDepartmentName { get; set; }
    public List<SessionActiveSemesterInfoVm> Sessions { get; set; } = new();
    public List<object> Departments { get; set; } = new();
    public List<object> Classrooms { get; set; } = new();
    public List<object> Teachers { get; set; } = new();
    public int ExistingDraftCount { get; set; }
    public int ExistingAnnouncedCount { get; set; }
}

public sealed class TeacherExamScheduleItemVm
{
    public ExamSchedule Schedule { get; set; } = null!;
    public bool IsSubjectTeacher { get; set; }
    public bool IsInvigilator { get; set; }
}

public sealed class TeacherExamScheduleVm
{
    public Teacher Teacher { get; set; } = null!;
    public int? SelectedExaminationId { get; set; }
    public List<Examination> Examinations { get; set; } = new();
    public List<TeacherExamScheduleItemVm> Items { get; set; } = new();
    public int TotalSubjectPapers => Items.Count(x => x.IsSubjectTeacher);
    public int TotalInvigilations => Items.Count(x => x.IsInvigilator);
}

public sealed class StudentExamScheduleVm
{
    public Student Student { get; set; } = null!;
    public int? SelectedExaminationId { get; set; }
    public int? SelectedSemesterId { get; set; }
    public List<Examination> Examinations { get; set; } = new();
    public List<Semester> Semesters { get; set; } = new();
    public List<ExamSchedule> Papers { get; set; } = new();
}

