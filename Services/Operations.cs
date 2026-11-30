using CollegeMS.Data;
using CollegeMS.Models;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Services;

public class AttendanceRowVm
{
    public int StudentId { get; set; }
    public string Reg { get; set; } = "";
    public string Name { get; set; } = "";
    public AttendanceStatus Status { get; set; } = AttendanceStatus.Present;
    public PersonStatus PersonStatus { get; set; } = PersonStatus.Active;
    public int AbsentCount { get; set; }
}
public class AttendanceSheetVm
{
    public List<Subject> Subjects { get; set; } = new();
    public int? SubjectId { get; set; }
    public List<Department> Departments { get; set; } = new();
    public string? SingleDepartmentName => Departments.Count == 1 ? Departments[0].Name : (DepartmentId.HasValue ? Departments.FirstOrDefault(d => d.Id == DepartmentId.Value)?.Name : null);
    public List<Semester> Semesters { get; set; } = new();
    public int? DepartmentId { get; set; }
    public int? SemesterId { get; set; }
    public bool ShowDepartmentFilter => Departments.Count > 1;
    public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public List<AttendanceRowVm> Rows { get; set; } = new();
    public string Area { get; set; } = ""; public string Controller { get; set; } = "";
    public string? SubjectName { get; set; }
}

public class AttendanceRecordsVm
{
    public string Area { get; set; } = "Admin";
    public string Controller { get; set; } = "Attendance";
    public string Title { get; set; } = "Attendance Records";
    public bool CanMarkAttendance { get; set; }
    public bool ShowDepartmentFilter { get; set; }
    public bool ShowTeacherFilter { get; set; }
    public int? DepartmentId { get; set; }
    public int? SemesterId { get; set; }
    public int? MarkedByTeacherId { get; set; }
    public int? AcademicSessionId { get; set; }
    public List<AcademicSession> Sessions { get; set; } = new();
    public int? SubjectId { get; set; }
    public int? StudentId { get; set; }
    public string? StudentQuery { get; set; }
    public string? SubjectQuery { get; set; }
    public DateOnly? Date { get; set; }
    public List<Department> Departments { get; set; } = new();
    public string? SingleDepartmentName => Departments.Count == 1 ? Departments[0].Name : (DepartmentId.HasValue ? Departments.FirstOrDefault(d => d.Id == DepartmentId.Value)?.Name : null);
    public List<Semester> Semesters { get; set; } = new();
    public List<Teacher> Teachers { get; set; } = new();
    public List<Subject> Subjects { get; set; } = new();
    public List<Student> Students { get; set; } = new();
    public List<Attendance> Records { get; set; } = new();
    public int TotalFiltered { get; set; }
    public int Page { get; set; } = 1;
    public int Pages { get; set; } = 1;
    public int PageSize { get; set; } = 40;
}

public class StudentMonthlyAttendanceRow
{
    public int Year { get; set; }
    public int Month { get; set; }
    public string MonthLabel => new DateOnly(Year, Month, 1).ToString("MMMM yyyy");
    public int Present { get; set; }
    public int Absent { get; set; }
    public int Leave { get; set; }
    public int Total => Present + Absent + Leave;
    public decimal Percentage => Total == 0 ? 0 : Math.Round(Present * 100m / Total, 1);
}

public class StudentAttendanceSubjectSummaryRow
{
    public int SubjectId { get; set; }
    public string SubjectCode { get; set; } = "";
    public string SubjectName { get; set; } = "";
    public string SemesterName { get; set; } = "";
    public string TeacherName { get; set; } = "";
    public int Present { get; set; }
    public int Absent { get; set; }
    public int Leave { get; set; }
    public int Total => Present + Absent + Leave;
    public decimal Percentage => Total == 0 ? 0 : Math.Round(Present * 100m / Total, 1);
}

public class StudentAttendanceReportVm
{
    public string Area { get; set; } = "Admin";
    public Student Student { get; set; } = null!;
    public int? SemesterId { get; set; }
    public int? SubjectId { get; set; }
    public List<Semester> Semesters { get; set; } = new();
    public List<Subject> Subjects { get; set; } = new();
    public int TotalPresent { get; set; }
    public int TotalAbsent { get; set; }
    public int TotalLeave { get; set; }
    public int TotalClasses => TotalPresent + TotalAbsent + TotalLeave;
    public decimal OverallPercentage => TotalClasses == 0 ? 0 : Math.Round(TotalPresent * 100m / TotalClasses, 1);
    public string GeneratedByName { get; set; } = "";
    public string GeneratedByRole { get; set; } = "";
    public List<StudentMonthlyAttendanceRow> MonthlyRows { get; set; } = new();
    public List<StudentAttendanceSubjectSummaryRow> SubjectRows { get; set; } = new();
    public List<Attendance> Logs { get; set; } = new();
}
public class MarkRowVm
{
    public int StudentId { get; set; }
    public string Reg { get; set; } = "";
    public string RegistrationNo { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal? Presentation { get; set; }
    public decimal? Quiz { get; set; }
    public decimal? Assignment { get; set; }
    public decimal InternalTotal => (Presentation ?? 0) + (Quiz ?? 0) + (Assignment ?? 0);
    public decimal? Midterm { get; set; }
    public decimal? Final { get; set; }
    public decimal? Obtained { get; set; }
    public string Grade => Obtained == null ? "-" : GradeHelper.Grade(Obtained.Value);
}
public class MarkSheetVm
{
    public List<Department> Departments { get; set; } = new();
    public string? SingleDepartmentName => Departments.Count == 1 ? Departments[0].Name : (DepartmentId.HasValue ? Departments.FirstOrDefault(d => d.Id == DepartmentId.Value)?.Name : null);
    public List<Semester> Semesters { get; set; } = new();
    public List<Examination> Exams { get; set; } = new();
    public List<Subject> Subjects { get; set; } = new();
    public int? DepartmentId { get; set; }
    public int? SemesterId { get; set; }
    public int? ExaminationId { get; set; }
    public int? SubjectId { get; set; }
    public string? StudentQuery { get; set; }
    public bool ShowDepartmentFilter => Departments.Count > 1;
    public decimal TotalMarks { get; set; } = 100;
    public List<MarkRowVm> Rows { get; set; } = new();
    public string Area { get; set; } = ""; public string Controller { get; set; } = "";
    public bool IsPublished { get; set; }
}

public class MarksOverviewVm
{
    public string Title { get; set; } = "Examination Marks & Results";
    public string Area { get; set; } = "Student";
    public string Controller { get; set; } = "Marks";
    public bool IsStudentView { get; set; }
    public Student? CurrentStudent { get; set; }
    public string? Q { get; set; }
    public int? DepartmentId { get; set; }
    public int? SemesterId { get; set; }
    public int? SubjectId { get; set; }
    public int? ExaminationId { get; set; }
    public int? AcademicSessionId { get; set; }
    public List<AcademicSession> Sessions { get; set; } = new();
    public List<Department> Departments { get; set; } = new();
    public bool ShowDepartmentFilter => !IsStudentView && Departments.Count > 1;
    public List<Semester> Semesters { get; set; } = new();
    public List<Subject> Subjects { get; set; } = new();
    public List<Examination> Examinations { get; set; } = new();
    public List<Result> Results { get; set; } = new();
    public List<Mark> Marks { get; set; } = new();
    public int TotalFiltered { get; set; }
    public int Page { get; set; } = 1;
    public int Pages { get; set; } = 1;
    public int PageSize { get; set; } = 40;
}

public class AttendanceService
{
    private readonly AppDbContext _db;
    public AttendanceService(AppDbContext db) { _db = db; }

    public async Task<List<Student>> RosterAsync(Subject s)
    {
        var enrolledIds = await _db.Enrollments.Where(e => e.SubjectId == s.Id).Select(e => e.StudentId).ToListAsync();
        var list = await _db.Students.AsNoTracking().Where(st => (st.Status == PersonStatus.Active || st.Status == PersonStatus.StruckOff) &&
            (enrolledIds.Contains(st.Id) || (st.CourseId == s.CourseId && (s.SemesterId == null || st.SemesterId == s.SemesterId))))
            .OrderBy(st => st.FullName.Contains("(mig)") ? 2 : (st.FullName.Contains("(SR)") || st.RollNo == null || st.RollNo == "" ? 1 : 0)).ThenBy(st => st.RollNo).ThenBy(st => st.FullName).ThenBy(st => st.RegistrationNo).ToListAsync();
        if (list.Count == 0)
        {
            list = await _db.Students.AsNoTracking().Where(st => (st.Status == PersonStatus.Active || st.Status == PersonStatus.StruckOff) && st.CourseId == s.CourseId)
                .OrderBy(st => st.FullName.Contains("(mig)") ? 2 : (st.FullName.Contains("(SR)") || st.RollNo == null || st.RollNo == "" ? 1 : 0)).ThenBy(st => st.RollNo).ThenBy(st => st.FullName).ThenBy(st => st.RegistrationNo).ToListAsync();
        }
        if (list.Count == 0)
        {
            var deptId = await _db.Courses.Where(c => c.Id == s.CourseId).Select(c => c.DepartmentId).FirstOrDefaultAsync();
            if (deptId != 0)
                list = await _db.Students.AsNoTracking().Where(st => (st.Status == PersonStatus.Active || st.Status == PersonStatus.StruckOff) && st.DepartmentId == deptId)
                    .OrderBy(st => st.FullName.Contains("(mig)") ? 2 : (st.FullName.Contains("(SR)") || st.RollNo == null || st.RollNo == "" ? 1 : 0)).ThenBy(st => st.RollNo).ThenBy(st => st.FullName).ThenBy(st => st.RegistrationNo).ToListAsync();
        }
        return list;
    }

    public async Task<AttendanceSheetVm> SheetAsync(IEnumerable<Subject> subjects, int? subjectId, DateOnly date)
    {
        var vm = new AttendanceSheetVm { Subjects = subjects.ToList(), SubjectId = subjectId, Date = date };
        var subj = vm.Subjects.FirstOrDefault(x => x.Id == subjectId) ?? vm.Subjects.FirstOrDefault();
        if (subj == null) return vm;
        vm.SubjectId = subj.Id;
        vm.SubjectName = subj.Name;
        var existing = await _db.Attendances.Where(a => a.SubjectId == subj.Id && a.Date == date).ToDictionaryAsync(a => a.StudentId, a => a.Status);
        var absents = await _db.Attendances.Where(a => a.SubjectId == subj.Id && a.Status == AttendanceStatus.Absent)
            .GroupBy(a => a.StudentId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);
        vm.Rows = (await RosterAsync(subj)).Select(st => new AttendanceRowVm
        {
            StudentId = st.Id,
            Reg = !string.IsNullOrEmpty(st.RollNo) ? $"{st.RollNo} ({st.RegistrationNo})" : (st.RegistrationNo ?? ""),
            Name = st.FullName,
            Status = existing.GetValueOrDefault(st.Id, st.Status == PersonStatus.StruckOff ? AttendanceStatus.Absent : AttendanceStatus.Present),
            PersonStatus = st.Status,
            AbsentCount = absents.GetValueOrDefault(st.Id, 0)
        }).ToList();
        return vm;
    }

    public async Task<int> SaveAsync(int subjectId, DateOnly date, Dictionary<int, AttendanceStatus> statuses, int? teacherId)
    {
        var existing = await _db.Attendances.Where(a => a.SubjectId == subjectId && a.Date == date).ToListAsync();
        foreach (var (sid, st) in statuses)
        {
            var row = existing.FirstOrDefault(a => a.StudentId == sid);
            if (row == null) _db.Attendances.Add(new Attendance { StudentId = sid, SubjectId = subjectId, Date = date, Status = st, MarkedByTeacherId = teacherId });
            else { row.Status = st; row.MarkedByTeacherId = teacherId ?? row.MarkedByTeacherId; }
        }
        var changes = await _db.SaveChangesAsync();

        // Auto Struck-Off check: if a student reaches 10+ absences in this subject, automatically mark them StruckOff & notify everyone
        var absentCounts = await _db.Attendances.Where(a => a.SubjectId == subjectId && a.Status == AttendanceStatus.Absent)
            .GroupBy(a => a.StudentId)
            .Where(g => g.Count() >= 10)
            .Select(g => new { StudentId = g.Key, Count = g.Count() })
            .ToListAsync();
        if (absentCounts.Count > 0)
        {
            var ids = absentCounts.Select(x => x.StudentId).ToList();
            var toStrike = await _db.Students.Where(s => ids.Contains(s.Id) && s.Status == PersonStatus.Active).ToListAsync();
            foreach (var st in toStrike)
            {
                await SetStudentStruckOffAsync(st.Id, true, $"Automatically Struck Off due to 10+ days absence");
            }
        }
        return changes;
    }

    public async Task<Student?> SetStudentStruckOffAsync(int studentId, bool struckOff, string? actorName = null, string? actorRole = null)
    {
        var st = await _db.Students.FirstOrDefaultAsync(s => s.Id == studentId);
        if (st == null) return null;
        st.Status = struckOff ? PersonStatus.StruckOff : PersonStatus.Active;
        var label = !string.IsNullOrEmpty(st.RollNo) ? $"Roll No {st.RollNo} ({st.FullName})" : $"{st.RegistrationNo} ({st.FullName})";
        var byText = string.IsNullOrWhiteSpace(actorName) ? "" : $" by {actorName}";
        bool isAdminActor = string.Equals(actorRole, Roles.Admin, StringComparison.OrdinalIgnoreCase) || (actorName ?? "").StartsWith("Admin", StringComparison.OrdinalIgnoreCase);
        bool isHodActor = string.Equals(actorRole, Roles.HOD, StringComparison.OrdinalIgnoreCase) || (actorName ?? "").StartsWith("HOD", StringComparison.OrdinalIgnoreCase);
        bool isTeacherActor = string.Equals(actorRole, Roles.Teacher, StringComparison.OrdinalIgnoreCase) || (actorName ?? "").StartsWith("Teacher", StringComparison.OrdinalIgnoreCase);
        if (struckOff)
        {
            if (st.UserId != null)
            {
                _db.Notifications.Add(new Notification
                {
                    UserId = st.UserId,
                    Title = "ALERT: Your Name Has Been Struck Off",
                    Message = $"You ({label}) have been marked Struck Off due to prolonged absence (10+ days){byText}. Please contact your HOD / Admin office immediately for re-admission.",
                    Url = "/Student/Dashboard"
                });
            }
            if (!isHodActor)
            {
                _db.Notifications.Add(new Notification
                {
                    Role = Roles.HOD,
                    Title = $"Student Struck Off: {label}",
                    Message = $"{label} has been marked Struck Off due to absence{byText}.",
                    Url = "/HOD/Students"
                });
            }
            if (!isAdminActor)
            {
                _db.Notifications.Add(new Notification
                {
                    Role = Roles.Admin,
                    Title = $"Student Struck Off: {label}",
                    Message = $"{label} has been marked Struck Off due to absence{byText}.",
                    Url = "/Admin/Students"
                });
            }
            if (!isTeacherActor)
            {
                _db.Notifications.Add(new Notification
                {
                    Role = Roles.Teacher,
                    Title = $"Student Struck Off: {label}",
                    Message = $"{label} is now Struck Off{byText}.",
                    Url = "/Teacher/Students"
                });
            }
        }
        else
        {
            if (st.UserId != null)
            {
                _db.Notifications.Add(new Notification
                {
                    UserId = st.UserId,
                    Title = "Re-Admitted / Active Status Restored",
                    Message = $"Your status ({label}) has been restored to Active{byText}.",
                    Url = "/Student/Dashboard"
                });
            }
            if (!isHodActor)
                _db.Notifications.Add(new Notification { Role = Roles.HOD, Title = $"Student Re-Admitted: {label}", Message = $"{label} has been restored to Active status{byText}.", Url = "/HOD/Students" });
            if (!isAdminActor)
                _db.Notifications.Add(new Notification { Role = Roles.Admin, Title = $"Student Re-Admitted: {label}", Message = $"{label} has been restored to Active status{byText}.", Url = "/Admin/Students" });
        }
        await _db.SaveChangesAsync();
        return st;
    }

    public async Task<AttendanceRecordsVm> BuildRecordsAsync(
        string area,
        string title,
        int? departmentId = null,
        int? semesterId = null,
        int? markedByTeacherId = null,
        int? subjectId = null,
        int? studentId = null,
        string? q = null,
        string? subjectQuery = null,
        DateOnly? date = null,
        int page = 1,
        List<int>? allowedDepartmentIds = null,
        List<int>? allowedSubjectIds = null,
        int? fixedTeacherId = null,
        bool showDepartmentFilter = true,
        bool showTeacherFilter = true,
        bool canMarkAttendance = false,
        bool exportAll = false,
        int? academicSessionId = null)
    {
        var vm = new AttendanceRecordsVm
        {
            AcademicSessionId = academicSessionId,
            Area = area,
            Title = title,
            CanMarkAttendance = canMarkAttendance,
            ShowDepartmentFilter = showDepartmentFilter,
            ShowTeacherFilter = showTeacherFilter,
            DepartmentId = departmentId,
            SemesterId = semesterId,
            MarkedByTeacherId = markedByTeacherId,
            SubjectId = subjectId,
            StudentId = studentId,
            StudentQuery = q,
            SubjectQuery = subjectQuery,
            Date = date,
            Page = Math.Max(1, page)
        };

        var deptQ = _db.Departments.AsNoTracking().Where(d => d.IsActive);
        if (allowedDepartmentIds is { Count: > 0 })
            deptQ = deptQ.Where(d => allowedDepartmentIds.Contains(d.Id));
        vm.Departments = await deptQ.OrderBy(d => d.Name).ToListAsync();
        if (vm.Departments.Count == 1)
            vm.DepartmentId = vm.Departments[0].Id;
        else if (vm.DepartmentId.HasValue && !vm.Departments.Any(d => d.Id == vm.DepartmentId.Value))
            vm.DepartmentId = null;

        if (vm.DepartmentId.HasValue)
        {
            var dval = vm.DepartmentId.Value;
            var deptSemIds = await _db.Subjects.AsNoTracking()
                .Where(s => s.Course != null && s.Course.DepartmentId == dval && s.SemesterId != null)
                .Select(s => s.SemesterId!.Value)
                .Union(_db.Students.AsNoTracking().Where(s => s.DepartmentId == dval && s.SemesterId != null).Select(s => s.SemesterId!.Value))
                .Distinct()
                .ToListAsync();
            vm.Semesters = await _db.Semesters.AsNoTracking()
                .Where(s => deptSemIds.Count == 0 || deptSemIds.Contains(s.Id))
                .OrderBy(s => s.Number)
                .ToListAsync();
            if (vm.SemesterId.HasValue && !vm.Semesters.Any(s => s.Id == vm.SemesterId.Value))
                vm.SemesterId = null;
        }
        else
        {
            vm.Semesters = await _db.Semesters.AsNoTracking().OrderBy(s => s.Number).ToListAsync();
        }

        // Academic sessions relevant to the selected department (or all allowed departments)
        {
            var sesQ = _db.AcademicSessions.AsNoTracking().Where(s => s.IsActive);
            if (vm.DepartmentId.HasValue)
            {
                var dsel = vm.DepartmentId.Value;
                sesQ = sesQ.Where(s => _db.Students.Any(st => st.AcademicSessionId == s.Id && st.DepartmentId == dsel)
                    || _db.Attendances.Any(a => a.Student!.AcademicSessionId == s.Id && (a.Student.DepartmentId == dsel || a.Subject!.Course!.DepartmentId == dsel))
                    || _db.Semesters.Any(sm => sm.AcademicSessionId == s.Id && _db.Subjects.Any(sb => sb.SemesterId == sm.Id && sb.Course!.DepartmentId == dsel)));
            }
            else if (allowedDepartmentIds is { Count: > 0 })
            {
                sesQ = sesQ.Where(s => _db.Students.Any(st => st.AcademicSessionId == s.Id && allowedDepartmentIds.Contains(st.DepartmentId))
                    || _db.Attendances.Any(a => a.Student!.AcademicSessionId == s.Id && allowedDepartmentIds.Contains(a.Student.DepartmentId)));
            }
            vm.Sessions = await sesQ.OrderByDescending(s => s.StartDate).ToListAsync();
            if (vm.AcademicSessionId.HasValue && !vm.Sessions.Any(s => s.Id == vm.AcademicSessionId.Value))
                vm.AcademicSessionId = null;

            if (vm.AcademicSessionId.HasValue)
            {
                var sid0 = vm.AcademicSessionId.Value;
                var dfilter = vm.DepartmentId;

                // Determine all semesters progressed through (completed + currently ongoing) by students in this academic session
                var studentQuery = _db.Students.AsNoTracking().Where(st => st.AcademicSessionId == sid0);
                if (dfilter.HasValue)
                    studentQuery = studentQuery.Where(st => st.DepartmentId == dfilter.Value);
                else if (allowedDepartmentIds is { Count: > 0 })
                    studentQuery = studentQuery.Where(st => allowedDepartmentIds.Contains(st.DepartmentId));

                var maxStudentSemNum = await studentQuery
                    .Where(st => st.Semester != null)
                    .Select(st => (int?)st.Semester!.Number)
                    .MaxAsync() ?? 0;

                var maxMarksOrAttSemNum = await _db.Marks.AsNoTracking()
                    .Where(m => m.Student!.AcademicSessionId == sid0 && (!dfilter.HasValue || m.Student.DepartmentId == dfilter.Value) && m.Subject!.Semester != null)
                    .Select(m => (int?)m.Subject!.Semester!.Number)
                    .Union(_db.Attendances.AsNoTracking()
                        .Where(a => a.Student!.AcademicSessionId == sid0 && (!dfilter.HasValue || a.Student.DepartmentId == dfilter.Value) && a.Subject!.Semester != null)
                        .Select(a => (int?)a.Subject!.Semester!.Number))
                    .Union(_db.Enrollments.AsNoTracking()
                        .Where(e => (e.AcademicSessionId == sid0 || e.Student!.AcademicSessionId == sid0) && (!dfilter.HasValue || e.Student!.DepartmentId == dfilter.Value) && e.Subject!.Semester != null)
                        .Select(e => (int?)e.Subject!.Semester!.Number))
                    .MaxAsync() ?? 0;

                var maxProgressedSemNum = Math.Max(maxStudentSemNum, maxMarksOrAttSemNum);

                if (maxProgressedSemNum > 0)
                {
                    vm.Semesters = vm.Semesters.Where(sm => sm.Number <= maxProgressedSemNum).OrderBy(sm => sm.Number).ToList();
                }
                else
                {
                    var directSemesters = vm.Semesters.Where(sm => sm.AcademicSessionId == sid0).OrderBy(sm => sm.Number).ToList();
                    if (directSemesters.Count > 0)
                        vm.Semesters = directSemesters;
                }

                if (vm.SemesterId.HasValue && !vm.Semesters.Any(sm => sm.Id == vm.SemesterId.Value))
                    vm.SemesterId = null;
            }
        }

        // Subjects scoped to selected department & semester (before teacher filter so we can also scope teachers to the selected semester/subject)
        var baseSubQ = _db.Subjects.AsNoTracking().Include(s => s.Course!).ThenInclude(c => c.Department).Include(s => s.Semester).AsQueryable();
        if (allowedSubjectIds != null)
            baseSubQ = baseSubQ.Where(s => allowedSubjectIds.Contains(s.Id));
        if (vm.DepartmentId.HasValue)
            baseSubQ = baseSubQ.Where(s => s.Course != null && s.Course.DepartmentId == vm.DepartmentId.Value);
        else if (allowedDepartmentIds is { Count: > 0 })
            baseSubQ = baseSubQ.Where(s => s.Course != null && allowedDepartmentIds.Contains(s.Course.DepartmentId));
        if (vm.SemesterId.HasValue)
            baseSubQ = baseSubQ.Where(s => s.SemesterId == vm.SemesterId.Value);
        else if (vm.AcademicSessionId.HasValue && vm.Semesters.Count > 0)
        {
            var validSemIds = vm.Semesters.Select(sm => sm.Id).ToList();
            baseSubQ = baseSubQ.Where(s => s.SemesterId != null && validSemIds.Contains(s.SemesterId.Value));
        }

        // Marked By / Assigned Teachers scoped to selected department, semester, and subject
        var tQ = _db.Teachers.AsNoTracking().Include(t => t.Department).Where(t => t.Status == PersonStatus.Active);
        if (vm.SubjectId.HasValue)
        {
            var selSubId = vm.SubjectId.Value;
            var subTeacherIds = await _db.Subjects.AsNoTracking()
                .Where(s => s.Id == selSubId && s.TeacherId != null)
                .Select(s => s.TeacherId!.Value)
                .Union(_db.Timetables.AsNoTracking().Where(t => t.SubjectId == selSubId && (t.Subject == null || t.Subject.TeacherId == null || t.Subject.TeacherId == t.TeacherId)).Select(t => t.TeacherId))
                .Union(_db.Attendances.AsNoTracking().Where(a => a.SubjectId == selSubId && a.MarkedByTeacherId != null).Select(a => a.MarkedByTeacherId!.Value))
                .Distinct().ToListAsync();
            tQ = tQ.Where(t => subTeacherIds.Contains(t.Id));
        }
        else if (vm.SemesterId.HasValue)
        {
            var semSubIds = await baseSubQ.Select(s => s.Id).ToListAsync();
            var semTeacherIds = await baseSubQ
                .Where(s => s.TeacherId != null)
                .Select(s => s.TeacherId!.Value)
                .Union(_db.Timetables.AsNoTracking().Where(t => semSubIds.Contains(t.SubjectId) && (t.Subject == null || t.Subject.TeacherId == null || t.Subject.TeacherId == t.TeacherId)).Select(t => t.TeacherId))
                .Union(_db.Attendances.AsNoTracking().Where(a => semSubIds.Contains(a.SubjectId) && a.MarkedByTeacherId != null && (!vm.AcademicSessionId.HasValue || a.Student!.AcademicSessionId == vm.AcademicSessionId.Value)).Select(a => a.MarkedByTeacherId!.Value))
                .Distinct().ToListAsync();
            tQ = tQ.Where(t => semTeacherIds.Contains(t.Id));
        }
        else if (vm.DepartmentId.HasValue)
        {
            var dval = vm.DepartmentId.Value;
            var hodIds = await _db.Departments.AsNoTracking()
                .Where(d => d.Id == dval && d.HodTeacherId != null)
                .Select(d => d.HodTeacherId!.Value)
                .ToListAsync();
            var teachingInDept = await _db.Subjects.AsNoTracking()
                .Where(s => s.TeacherId != null && s.Course != null && s.Course.DepartmentId == dval)
                .Select(s => s.TeacherId!.Value)
                .Union(_db.Timetables.AsNoTracking().Where(t => t.Subject != null && t.Subject.Course != null && t.Subject.Course.DepartmentId == dval).Select(t => t.TeacherId))
                .Distinct().ToListAsync();
            tQ = tQ.Where(t => t.DepartmentId == dval || hodIds.Contains(t.Id) || teachingInDept.Contains(t.Id));
        }
        else if (allowedDepartmentIds is { Count: > 0 })
        {
            tQ = tQ.Where(t => allowedDepartmentIds.Contains(t.DepartmentId));
        }
        vm.Teachers = await tQ.OrderBy(t => t.FullName).ToListAsync();
        if (vm.MarkedByTeacherId.HasValue && !vm.Teachers.Any(t => t.Id == vm.MarkedByTeacherId.Value))
            vm.MarkedByTeacherId = null;

        // Subjects scoped to selected department & semester (and teacher if selected)
        var subQ = baseSubQ;
        if (vm.MarkedByTeacherId.HasValue)
        {
            var tid = vm.MarkedByTeacherId.Value;
            subQ = subQ.Where(s => s.TeacherId == tid || (s.TeacherId == null && _db.Timetables.Any(t => t.SubjectId == s.Id && t.TeacherId == tid)));
        }
        vm.Subjects = await subQ.OrderBy(s => s.Code).ThenBy(s => s.Name).ToListAsync();
        if (vm.SubjectId.HasValue && !vm.Subjects.Any(s => s.Id == vm.SubjectId.Value))
            vm.SubjectId = null;

        // Students scoped to selected department & semester for fast prefix autocomplete
        var stQ = _db.Students.AsNoTracking().Include(s => s.Department).Include(s => s.Semester).AsQueryable();
        if (vm.DepartmentId.HasValue)
            stQ = stQ.Where(s => s.DepartmentId == vm.DepartmentId.Value);
        else if (allowedDepartmentIds is { Count: > 0 })
            stQ = stQ.Where(s => allowedDepartmentIds.Contains(s.DepartmentId));
        if (vm.SemesterId.HasValue)
            stQ = stQ.Where(s => s.SemesterId == vm.SemesterId.Value);
        if (vm.AcademicSessionId.HasValue)
            stQ = stQ.Where(s => s.AcademicSessionId == vm.AcademicSessionId.Value);
        vm.Students = await stQ.OrderBy(s => s.FullName).ThenBy(s => s.RollNo).Take(400).ToListAsync();

        // Query attendance rows
        var aq = _db.Attendances.AsNoTracking()
            .Include(a => a.Student!).ThenInclude(s => s.Department)
            .Include(a => a.Student!).ThenInclude(s => s.Semester)
            .Include(a => a.Subject!).ThenInclude(s => s.Course!).ThenInclude(c => c.Department)
            .Include(a => a.Subject!).ThenInclude(s => s.Semester)
            .Include(a => a.MarkedByTeacher)
            .AsQueryable();

        if (allowedSubjectIds != null && fixedTeacherId.HasValue)
            aq = aq.Where(a => allowedSubjectIds.Contains(a.SubjectId) || a.MarkedByTeacherId == fixedTeacherId.Value);
        else if (allowedSubjectIds != null)
            aq = aq.Where(a => allowedSubjectIds.Contains(a.SubjectId));

        if (vm.AcademicSessionId.HasValue)
        {
            var sesId = vm.AcademicSessionId.Value;
            aq = aq.Where(a => a.Student!.AcademicSessionId == sesId);
        }

        if (vm.DepartmentId.HasValue)
            aq = aq.Where(a => a.Student!.DepartmentId == vm.DepartmentId.Value || a.Subject!.Course!.DepartmentId == vm.DepartmentId.Value);
        else if (allowedDepartmentIds is { Count: > 0 })
            aq = aq.Where(a => allowedDepartmentIds.Contains(a.Student!.DepartmentId) || allowedDepartmentIds.Contains(a.Subject!.Course!.DepartmentId));

        if (vm.SemesterId.HasValue)
            aq = aq.Where(a => a.Subject!.SemesterId == vm.SemesterId.Value);

        if (vm.MarkedByTeacherId.HasValue)
            aq = aq.Where(a => a.MarkedByTeacherId == vm.MarkedByTeacherId.Value || a.Subject!.TeacherId == vm.MarkedByTeacherId.Value);

        if (vm.SubjectId.HasValue)
            aq = aq.Where(a => a.SubjectId == vm.SubjectId.Value);
        else if (!string.IsNullOrWhiteSpace(vm.SubjectQuery))
        {
            var sq = vm.SubjectQuery.Trim();
            aq = aq.Where(a => EF.Functions.ILike(a.Subject!.Name, $"%{sq}%") || EF.Functions.ILike(a.Subject!.Code, $"%{sq}%"));
        }

        if (vm.StudentId.HasValue)
            aq = aq.Where(a => a.StudentId == vm.StudentId.Value);

        if (!string.IsNullOrWhiteSpace(vm.StudentQuery))
        {
            var term = vm.StudentQuery.Trim();
            aq = aq.Where(a =>
                EF.Functions.ILike(a.Student!.FullName, $"%{term}%") ||
                (a.Student!.RollNo != null && EF.Functions.ILike(a.Student.RollNo, $"%{term}%")) ||
                (a.Student!.RegistrationNo != null && EF.Functions.ILike(a.Student.RegistrationNo, $"%{term}%")) ||
                EF.Functions.ILike(a.Subject!.Name, $"%{term}%") ||
                EF.Functions.ILike(a.Subject!.Code, $"%{term}%"));
        }

        if (vm.Date.HasValue)
            aq = aq.Where(a => a.Date == vm.Date.Value);

        bool isAdmin = string.Equals(area, "Admin", StringComparison.OrdinalIgnoreCase);
        if (isAdmin)
            aq = aq.Where(a => a.Student != null && a.Subject != null);
        int pageSize = isAdmin ? 10 : 40;
        vm.PageSize = pageSize;
        vm.TotalFiltered = await aq.CountAsync();
        vm.Pages = Math.Max(1, (int)Math.Ceiling(vm.TotalFiltered / (double)pageSize));
        if (!isAdmin && vm.Page > vm.Pages) vm.Page = vm.Pages;

        var ordered = isAdmin
            ? aq.OrderByDescending(a => a.Date)
                .ThenBy(a => a.Student!.FullName.Contains("(mig)") ? 2 : (a.Student.FullName.Contains("(SR)") || a.Student.RollNo == null || a.Student.RollNo == "" ? 1 : 0))
                .ThenBy(a => a.Student!.RollNo)
                .ThenBy(a => a.Student!.FullName)
                .ThenBy(a => a.Id)
            : aq.OrderByDescending(a => a.Date)
                .ThenBy(a => a.Student!.RollNo)
                .ThenBy(a => a.Student!.FullName)
                .ThenBy(a => a.Id);

        if (exportAll)
        {
            vm.Records = await ordered.Take(10000).ToListAsync();
        }
        else if (isAdmin && vm.Page > vm.Pages)
        {
            vm.Records = new List<Attendance>();
        }
        else
        {
            vm.Records = await ordered.Skip((vm.Page - 1) * pageSize).Take(pageSize).ToListAsync();
        }

        return vm;
    }

    public async Task<StudentAttendanceReportVm?> BuildStudentAttendanceReportAsync(
        int studentId,
        string area,
        int? semesterId = null,
        int? subjectId = null,
        string? generatedByName = null,
        string? generatedByRole = null,
        List<int>? allowedSubjectIds = null)
    {
        var st = await _db.Students.AsNoTracking()
            .Include(s => s.Department)
            .Include(s => s.Course)
            .Include(s => s.Semester)
            .Include(s => s.AcademicSession)
            .FirstOrDefaultAsync(s => s.Id == studentId);
        if (st == null) return null;

        // Subjects list depends on selected semester: only subjects of the student's course for that semester
        var subjQ = _db.Subjects.AsNoTracking().Include(s => s.Semester).Where(s => s.CourseId == st.CourseId);
        if (allowedSubjectIds != null) subjQ = subjQ.Where(s => allowedSubjectIds.Contains(s.Id));
        if (semesterId.HasValue)
            subjQ = subjQ.Where(s => s.SemesterId == semesterId.Value);
        var subjectList = await subjQ.OrderBy(s => s.SemesterId).ThenBy(s => s.Code).ToListAsync();
        if (subjectId.HasValue && !subjectList.Any(s => s.Id == subjectId.Value))
            subjectId = null;

        var aq = _db.Attendances.AsNoTracking()
            .Include(a => a.Subject!).ThenInclude(s => s.Semester)
            .Include(a => a.Subject!).ThenInclude(s => s.Teacher)
            .Include(a => a.MarkedByTeacher)
            .Where(a => a.StudentId == studentId);

        if (allowedSubjectIds != null)
            aq = aq.Where(a => allowedSubjectIds.Contains(a.SubjectId));
        if (semesterId.HasValue)
            aq = aq.Where(a => a.Subject!.SemesterId == semesterId.Value);
        if (subjectId.HasValue)
            aq = aq.Where(a => a.SubjectId == subjectId.Value);

        var logs = await aq.OrderByDescending(a => a.Date).ThenBy(a => a.Subject!.Code).ToListAsync();

        var vm = new StudentAttendanceReportVm
        {
            Area = area,
            Student = st,
            SemesterId = semesterId,
            SubjectId = subjectId,
            GeneratedByName = generatedByName ?? "College Portal",
            GeneratedByRole = generatedByRole ?? area,
            Semesters = await _db.Semesters.AsNoTracking().OrderBy(s => s.Number).ToListAsync(),
            Subjects = subjectList,
            Logs = logs,
            TotalPresent = logs.Count(a => a.Status == AttendanceStatus.Present),
            TotalAbsent = logs.Count(a => a.Status == AttendanceStatus.Absent),
            TotalLeave = logs.Count(a => a.Status == AttendanceStatus.Leave)
        };

        vm.MonthlyRows = logs
            .GroupBy(a => new { a.Date.Year, a.Date.Month })
            .OrderByDescending(g => g.Key.Year).ThenByDescending(g => g.Key.Month)
            .Select(g => new StudentMonthlyAttendanceRow
            {
                Year = g.Key.Year,
                Month = g.Key.Month,
                Present = g.Count(a => a.Status == AttendanceStatus.Present),
                Absent = g.Count(a => a.Status == AttendanceStatus.Absent),
                Leave = g.Count(a => a.Status == AttendanceStatus.Leave)
            }).ToList();

        vm.SubjectRows = logs
            .GroupBy(a => a.SubjectId)
            .Select(g =>
            {
                var first = g.First();
                var sub = first.Subject;
                return new StudentAttendanceSubjectSummaryRow
                {
                    SubjectId = g.Key,
                    SubjectCode = sub?.Code ?? "-",
                    SubjectName = sub?.Name ?? "-",
                    SemesterName = sub?.Semester?.Name ?? "-",
                    TeacherName = first.MarkedByTeacher?.FullName ?? sub?.Teacher?.FullName ?? "-",
                    Present = g.Count(a => a.Status == AttendanceStatus.Present),
                    Absent = g.Count(a => a.Status == AttendanceStatus.Absent),
                    Leave = g.Count(a => a.Status == AttendanceStatus.Leave)
                };
            })
            .OrderBy(r => r.SubjectCode)
            .ToList();

        return vm;
    }
}

public class TranscriptSubjectRow
{
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public int CreditHours { get; set; }
    public decimal PresentationMarks { get; set; }
    public decimal QuizMarks { get; set; }
    public decimal AssignmentMarks { get; set; }
    public decimal InternalMarks => PresentationMarks + QuizMarks + AssignmentMarks;
    public decimal MidtermMarks { get; set; }
    public decimal FinalMarks { get; set; }
    public decimal MarksPercent { get; set; }
    public string Grade { get; set; } = "";
}

public class TranscriptSemesterBlock
{
    public int SemesterNumber { get; set; }
    public string SemesterTitle { get; set; } = "";
    public decimal Gpa { get; set; }
    public List<TranscriptSubjectRow> Subjects { get; set; } = new();
}

public class TranscriptVm
{
    public Student Student { get; set; } = null!;
    public List<TranscriptSemesterBlock> Semesters { get; set; } = new();
    public List<(int SemNumber, string Title)> AvailableSemesters { get; set; } = new();
    public HashSet<int> SelectedSemesters { get; set; } = new();
    public int TotalCreditHours { get; set; }
    public decimal Cgpa { get; set; }
    public string OverallGrade { get; set; } = "";
    public string Area { get; set; } = "Admin";
}

public class StudentResultDirectoryRowVm
{
    public int StudentId { get; set; }
    public string RollNo { get; set; } = "";
    public string RegistrationNo { get; set; } = "";
    public string FullName { get; set; } = "";
    public string FatherName { get; set; } = "";
    public string DepartmentName { get; set; } = "";
    public string CourseCode { get; set; } = "";
    public string SessionName { get; set; } = "";
    public string CurrentSemesterName { get; set; } = "";
    public int SemestersCompleted { get; set; }
    public string SemestersSummary { get; set; } = "";
    public decimal LatestGpa { get; set; }
    public decimal Cgpa { get; set; }
    public decimal OverallPercentage { get; set; }
    public string Grade { get; set; } = "";
    public bool IsPass { get; set; }
}

public class StudentResultDirectoryVm
{
    public string Area { get; set; } = "Admin";
    public string Title { get; set; } = "Student Results & Academic Transcripts (GPA / CGPA)";
    public bool ShowDepartmentFilter { get; set; } = true;
    public int? DepartmentId { get; set; }
    public int? AcademicSessionId { get; set; }
    public int? SemesterId { get; set; }
    public int? ExaminationId { get; set; }
    public string? Q { get; set; }
    public List<Department> Departments { get; set; } = new();
    public List<AcademicSession> Sessions { get; set; } = new();
    public List<Semester> Semesters { get; set; } = new();
    public List<StudentResultDirectoryRowVm> Students { get; set; } = new();
    public int TotalStudents { get; set; }
    public int Page { get; set; } = 1;
    public int Pages { get; set; } = 1;
}

public class ExamService
{
    private readonly AppDbContext _db;
    private readonly SiteService _site;
    public ExamService(AppDbContext db, SiteService site) { _db = db; _site = site; }
    public decimal PassPercentage => decimal.TryParse(_site.Get("PassPercentage", "40"), out var p) ? p : GradeHelper.PassPercentage;

    public class ExamScheduleItemVm
    {
        public ExamSchedule Schedule { get; set; } = null!;
        public string SemesterLabel => Schedule.Subject?.Semester == null ? "General" : $"Semester {Schedule.Subject.Semester.Number} · {Schedule.Subject.Semester.Name}";
        public string CourseLabel => Schedule.Subject?.Course?.Code ?? "All courses";
    }

    public class ExamScheduleDayVm
    {
        public DateOnly Date { get; set; }
        public List<ExamScheduleItemVm> Items { get; set; } = new();
    }

    public class ExaminationPlanVm
    {
        public Examination Examination { get; set; } = null!;
        public List<ExamScheduleDayVm> Days { get; set; } = new();
        public List<Subject> AvailableSubjects { get; set; } = new();
        public List<Classroom> Classrooms { get; set; } = new();
        public int SubjectCount { get; set; }
        public int SemesterCount { get; set; }
        public bool HasSchedule => Days.Count > 0;
    }

    public async Task<ExaminationPlanVm?> BuildExaminationPlanAsync(int examId)
    {
        var exam = await _db.Examinations.AsNoTracking().Include(e => e.Course).Include(e => e.AcademicSession).FirstOrDefaultAsync(e => e.Id == examId);
        if (exam == null) return null;
        var schedules = await _db.ExamSchedules.AsNoTracking()
            .Include(x => x.Subject!).ThenInclude(s => s.Semester)
            .Include(x => x.Subject!).ThenInclude(s => s.Course)
            .Include(x => x.Subject!).ThenInclude(s => s.Teacher)
            .Include(x => x.Classroom)
            .Where(x => x.ExaminationId == examId)
            .OrderBy(x => x.Date).ThenBy(x => x.StartTime).ThenBy(x => x.Subject!.Semester!.Number).ThenBy(x => x.Subject!.Name)
            .ToListAsync();
        var availableSubjects = await _db.Subjects.AsNoTracking().Include(s => s.Semester).Include(s => s.Course).Include(s => s.Teacher)
            .Where(s => (exam.CourseId == null || s.CourseId == exam.CourseId) && (exam.SemesterId == null || s.SemesterId == exam.SemesterId) && s.SemesterId != null)
            .OrderBy(s => s.Semester!.Number).ThenBy(s => s.Name).ToListAsync();
        return new ExaminationPlanVm
        {
            Examination = exam,
            AvailableSubjects = availableSubjects,
            Classrooms = await _db.Classrooms.AsNoTracking().OrderBy(c => c.Name).ToListAsync(),
            SubjectCount = schedules.Select(x => x.SubjectId).Distinct().Count(),
            SemesterCount = schedules.Select(x => x.Subject?.SemesterId).Distinct().Count(),
            Days = schedules.GroupBy(x => x.Date).OrderBy(g => g.Key).Select(g => new ExamScheduleDayVm
            {
                Date = g.Key,
                Items = g.Select(x => new ExamScheduleItemVm { Schedule = x }).ToList()
            }).ToList()
        };
    }

    public async Task<string?> AddExamPaperAsync(int examId, int subjectId, DateOnly date, TimeOnly startTime, TimeOnly endTime, int? classroomId, decimal totalMarks)
    {
        if (endTime <= startTime) return "Paper end time must be after the start time.";
        if (totalMarks <= 0) return "Total marks must be greater than zero.";
        var exam = await _db.Examinations.FindAsync(examId);
        var subject = await _db.Subjects.Include(s => s.Semester).FirstOrDefaultAsync(s => s.Id == subjectId);
        if (exam == null || subject == null) return "Examination or subject was not found.";
        if (exam.CourseId != null && subject.CourseId != exam.CourseId) return "This subject does not belong to the examination course.";
        if (exam.SemesterId != null && subject.SemesterId != exam.SemesterId) return "This subject does not belong to the examination semester.";
        var existing = await _db.ExamSchedules.FirstOrDefaultAsync(x => x.ExaminationId == examId && x.SubjectId == subjectId);
        if (existing == null)
        {
            _db.ExamSchedules.Add(new ExamSchedule { ExaminationId = examId, SubjectId = subjectId, Date = date, StartTime = startTime, EndTime = endTime, ClassroomId = classroomId, TotalMarks = totalMarks });
        }
        else
        {
            existing.Date = date; existing.StartTime = startTime; existing.EndTime = endTime; existing.ClassroomId = classroomId; existing.TotalMarks = totalMarks; existing.IsDeleted = false;
        }
        if (date > exam.EndDate) exam.EndDate = date;
        await _db.SaveChangesAsync();
        return null;
    }

    public async Task<(int Created, int Semesters, DateOnly? LastDate)> GenerateExamScheduleAsync(int examId, bool replaceExisting = true)
    {
        var exam = await _db.Examinations.FirstAsync(e => e.Id == examId);
        var subjects = await _db.Subjects.AsNoTracking().Include(s => s.Semester).Include(s => s.Course)
            .Where(s => (exam.CourseId == null || s.CourseId == exam.CourseId) && (exam.SemesterId == null || s.SemesterId == exam.SemesterId))
            .Where(s => s.SemesterId != null)
            .OrderBy(s => s.Semester!.Number).ThenBy(s => s.Course!.Code).ThenBy(s => s.Name)
            .ToListAsync();
        if (replaceExisting)
        {
            var old = await _db.ExamSchedules.Where(x => x.ExaminationId == examId).ToListAsync();
            foreach (var item in old) item.IsDeleted = true;
        }
        if (subjects.Count == 0)
        {
            await _db.SaveChangesAsync();
            return (0, 0, null);
        }

        var groups = subjects.GroupBy(s => new { s.CourseId, s.SemesterId })
            .OrderBy(g => g.First().Semester!.Number).ThenBy(g => g.First().Course!.Code).ToList();
        var cursor = exam.StartDate;
        var created = 0;
        var lastDate = cursor;
        for (var paperIndex = 0; paperIndex < groups.Max(g => g.Count()); paperIndex++)
        {
            while (cursor.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) cursor = cursor.AddDays(1);
            foreach (var group in groups)
            {
                var subject = group.Skip(paperIndex).FirstOrDefault();
                if (subject == null) continue;
                _db.ExamSchedules.Add(new ExamSchedule
                {
                    ExaminationId = examId,
                    SubjectId = subject.Id,
                    Date = cursor,
                    StartTime = new TimeOnly(9, 0),
                    EndTime = new TimeOnly(12, 0),
                    TotalMarks = 100
                });
                created++;
            }
            lastDate = cursor;
            cursor = cursor.AddDays(1);
        }
        if (lastDate > exam.EndDate) exam.EndDate = lastDate;
        await _db.SaveChangesAsync();
        return (created, groups.Count, lastDate);
    }

    public async Task<MarkSheetVm> SheetAsync(
        int? examId,
        int? subjectId,
        IEnumerable<int>? allowedSubjectIds = null,
        int? departmentId = null,
        int? semesterId = null,
        string? studentQuery = null,
        IEnumerable<int>? allowedDepartmentIds = null)
    {
        var vm = new MarkSheetVm
        {
            DepartmentId = departmentId,
            SemesterId = semesterId,
            ExaminationId = examId,
            SubjectId = subjectId,
            StudentQuery = studentQuery
        };

        var allowedSubList = allowedSubjectIds?.Distinct().ToList();
        var allowedDeptList = allowedDepartmentIds?.Distinct().ToList();

        // 1. Departments dropdown (scoped to allowed departments / subjects when Teacher or HOD)
        IQueryable<Department> dq = _db.Departments.AsNoTracking().Where(d => d.IsActive);
        if (allowedDeptList != null)
            dq = dq.Where(d => allowedDeptList.Contains(d.Id));
        else if (allowedSubList != null)
        {
            var subDeptIds = await _db.Subjects.AsNoTracking()
                .Where(s => allowedSubList.Contains(s.Id) && s.Course != null)
                .Select(s => s.Course!.DepartmentId).Distinct().ToListAsync();
            dq = dq.Where(d => subDeptIds.Contains(d.Id));
        }
        vm.Departments = await dq.OrderBy(d => d.Name).ToListAsync();

        // If only 1 department is available, lock/default to it automatically
        if (vm.Departments.Count == 1)
            vm.DepartmentId = vm.Departments[0].Id;
        else if (vm.DepartmentId.HasValue && !vm.Departments.Any(d => d.Id == vm.DepartmentId.Value))
            vm.DepartmentId = null;

        // 2. Semesters dropdown (scoped to teacher's assigned semesters when allowedSubList is specified)
        var allSems = await _db.Semesters.AsNoTracking().OrderBy(s => s.Number).ToListAsync();
        if (allowedSubList != null)
        {
            var teacherSemIds = await _db.Subjects.AsNoTracking()
                .Where(s => allowedSubList.Contains(s.Id) && s.SemesterId != null)
                .Select(s => s.SemesterId!.Value)
                .Distinct()
                .ToListAsync();
            if (teacherSemIds.Count > 0)
                allSems = allSems.Where(s => teacherSemIds.Contains(s.Id)).ToList();
        }
        vm.Semesters = allSems;

        // 3. Examinations dropdown (scoped to selected department & semester + only exams relevant to that dept/semester)
        IQueryable<Examination> eq = _db.Examinations.AsNoTracking().Include(e => e.Course).Include(e => e.Semester);
        if (vm.DepartmentId.HasValue)
        {
            var did = vm.DepartmentId.Value;
            eq = eq.Where(e => e.CourseId == null || e.Course!.DepartmentId == did
                || _db.ExamSchedules.Any(es => es.ExaminationId == e.Id && es.Subject!.Course!.DepartmentId == did)
                || _db.Marks.Any(m => m.ExaminationId == e.Id && m.Subject!.Course!.DepartmentId == did));
        }
        else if (allowedDeptList != null && allowedDeptList.Count > 0)
        {
            eq = eq.Where(e => e.CourseId == null || allowedDeptList.Contains(e.Course!.DepartmentId));
        }
        if (vm.SemesterId.HasValue)
        {
            var semId = vm.SemesterId.Value;
            eq = eq.Where(e => e.SemesterId == null || e.SemesterId == semId
                || _db.ExamSchedules.Any(es => es.ExaminationId == e.Id && es.Subject!.SemesterId == semId));
        }
        vm.Exams = await eq.OrderByDescending(e => e.StartDate).ThenByDescending(e => e.Id).ToListAsync();

        // 4. Subjects dropdown (strictly scoped to assigned subjects, selected Department, and selected Semester!)
        IQueryable<Subject> sq = _db.Subjects.AsNoTracking().Include(s => s.Course).Include(s => s.Semester);
        if (allowedSubList != null)
            sq = sq.Where(s => allowedSubList.Contains(s.Id));
        if (vm.DepartmentId.HasValue)
            sq = sq.Where(s => s.Course!.DepartmentId == vm.DepartmentId.Value);
        if (vm.SemesterId.HasValue)
            sq = sq.Where(s => s.SemesterId == vm.SemesterId.Value);

        var exam = vm.Exams.FirstOrDefault(e => e.Id == examId);
        if (examId.HasValue && exam == null)
        {
            examId = null;
            vm.ExaminationId = null;
        }
        if (exam != null && allowedSubList == null)
        {
            // For Admin (not teacher-scoped), also respect exam's course/semester if no broader semester filter overrides it
            if (exam.CourseId.HasValue && !vm.DepartmentId.HasValue)
                sq = sq.Where(s => s.CourseId == exam.CourseId.Value);
            if (exam.SemesterId.HasValue && !vm.SemesterId.HasValue)
                sq = sq.Where(s => s.SemesterId == exam.SemesterId.Value);
        }
        vm.Subjects = await sq.OrderBy(s => s.Semester!.Number).ThenBy(s => s.Code).ThenBy(s => s.Name).ToListAsync();

        var subject = vm.Subjects.FirstOrDefault(s => s.Id == subjectId);
        if (subjectId.HasValue && subject == null)
        {
            subjectId = null;
            vm.SubjectId = null;
        }
        // When a Semester is selected, auto-select the first matching examination & subject if none is selected
        if (vm.SemesterId.HasValue)
        {
            if (exam == null && vm.Exams.Count > 0)
            {
                exam = vm.Exams.FirstOrDefault(e => e.SemesterId == vm.SemesterId.Value) ?? vm.Exams[0];
                vm.ExaminationId = exam.Id;
            }
            if (subject == null && vm.Subjects.Count > 0)
            {
                subject = vm.Subjects[0];
                vm.SubjectId = subject.Id;
            }
        }

        if (exam == null) return vm;
        vm.IsPublished = exam.IsPublished;
        if (subject == null) return vm;

        var marks = await _db.Marks.AsNoTracking()
            .Where(m => m.ExaminationId == exam.Id && m.SubjectId == subject.Id)
            .ToDictionaryAsync(m => m.StudentId);
        vm.TotalMarks = 100;

        // Strict per-semester roster: students with saved marks in this exam/subject, enrolled in this subject,
        // or with historical results/marks in this examination or semester, or currently in this semester.
        var targetSemesterId = vm.SemesterId ?? subject.SemesterId ?? exam.SemesterId;
        var enrolledStudentIds = await _db.Enrollments.AsNoTracking()
            .Where(e => e.SubjectId == subject.Id)
            .Select(e => e.StudentId).Distinct().ToListAsync();
        var examStudentIds = await _db.Results.AsNoTracking()
            .Where(r => r.ExaminationId == exam.Id)
            .Select(r => r.StudentId)
            .Union(_db.Marks.AsNoTracking().Where(m => m.ExaminationId == exam.Id).Select(m => m.StudentId))
            .Distinct()
            .ToListAsync();
        var markedStudentIds = marks.Keys.ToList();

        var studentQ = _db.Students.AsNoTracking()
            .Where(s =>
                markedStudentIds.Contains(s.Id)
                || examStudentIds.Contains(s.Id)
                || (s.Status == PersonStatus.Active && (
                    enrolledStudentIds.Contains(s.Id)
                    || (s.CourseId == subject.CourseId && (targetSemesterId == null || s.SemesterId == targetSemesterId)))));

        if (!string.IsNullOrWhiteSpace(studentQuery))
        {
            var pattern = $"%{studentQuery.Trim()}%";
            studentQ = studentQ.Where(s =>
                EF.Functions.ILike(s.FullName, pattern)
                || (s.RollNo != null && EF.Functions.ILike(s.RollNo, pattern))
                || (s.RegistrationNo != null && EF.Functions.ILike(s.RegistrationNo, pattern)));
        }

        var students = await studentQ
            .OrderBy(s => s.FullName.Contains("(mig)") ? 2 : (s.FullName.Contains("(SR)") || s.RollNo == null || s.RollNo == "" ? 1 : 0))
            .ThenBy(s => s.RollNo).ThenBy(s => s.FullName).ThenBy(s => s.RegistrationNo).ToListAsync();

        vm.Rows = students.Select(s =>
        {
            marks.TryGetValue(s.Id, out var m);
            return new MarkRowVm
            {
                StudentId = s.Id,
                Reg = !string.IsNullOrWhiteSpace(s.RollNo) ? s.RollNo : "-",
                RegistrationNo = s.RegistrationNo ?? "",
                Name = s.FullName,
                Presentation = m?.PresentationMarks,
                Quiz = m?.QuizMarks,
                Assignment = m?.AssignmentMarks,
                Midterm = m?.MidtermMarks,
                Final = m?.FinalMarks,
                Obtained = m?.ObtainedMarks
            };
        }).ToList();
        return vm;
    }

    public async Task<string?> SaveMarksAsync(
        int examId,
        int subjectId,
        decimal total,
        Dictionary<int, decimal?>? values,
        Dictionary<int, decimal?>? presentation = null,
        Dictionary<int, decimal?>? quiz = null,
        Dictionary<int, decimal?>? assignment = null,
        Dictionary<int, decimal?>? midterm = null,
        Dictionary<int, decimal?>? finalTerm = null)
    {
        total = 100m;
        var studentIds = new HashSet<int>();
        if (values != null) foreach (var k in values.Keys) studentIds.Add(k);
        if (presentation != null) foreach (var k in presentation.Keys) studentIds.Add(k);
        if (quiz != null) foreach (var k in quiz.Keys) studentIds.Add(k);
        if (assignment != null) foreach (var k in assignment.Keys) studentIds.Add(k);
        if (midterm != null) foreach (var k in midterm.Keys) studentIds.Add(k);
        if (finalTerm != null) foreach (var k in finalTerm.Keys) studentIds.Add(k);

        var existing = await _db.Marks.IgnoreQueryFilters()
            .Where(m => m.ExaminationId == examId && m.SubjectId == subjectId)
            .ToListAsync();

        foreach (var sid in studentIds)
        {
            decimal? p = presentation != null && presentation.TryGetValue(sid, out var pv) ? pv : null;
            decimal? q = quiz != null && quiz.TryGetValue(sid, out var qv) ? qv : null;
            decimal? a = assignment != null && assignment.TryGetValue(sid, out var av) ? av : null;
            decimal? mid = midterm != null && midterm.TryGetValue(sid, out var mv) ? mv : null;
            decimal? fin = finalTerm != null && finalTerm.TryGetValue(sid, out var fv) ? fv : null;
            decimal? obt = values != null && values.TryGetValue(sid, out var ov) ? ov : null;

            bool hasComponent = p != null || q != null || a != null || mid != null || fin != null;
            var row = existing.FirstOrDefault(m => m.StudentId == sid);

            if (!hasComponent && obt == null)
            {
                if (row != null) row.IsDeleted = true;
                continue;
            }

            decimal pVal, qVal, aVal, midVal, finVal, obtVal;
            if (hasComponent)
            {
                if (p is < 0 or > 10) return "Presentation marks must be between 0 and 10.";
                if (q is < 0 or > 5) return "Quiz marks must be between 0 and 5.";
                if (a is < 0 or > 5) return "Assignment marks must be between 0 and 5.";
                if (mid is < 0 or > 20) return "Mid Term marks must be between 0 and 20.";
                if (fin is < 0 or > 60) return "Final Term marks must be between 0 and 60.";

                pVal = p ?? 0m;
                qVal = q ?? 0m;
                aVal = a ?? 0m;
                midVal = mid ?? 0m;
                finVal = fin ?? 0m;
                obtVal = pVal + qVal + aVal + midVal + finVal;
            }
            else
            {
                if (obt is < 0 or > 100) return "Total obtained marks must be between 0 and 100.";
                obtVal = obt!.Value;
                pVal = Math.Clamp(Math.Round(obtVal * 0.10m, 1), 0m, 10m);
                qVal = Math.Clamp(Math.Round(obtVal * 0.05m, 1), 0m, 5m);
                aVal = Math.Clamp(Math.Round(obtVal * 0.05m, 1), 0m, 5m);
                midVal = Math.Clamp(Math.Round(obtVal * 0.20m, 1), 0m, 20m);
                finVal = Math.Clamp(obtVal - (pVal + qVal + aVal + midVal), 0m, 60m);
            }

            if (row == null)
            {
                _db.Marks.Add(new Mark
                {
                    ExaminationId = examId,
                    SubjectId = subjectId,
                    StudentId = sid,
                    PresentationMarks = pVal,
                    QuizMarks = qVal,
                    AssignmentMarks = aVal,
                    MidtermMarks = midVal,
                    FinalMarks = finVal,
                    TotalMarks = total,
                    ObtainedMarks = obtVal
                });
            }
            else
            {
                row.IsDeleted = false;
                row.PresentationMarks = pVal;
                row.QuizMarks = qVal;
                row.AssignmentMarks = aVal;
                row.MidtermMarks = midVal;
                row.FinalMarks = finVal;
                row.TotalMarks = total;
                row.ObtainedMarks = obtVal;
            }
        }
        await _db.SaveChangesAsync();
        await GenerateResultsAsync(examId);
        return null;
    }

    public async Task<int> GenerateResultsAsync(int examId)
    {
        var exam = await _db.Examinations.FirstAsync(e => e.Id == examId);
        var marks = await _db.Marks.Include(m => m.Subject).Where(m => m.ExaminationId == examId).ToListAsync();
        var results = await _db.Results.Where(r => r.ExaminationId == examId).ToListAsync();
        var pass = PassPercentage;
        int n = 0;
        var affectedStudents = new HashSet<int>();
        foreach (var g in marks.GroupBy(m => m.StudentId))
        {
            var total = g.Sum(m => m.TotalMarks); var got = g.Sum(m => m.ObtainedMarks);
            var pct = total == 0 ? 0 : Math.Round(got / total * 100, 2);

            // Credit-hour weighted Semester/Exam GPA (HEC 4.00 scale)
            decimal totalCredits = 0, qualityPoints = 0;
            foreach (var m in g)
            {
                var cr = Math.Max(1, m.Subject?.CreditHours ?? 3);
                var spct = m.TotalMarks == 0 ? 0 : (m.ObtainedMarks / m.TotalMarks * 100);
                totalCredits += cr;
                qualityPoints += GradeHelper.GradePoint(spct) * cr;
            }
            var gpa = totalCredits == 0 ? GradeHelper.GradePoint(pct) : Math.Round(qualityPoints / totalCredits, 2);

            var r = results.FirstOrDefault(x => x.StudentId == g.Key);
            if (r == null) { r = new Result { ExaminationId = examId, StudentId = g.Key }; _db.Results.Add(r); }
            r.TotalMarks = total; r.ObtainedMarks = got; r.Percentage = pct;
            r.Gpa = gpa;
            r.Cgpa = gpa;
            r.Grade = pct < pass ? "F" : GradeHelper.Grade(pct);
            r.IsPass = pct >= pass;
            r.IsPublished = exam.IsPublished;
            affectedStudents.Add(g.Key);
            n++;
        }
        await _db.SaveChangesAsync();

        // Update cumulative CGPA across all examinations for each student
        foreach (var sid in affectedStudents)
        {
            var allRes = await _db.Results.Where(r => r.StudentId == sid).OrderBy(r => r.ExaminationId).ThenBy(r => r.Id).ToListAsync();
            var running = new List<decimal>();
            foreach (var res in allRes)
            {
                running.Add(res.Gpa);
                res.Cgpa = Math.Round(running.Average(), 2);
            }
        }
        await _db.SaveChangesAsync();
        return n;
    }

    public async Task<string?> SetPublishedAsync(int examId, bool published)
    {
        var exam = await _db.Examinations.FirstOrDefaultAsync(e => e.Id == examId);
        if (exam == null) return "Examination was not found.";
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (published && exam.StartDate > today)
            return $"Cannot publish results for '{exam.Name}' because the examination starts on {exam.StartDate:dd MMM yyyy} and has not yet taken place.";

        exam.IsPublished = published;
        foreach (var r in await _db.Results.Where(r => r.ExaminationId == examId).ToListAsync()) r.IsPublished = published;
        if (published)
        {
            var uids = await _db.Results.Where(r => r.ExaminationId == examId).Select(r => r.Student!.UserId).Where(u => u != null).ToListAsync();
            foreach (var u in uids) _db.Notifications.Add(new Notification { UserId = u, Title = "Result published", Message = $"Results for {exam.Name} are now available.", Url = "/Student/Results" });
        }
        await _db.SaveChangesAsync();
        return null;
    }

    public async Task<MarksOverviewVm> BuildMarksOverviewAsync(
        string area,
        string controller,
        string title,
        int? studentId = null,
        int? departmentId = null,
        int? semesterId = null,
        int? subjectId = null,
        int? examinationId = null,
        string? q = null,
        int page = 1,
        int pageSize = 25,
        IEnumerable<int>? allowedSubjectIds = null,
        IEnumerable<int>? allowedDepartmentIds = null,
        int? academicSessionId = null)
    {
        var isStudent = string.Equals(area, "Student", StringComparison.OrdinalIgnoreCase);
        var todayDate = DateOnly.FromDateTime(DateTime.Today);
        var allowedSubList = allowedSubjectIds?.Distinct().ToList();
        var allowedDeptList = allowedDepartmentIds?.Distinct().ToList();

        var vm = new MarksOverviewVm
        {
            Title = title,
            Area = area,
            Controller = controller,
            IsStudentView = isStudent,
            DepartmentId = departmentId,
            SemesterId = semesterId,
            SubjectId = subjectId,
            ExaminationId = examinationId,
            AcademicSessionId = academicSessionId,
            Q = q
        };

        if (!isStudent)
        {
            vm.Sessions = await _db.AcademicSessions.AsNoTracking().Where(s => s.IsActive).OrderByDescending(s => s.StartDate).ToListAsync();
            if (academicSessionId.HasValue && !vm.Sessions.Any(s => s.Id == academicSessionId.Value)) { academicSessionId = null; vm.AcademicSessionId = null; }
            IQueryable<Department> dq = _db.Departments.AsNoTracking().Where(d => d.IsActive);
            if (allowedDeptList != null) dq = dq.Where(d => allowedDeptList.Contains(d.Id));
            else if (string.Equals(area, "HOD", StringComparison.OrdinalIgnoreCase) && departmentId.HasValue)
                dq = dq.Where(d => d.Id == departmentId.Value);
            vm.Departments = await dq.OrderBy(d => d.Name).ToListAsync();
            if (vm.Departments.Count == 1) vm.DepartmentId = vm.Departments[0].Id;
            else if (vm.DepartmentId.HasValue && !vm.Departments.Any(d => d.Id == vm.DepartmentId.Value)) vm.DepartmentId = null;
        }

        if (isStudent && studentId.HasValue)
        {
            vm.CurrentStudent = await _db.Students.AsNoTracking()
                .Include(s => s.Department)
                .Include(s => s.Course)
                .Include(s => s.Semester)
                .Include(s => s.AcademicSession)
                .FirstOrDefaultAsync(s => s.Id == studentId.Value);
        }

        IQueryable<Mark> mq = _db.Marks.AsNoTracking()
            .Include(m => m.Student!).ThenInclude(s => s.Department)
            .Include(m => m.Student!).ThenInclude(s => s.Course)
            .Include(m => m.Student!).ThenInclude(s => s.AcademicSession)
            .Include(m => m.Subject!).ThenInclude(s => s.Semester)
            .Include(m => m.Subject!).ThenInclude(s => s.Course!).ThenInclude(c => c.Department)
            .Include(m => m.Examination!).ThenInclude(e => e.Semester);

        if (isStudent)
        {
            var sid = studentId ?? -1;
            // Students must ONLY see marks for examinations that have taken place AND whose results have been officially published
            mq = mq.Where(m => m.StudentId == sid
                && m.Examination != null
                && m.Examination.IsPublished
                && m.Examination.StartDate <= todayDate
                && _db.Results.Any(r => r.StudentId == sid && r.ExaminationId == m.ExaminationId && r.IsPublished));
        }
        else
        {
            if (allowedSubList != null)
                mq = mq.Where(m => allowedSubList.Contains(m.SubjectId));
            if (academicSessionId.HasValue)
            {
                var sesId = academicSessionId.Value;
                mq = mq.Where(m => m.Student!.AcademicSessionId == sesId);
            }
            if (vm.DepartmentId.HasValue)
            {
                var did = vm.DepartmentId.Value;
                mq = mq.Where(m => m.Student!.DepartmentId == did || m.Subject!.Course!.DepartmentId == did);
            }
            else if (allowedDeptList != null)
            {
                mq = mq.Where(m => allowedDeptList.Contains(m.Student!.DepartmentId) || allowedDeptList.Contains(m.Subject!.Course!.DepartmentId));
            }
        }

        // Filter dropdown options strictly scoped to the current role/student (never exposing other students or unpublished exams to students!)
        var maxSemNo = isStudent && vm.CurrentStudent?.Course != null
            ? Math.Max(4, vm.CurrentStudent.Course.DurationYears * 2)
            : 8;
        vm.Semesters = await _db.Semesters.AsNoTracking().Where(s => s.Number <= maxSemNo).OrderBy(s => s.Number).ToListAsync();
        if (isStudent)
        {
            var myCourseId = vm.CurrentStudent?.CourseId ?? -1;
            var sid = studentId ?? -1;
            vm.Subjects = await _db.Subjects.AsNoTracking()
                .Include(s => s.Semester)
                .Where(s => _db.Marks.Any(m => m.StudentId == sid && m.SubjectId == s.Id && m.Examination != null && m.Examination.IsPublished && m.Examination.StartDate <= todayDate))
                .OrderBy(s => s.Semester!.Number).ThenBy(s => s.Code)
                .ToListAsync();
            vm.Examinations = await _db.Examinations.AsNoTracking()
                .Include(e => e.Semester)
                .Where(e => e.IsPublished && e.StartDate <= todayDate && (_db.Marks.Any(m => m.StudentId == sid && m.ExaminationId == e.Id) || _db.Results.Any(r => r.StudentId == sid && r.ExaminationId == e.Id && r.IsPublished)))
                .OrderByDescending(e => e.StartDate)
                .ToListAsync();

            var rq = _db.Results.AsNoTracking()
                .Include(r => r.Examination!).ThenInclude(e => e.Semester)
                .Where(r => r.StudentId == sid && r.IsPublished && r.Examination != null && r.Examination.IsPublished && r.Examination.StartDate <= todayDate);
            if (semesterId.HasValue)
                rq = rq.Where(r => r.Examination!.SemesterId == semesterId.Value);
            if (examinationId.HasValue)
                rq = rq.Where(r => r.ExaminationId == examinationId.Value);
            vm.Results = await rq.OrderBy(r => r.Examination!.Semester!.Number).ThenByDescending(r => r.Examination!.StartDate).ToListAsync();

            // Keep Semesters dropdown on Student Results scoped to semesters that actually have published results
            var publishedSemIds = await _db.Results.AsNoTracking()
                .Where(r => r.StudentId == sid && r.IsPublished && r.Examination != null && r.Examination.IsPublished && r.Examination.StartDate <= todayDate && r.Examination.SemesterId != null)
                .Select(r => r.Examination!.SemesterId!.Value)
                .Distinct()
                .ToListAsync();
            if (publishedSemIds.Count > 0)
                vm.Semesters = vm.Semesters.Where(s => publishedSemIds.Contains(s.Id)).ToList();
        }
        else
        {
            var subQ = _db.Subjects.AsNoTracking().Include(s => s.Semester).AsQueryable();
            var exQ = _db.Examinations.AsNoTracking().Include(e => e.Course).AsQueryable();
            if (allowedSubList != null)
            {
                subQ = subQ.Where(s => allowedSubList.Contains(s.Id));
                var teacherSemIds = await _db.Subjects.AsNoTracking()
                    .Where(s => allowedSubList.Contains(s.Id) && s.SemesterId != null)
                    .Select(s => s.SemesterId!.Value)
                    .Distinct()
                    .ToListAsync();
                if (teacherSemIds.Count > 0)
                    vm.Semesters = vm.Semesters.Where(s => teacherSemIds.Contains(s.Id)).ToList();
            }
            if (academicSessionId.HasValue)
            {
                var sesId = academicSessionId.Value;
                var dfilter = vm.DepartmentId;
                var maxStudentSemNum = await _db.Students.AsNoTracking()
                    .Where(st => st.AcademicSessionId == sesId && (!dfilter.HasValue || st.DepartmentId == dfilter.Value) && st.Semester != null)
                    .Select(st => (int?)st.Semester!.Number).MaxAsync() ?? 0;
                var maxMarksSemNum = await _db.Marks.AsNoTracking()
                    .Where(m => m.Student!.AcademicSessionId == sesId && (!dfilter.HasValue || m.Student.DepartmentId == dfilter.Value) && m.Subject!.Semester != null)
                    .Select(m => (int?)m.Subject!.Semester!.Number).MaxAsync() ?? 0;
                var maxProgressedSem = Math.Max(maxStudentSemNum, maxMarksSemNum);
                if (maxProgressedSem > 0)
                {
                    vm.Semesters = vm.Semesters.Where(s => s.Number <= maxProgressedSem).OrderBy(s => s.Number).ToList();
                    var validSemIds = vm.Semesters.Select(s => s.Id).ToList();
                    subQ = subQ.Where(s => s.SemesterId != null && validSemIds.Contains(s.SemesterId.Value));
                }
                else
                {
                    subQ = subQ.Where(s => s.Semester != null && s.Semester.AcademicSessionId == sesId);
                    vm.Semesters = vm.Semesters.Where(s => s.AcademicSessionId == sesId).ToList();
                }
                exQ = exQ.Where(e => e.AcademicSessionId == sesId || _db.Marks.Any(m => m.ExaminationId == e.Id && m.Student!.AcademicSessionId == sesId));
                if (semesterId.HasValue && !vm.Semesters.Any(s => s.Id == semesterId.Value)) { semesterId = null; vm.SemesterId = null; }
            }
            if (vm.DepartmentId.HasValue)
            {
                var did = vm.DepartmentId.Value;
                subQ = subQ.Where(s => s.Course!.DepartmentId == did);
                exQ = exQ.Where(e => e.CourseId == null || e.Course!.DepartmentId == did);
            }
            else if (allowedDeptList != null)
            {
                subQ = subQ.Where(s => allowedDeptList.Contains(s.Course!.DepartmentId));
                exQ = exQ.Where(e => e.CourseId == null || allowedDeptList.Contains(e.Course!.DepartmentId));
            }
            if (semesterId.HasValue)
            {
                subQ = subQ.Where(s => s.SemesterId == semesterId.Value);
                exQ = exQ.Where(e => e.SemesterId == null || e.SemesterId == semesterId.Value);
            }
            vm.Subjects = await subQ.OrderBy(s => s.Code).ToListAsync();
            vm.Examinations = await exQ.OrderByDescending(e => e.StartDate).ToListAsync();
        }

        if (subjectId.HasValue && !vm.Subjects.Any(s => s.Id == subjectId.Value))
        {
            subjectId = null;
            vm.SubjectId = null;
        }
        if (examinationId.HasValue && !vm.Examinations.Any(e => e.Id == examinationId.Value))
        {
            examinationId = null;
            vm.ExaminationId = null;
        }

        if (semesterId.HasValue)
        {
            mq = mq.Where(m => m.Subject!.SemesterId == semesterId.Value || m.Examination!.SemesterId == semesterId.Value);
        }
        if (subjectId.HasValue)
            mq = mq.Where(m => m.SubjectId == subjectId.Value);
        if (examinationId.HasValue)
            mq = mq.Where(m => m.ExaminationId == examinationId.Value);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var pattern = $"%{q.Trim()}%";
            if (isStudent)
            {
                mq = mq.Where(m =>
                    EF.Functions.ILike(m.Subject!.Name, pattern) ||
                    EF.Functions.ILike(m.Subject!.Code, pattern) ||
                    EF.Functions.ILike(m.Examination!.Name, pattern) ||
                    (m.Subject.Semester != null && EF.Functions.ILike(m.Subject.Semester.Name, pattern)) ||
                    (m.Examination.Semester != null && EF.Functions.ILike(m.Examination.Semester.Name, pattern)));
            }
            else
            {
                mq = mq.Where(m =>
                    EF.Functions.ILike(m.Student!.FullName, pattern) ||
                    (m.Student.RollNo != null && EF.Functions.ILike(m.Student.RollNo, pattern)) ||
                    (m.Student.RegistrationNo != null && EF.Functions.ILike(m.Student.RegistrationNo, pattern)) ||
                    EF.Functions.ILike(m.Subject!.Name, pattern) ||
                    EF.Functions.ILike(m.Subject!.Code, pattern) ||
                    EF.Functions.ILike(m.Examination!.Name, pattern));
            }
        }

        if (isStudent && !semesterId.HasValue && !subjectId.HasValue && !examinationId.HasValue && string.IsNullOrWhiteSpace(q))
        {
            // Organize student marks by semester: each page corresponds to one published semester (Load More appends the next semester)
            var distinctSemIds = await mq
                .Select(m => m.Subject != null && m.Subject.SemesterId != null ? m.Subject.SemesterId!.Value : (m.Examination != null && m.Examination.SemesterId != null ? m.Examination.SemesterId!.Value : 0))
                .Where(id => id > 0)
                .Distinct()
                .ToListAsync();

            var orderedSemIds = vm.Semesters
                .Where(s => distinctSemIds.Contains(s.Id))
                .OrderBy(s => s.Number)
                .Select(s => s.Id)
                .ToList();

            vm.TotalFiltered = await mq.CountAsync();
            if (orderedSemIds.Count > 0)
            {
                vm.Pages = orderedSemIds.Count;
                vm.Page = Math.Clamp(page, 1, vm.Pages);
                var targetSemId = orderedSemIds[vm.Page - 1];
                vm.Marks = await mq
                    .Where(m => m.Subject!.SemesterId == targetSemId || m.Examination!.SemesterId == targetSemId)
                    .OrderBy(m => m.Subject!.Semester!.Number)
                    .ThenByDescending(m => m.Examination!.StartDate)
                    .ThenBy(m => m.Subject!.Code)
                    .ToListAsync();
            }
            else
            {
                vm.Pages = 1;
                vm.Page = 1;
                vm.Marks = new List<Mark>();
            }
        }
        else
        {
            vm.TotalFiltered = await mq.CountAsync();
            vm.Pages = Math.Max(1, (int)Math.Ceiling(vm.TotalFiltered / (double)pageSize));
            vm.Page = Math.Clamp(page, 1, vm.Pages);

            vm.Marks = await mq
                .OrderBy(m => m.Subject!.Semester!.Number)
                .ThenByDescending(m => m.Examination!.StartDate)
                .ThenBy(m => m.Subject!.Code)
                .ThenBy(m => m.Student!.RollNo)
                .Skip((vm.Page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();
        }

        return vm;
    }

    public async Task<TranscriptVm?> BuildTranscriptAsync(int studentId, string area, int[]? selectedSemesters = null)
    {
        var isStudent = string.Equals(area, "Student", StringComparison.OrdinalIgnoreCase);
        var todayDate = DateOnly.FromDateTime(DateTime.Today);
        var st = await _db.Students.AsNoTracking()
            .Include(s => s.Department)
            .Include(s => s.Course)
            .Include(s => s.AcademicSession)
            .Include(s => s.Semester)
            .FirstOrDefaultAsync(s => s.Id == studentId);
        if (st == null) return null;

        var rq = _db.Results.AsNoTracking()
            .Include(r => r.Examination!).ThenInclude(e => e.Semester)
            .Where(r => r.StudentId == studentId && r.Examination != null && r.Examination.StartDate <= todayDate);
        if (isStudent)
            rq = rq.Where(r => r.IsPublished && r.Examination!.IsPublished);

        var results = await rq
            .OrderBy(r => r.Examination!.Semester!.Number).ThenBy(r => r.ExaminationId)
            .ToListAsync();

        var mq = _db.Marks.AsNoTracking()
            .Include(m => m.Subject)
            .Include(m => m.Examination)
            .Where(m => m.StudentId == studentId && m.Examination != null && m.Examination.StartDate <= todayDate);
        if (isStudent)
            mq = mq.Where(m => m.Examination!.IsPublished);

        var marks = await mq
            .OrderBy(m => m.Subject!.Id)
            .ToListAsync();

        var vm = new TranscriptVm
        {
            Student = st,
            Area = area,
            SelectedSemesters = selectedSemesters is { Length: > 0 }
                ? selectedSemesters.Where(x => x > 0).ToHashSet()
                : new HashSet<int>()
        };

        var allBlocks = new List<TranscriptSemesterBlock>();
        foreach (var r in results)
        {
            var semNum = r.Examination?.Semester?.Number ?? 1;
            var season = semNum % 2 == 1 ? "Fall" : "Spring";
            var title = $"Semester-{Roman(semNum)} ({season})";
            if (!vm.AvailableSemesters.Any(a => a.SemNumber == semNum))
                vm.AvailableSemesters.Add((semNum, title));

            var block = new TranscriptSemesterBlock
            {
                SemesterNumber = semNum,
                SemesterTitle = title,
                Gpa = r.Gpa
            };
            foreach (var m in marks.Where(x => x.ExaminationId == r.ExaminationId))
            {
                var pct = m.TotalMarks == 0 ? 0 : Math.Round(m.ObtainedMarks / m.TotalMarks * 100m, 0);
                var cr = m.Subject?.CreditHours ?? 3;
                block.Subjects.Add(new TranscriptSubjectRow
                {
                    Code = m.Subject?.Code ?? "",
                    Title = m.Subject?.Name ?? "",
                    CreditHours = cr,
                    PresentationMarks = m.PresentationMarks,
                    QuizMarks = m.QuizMarks,
                    AssignmentMarks = m.AssignmentMarks,
                    MidtermMarks = m.MidtermMarks,
                    FinalMarks = m.FinalMarks,
                    MarksPercent = pct,
                    Grade = cr == 0 ? (pct >= 50 ? "P" : "F") : (pct < 50 ? "F" : GradeHelper.Grade(pct))
                });
            }
            allBlocks.Add(block);
        }

        var filteredBlocks = vm.SelectedSemesters.Count > 0
            ? allBlocks.Where(b => vm.SelectedSemesters.Contains(b.SemesterNumber)).ToList()
            : allBlocks;

                for (int i = 0; i < filteredBlocks.Count; i++)
                {
                    var b = filteredBlocks[i];
                    // If a semester block has 0.00 GPA and all 0 marks after at least one active semester, it is an inactive later-semester placeholder
                    if (i > 0 && b.Gpa == 0m && b.Subjects.All(s => s.MarksPercent == 0m))
                    {
                        b.SemesterTitle = $"{b.SemesterTitle} [Inactive]";
                    }
                }
        vm.Semesters = filteredBlocks;
        vm.TotalCreditHours = filteredBlocks.Sum(b => b.Subjects.Sum(s => s.CreditHours));
        var lastOverallCgpa = results.LastOrDefault(r => r.Cgpa > 0)?.Cgpa;
        vm.Cgpa = vm.SelectedSemesters.Count == 0 && lastOverallCgpa.HasValue
            ? lastOverallCgpa.Value
            : (filteredBlocks.Count > 0 ? Math.Round(filteredBlocks.Average(b => b.Gpa), 2) : 0m);
        vm.OverallGrade = vm.Cgpa >= 4.00m ? "A" : vm.Cgpa >= 3.00m ? "B" : vm.Cgpa >= 2.00m ? "C" : "";
        return vm;
    }

    private static string Roman(int n) => n switch
    {
        1 => "I", 2 => "II", 3 => "III", 4 => "IV", 5 => "V", 6 => "VI", 7 => "VII", 8 => "VIII", _ => n.ToString()
    };

    public async Task<StudentResultDirectoryVm> BuildStudentResultDirectoryAsync(
        string area,
        string title,
        int? departmentId = null,
        int? academicSessionId = null,
        int? semesterId = null,
        int? examinationId = null,
        string? q = null,
        int page = 1,
        bool showDepartmentFilter = true,
        List<int>? allowedSubjectIds = null,
        List<int>? allowedDepartmentIds = null)
    {
        var vm = new StudentResultDirectoryVm
        {
            Area = area,
            Title = title,
            ShowDepartmentFilter = showDepartmentFilter,
            DepartmentId = departmentId,
            AcademicSessionId = academicSessionId,
            SemesterId = semesterId,
            ExaminationId = examinationId,
            Q = q,
            Page = Math.Max(1, page),
            Departments = await _db.Departments.AsNoTracking().Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync(),
            Sessions = await _db.AcademicSessions.AsNoTracking().OrderByDescending(s => s.StartDate).ToListAsync(),
            Semesters = await _db.Semesters.AsNoTracking().OrderBy(s => s.Number).ToListAsync()
        };

        var todayDate = DateOnly.FromDateTime(DateTime.Today);
        var rq = _db.Results.AsNoTracking()
            .Include(r => r.Student!).ThenInclude(s => s.Department)
            .Include(r => r.Student!).ThenInclude(s => s.Course)
            .Include(r => r.Student!).ThenInclude(s => s.AcademicSession)
            .Include(r => r.Student!).ThenInclude(s => s.Semester)
            .Include(r => r.Examination!).ThenInclude(e => e.Semester)
            .Where(r => r.Examination != null && r.Examination.StartDate <= todayDate);

        if (allowedDepartmentIds != null)
            vm.Departments = vm.Departments.Where(d => allowedDepartmentIds.Contains(d.Id)).ToList();
        if (allowedSubjectIds != null)
        {
            var teacherSemIds = await _db.Subjects.AsNoTracking()
                .Where(s => allowedSubjectIds.Contains(s.Id) && s.SemesterId != null)
                .Select(s => s.SemesterId!.Value)
                .Distinct()
                .ToListAsync();
            if (teacherSemIds.Count > 0)
                vm.Semesters = vm.Semesters.Where(s => teacherSemIds.Contains(s.Id)).ToList();
            rq = rq.Where(r => _db.Marks.Any(m => m.StudentId == r.StudentId && m.ExaminationId == r.ExaminationId && allowedSubjectIds.Contains(m.SubjectId)));
        }
        if (departmentId.HasValue)
            rq = rq.Where(r => r.Student!.DepartmentId == departmentId.Value);
        if (academicSessionId.HasValue)
            rq = rq.Where(r => r.Student!.AcademicSessionId == academicSessionId.Value);
        if (semesterId.HasValue)
            rq = rq.Where(r => r.Examination!.SemesterId == semesterId.Value);
        if (examinationId.HasValue)
            rq = rq.Where(r => r.ExaminationId == examinationId.Value);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            rq = rq.Where(r =>
                EF.Functions.ILike(r.Student!.FullName, $"%{term}%") ||
                (r.Student.FatherName != null && EF.Functions.ILike(r.Student.FatherName, $"%{term}%")) ||
                (r.Student.RollNo != null && EF.Functions.ILike(r.Student.RollNo, $"%{term}%")) ||
                (r.Student.RegistrationNo != null && EF.Functions.ILike(r.Student.RegistrationNo, $"%{term}%")));
        }

        var allResults = await rq
            .OrderBy(r => r.StudentId)
            .ThenBy(r => r.Examination!.Semester != null ? r.Examination.Semester.Number : 99)
            .ThenBy(r => r.ExaminationId)
            .ToListAsync();

        var grouped = allResults
            .Where(r => r.Student != null)
            .GroupBy(r => r.StudentId)
            .Select(g =>
            {
                var st = g.First().Student!;
                var maxProgramSem = Math.Max(4, (st.Course?.DurationYears ?? 4) * 2);
                // Deduplicate by actual completed semester number within the student's program duration
                var ordered = g
                    .Where(x => (x.Examination?.Semester?.Number ?? 1) <= maxProgramSem)
                    .GroupBy(x => x.Examination?.Semester?.Number ?? 1)
                    .OrderBy(sg => sg.Key)
                    .Select(sg => sg.OrderByDescending(x => x.ExaminationId).First())
                    .ToList();
                if (ordered.Count == 0)
                    ordered = g.OrderBy(x => x.Examination?.Semester?.Number ?? 99).ThenBy(x => x.ExaminationId).ToList();

                var last = ordered.Last();
                var cgpa = last.Cgpa > 0 ? last.Cgpa : Math.Round(ordered.Average(x => x.Gpa), 2);
                var avgPct = Math.Round(ordered.Average(x => x.Percentage), 1);
                var semList = string.Join(" · ", ordered.Select(x =>
                {
                    var sn = x.Examination?.Semester?.Number ?? 1;
                    return x.Gpa == 0m && x.ObtainedMarks == 0m && sn > 1 ? $"Sem-{Roman(sn)}: Inactive" : $"Sem-{Roman(sn)}: {x.Gpa:0.00}";
                }));
                var grade = cgpa >= 4.00m ? "A" : cgpa >= 3.00m ? "B" : cgpa >= 2.00m ? "C" : "-";
                return new StudentResultDirectoryRowVm
                {
                    StudentId = st.Id,
                    RollNo = st.RollNo ?? "-",
                    RegistrationNo = st.RegistrationNo ?? "-",
                    FullName = st.FullName,
                    FatherName = st.FatherName ?? "-",
                    DepartmentName = st.Department?.Name ?? "-",
                    CourseCode = st.Course?.Code ?? "-",
                    SessionName = st.AcademicSession?.Name ?? "-",
                    CurrentSemesterName = st.Semester?.Name ?? "-",
                    SemestersCompleted = ordered.Count,
                    SemestersSummary = semList,
                    LatestGpa = last.Gpa,
                    Cgpa = cgpa,
                    OverallPercentage = avgPct,
                    Grade = grade,
                    IsPass = cgpa >= 2.00m && last.IsPass
                };
            });

        // If user searched by prefix (e.g. "A", "Ab", "Abd"), rank name prefix matches first
        List<StudentResultDirectoryRowVm> sorted;
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            sorted = grouped
                .OrderBy(s => s.FullName.StartsWith(term, StringComparison.OrdinalIgnoreCase) ? 0
                            : s.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).Any(w => w.StartsWith(term, StringComparison.OrdinalIgnoreCase)) ? 1
                            : s.RollNo.StartsWith(term, StringComparison.OrdinalIgnoreCase) || s.RegistrationNo.StartsWith(term, StringComparison.OrdinalIgnoreCase) ? 2
                            : 3)
                .ThenBy(s => s.RollNo)
                .ThenBy(s => s.FullName)
                .ToList();
        }
        else
        {
            sorted = grouped.OrderBy(s => s.RollNo).ThenBy(s => s.FullName).ToList();
        }

        const int pageSize = 40;
        vm.TotalStudents = sorted.Count;
        vm.Pages = Math.Max(1, (int)Math.Ceiling(vm.TotalStudents / (double)pageSize));
        if (vm.Page > vm.Pages) vm.Page = vm.Pages;
        vm.Students = sorted.Skip((vm.Page - 1) * pageSize).Take(pageSize).ToList();
        return vm;
    }
}

public class FeeService
{
    private readonly AppDbContext _db;
    private readonly NumberService _nums;
    public FeeService(AppDbContext db, NumberService nums) { _db = db; _nums = nums; }

    public async Task<int> GenerateInvoicesAsync(int feeStructureId, DateOnly dueDate, int? departmentId)
    {
        var fs = await _db.FeeStructures.FirstAsync(f => f.Id == feeStructureId);
        var sq = _db.Students.Where(s => s.Status == PersonStatus.Active);
        if (fs.CourseId != null) sq = sq.Where(s => s.CourseId == fs.CourseId);
        if (departmentId != null) sq = sq.Where(s => s.DepartmentId == departmentId);
        var students = await sq.ToListAsync();
        var already = (await _db.StudentFees.Where(f => f.FeeStructureId == feeStructureId).Select(f => f.StudentId).ToListAsync()).ToHashSet();
        var schol = await _db.Scholarships.Where(s => s.IsActive).ToListAsync();
        int n = 0;
        foreach (var s in students.Where(s => !already.Contains(s.Id)))
        {
            var mine = schol.Where(x => x.StudentId == s.Id).ToList();
            var disc = Math.Min(fs.Amount, fs.Amount * mine.Sum(x => x.Percentage) / 100 + mine.Sum(x => x.FixedAmount));
            _db.StudentFees.Add(new StudentFee { StudentId = s.Id, FeeStructureId = fs.Id, Amount = fs.Amount, Discount = Math.Round(disc, 2), DueDate = dueDate, InvoiceNo = await _nums.NextInvoiceNoAsync() });
            await _db.SaveChangesAsync();
            if (s.UserId != null) _db.Notifications.Add(new Notification { UserId = s.UserId, Title = "New fee invoice", Message = $"{fs.Name}: Rs {fs.Amount - disc:N0} due {dueDate:dd MMM yyyy}", Url = "/Student/Fees" });
            n++;
        }
        await _db.SaveChangesAsync();
        return n;
    }

    public async Task RecalculateAsync(int studentFeeId)
    {
        var f = await _db.StudentFees.Include(x => x.Payments).FirstOrDefaultAsync(x => x.Id == studentFeeId);
        if (f == null) return;
        var paid = f.PaidAmount;
        f.Status = paid <= 0 ? FeeStatus.Unpaid : paid >= f.NetAmount ? FeeStatus.Paid : FeeStatus.Partial;
        await _db.SaveChangesAsync();
    }
}
