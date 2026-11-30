using System.Security.Claims;
using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Services;

public sealed class ExamPlannerFilters
{
    public int? DepartmentId { get; set; }
    public int? CourseId { get; set; }
    public int? SemesterId { get; set; }
    public int? SessionId { get; set; }
    public string? Search { get; set; }
}

public sealed class ExamPlannerItemVm
{
    public ExamSchedule Schedule { get; set; } = null!;
    public string SemesterLabel => Schedule.Subject?.Semester == null ? "General" : ExamBulkGridVm.CleanSemName(Schedule.Subject.Semester.Name, Schedule.Subject.Semester.Number);
    public string CourseLabel => Schedule.Subject?.Course?.Code ?? "All courses";
    public string DepartmentLabel => Schedule.Subject?.Course?.Department?.Name ?? "All departments";
}

public sealed class ExamPlannerDayVm
{
    public DateOnly Date { get; set; }
    public List<ExamPlannerItemVm> Items { get; set; } = new();
}

public sealed class ExamPlannerPreviewVm
{
    public List<ExamPlannerDayVm> Days { get; set; } = new();
    public List<string> Conflicts { get; set; } = new();
    public int TotalPapers => Days.Sum(d => d.Items.Count);
    public bool CanSave => TotalPapers > 0 && Conflicts.Count == 0;
}

public sealed class ExaminationPlannerVm
{
    public Examination Examination { get; set; } = null!;
    public bool IsHod { get; set; }
    public bool RequireDepartmentSelection => !IsHod && !Filters.DepartmentId.HasValue;
    public List<ExamPlannerDayVm> Days { get; set; } = new();
    public List<Subject> AvailableSubjects { get; set; } = new();
    public List<Classroom> Classrooms { get; set; } = new();
    public List<Teacher> Invigilators { get; set; } = new();
    public List<Department> Departments { get; set; } = new();
    public List<Course> Courses { get; set; } = new();
    public List<Semester> Semesters { get; set; } = new();
    public List<AcademicSession> Sessions { get; set; } = new();
    public List<Department> AllDepartments { get; set; } = new();
    public List<Course> AllCourses { get; set; } = new();
    public List<Subject> AllAvailableSubjects { get; set; } = new();
    public List<Teacher> AllInvigilators { get; set; } = new();
    public List<DepartmentScheduleStatusVm> DepartmentStatuses { get; set; } = new();
    public DepartmentScheduleStatusVm? CurrentDeptStatus { get; set; }
    public int UnscheduledSubjectCount { get; set; }
    public HashSet<int> ScheduledSubjectIds { get; set; } = new();
    public ExamPlannerFilters Filters { get; set; } = new();
    public ExamPlannerPreviewVm? Preview { get; set; }
    public string Area { get; set; } = "Admin";
    public string Controller { get; set; } = "Examinations";
    public int SubjectCount { get; set; }
    public int SemesterCount { get; set; }
    public bool HasSchedule => Days.Count > 0;
}

public sealed class ExamBulkRow
{
    public int RowNo { get; set; }
    public int? SubjectId { get; set; }
    public string? Date { get; set; }
    public string? StartTime { get; set; }
    public string? EndTime { get; set; }
    public int? ClassroomId { get; set; }
    public int? InvigilatorTeacherId { get; set; }
}

public sealed class ExamPlannerService
{
    private readonly AppDbContext _db;
    private readonly IHttpContextAccessor _http;
    public ExamPlannerService(AppDbContext db, IHttpContextAccessor http)
    {
        _db = db;
        _http = http;
    }

    private async Task<(string? UserId, string Name, string Role)> ResolveActorAsync(string actorRole)
    {
        var user = _http.HttpContext?.User;
        var uid = user?.FindFirstValue(ClaimTypes.NameIdentifier);
        string? fullName = null;
        if (!string.IsNullOrEmpty(uid))
        {
            fullName = await _db.Users.AsNoTracking().Where(u => u.Id == uid).Select(u => u.FullName).FirstOrDefaultAsync();
        }
        var name = !string.IsNullOrWhiteSpace(fullName)
            ? fullName
            : (user?.Identity?.Name ?? actorRole);
        return (uid, name, actorRole);
    }

    private IQueryable<Subject> EligibleSubjects(Examination exam) => _db.Subjects
        .Include(s => s.Semester)
        .Include(s => s.Teacher)
        .Include(s => s.Course!).ThenInclude(c => c.Department)
        .Where(s => (exam.DepartmentId == null || s.Course!.DepartmentId == exam.DepartmentId)
            && (exam.CourseId == null || s.CourseId == exam.CourseId)
            && (exam.SemesterId == null || s.SemesterId == exam.SemesterId)
            && s.SemesterId != null);

    public async Task<ExaminationPlannerVm?> BuildDashboardAsync(int examId, ExamPlannerFilters? filters = null, ExamPlannerPreviewVm? preview = null, bool isHod = false)
    {
        filters ??= new ExamPlannerFilters();
        var exam = await _db.Examinations.AsNoTracking().Include(e => e.Course).Include(e => e.AcademicSession).FirstOrDefaultAsync(e => e.Id == examId);
        if (exam == null) return null;

        var eligible = await EligibleSubjects(exam).AsNoTracking()
            .OrderBy(s => s.Semester!.Number).ThenBy(s => s.Course!.Code).ThenBy(s => s.Name)
            .ToListAsync();

        var allDepartments = eligible
            .Where(s => s.Course?.Department != null)
            .Select(s => s.Course!.Department!)
            .GroupBy(d => d.Id)
            .Select(g => g.First())
            .OrderBy(d => d.Name)
            .ToList();
        if (allDepartments.Count == 0 && !isHod)
        {
            allDepartments = await _db.Departments.AsNoTracking().OrderBy(d => d.Name).ToListAsync();
        }
        if (isHod && filters.DepartmentId.HasValue)
        {
            allDepartments = allDepartments.Where(d => d.Id == filters.DepartmentId.Value).ToList();
            if (allDepartments.Count == 0)
            {
                var hodDept = await _db.Departments.AsNoTracking().FirstOrDefaultAsync(d => d.Id == filters.DepartmentId.Value);
                if (hodDept != null) allDepartments.Add(hodDept);
            }
        }

        var allCourses = eligible
            .Where(s => s.Course != null && (!isHod || !filters.DepartmentId.HasValue || s.Course.DepartmentId == filters.DepartmentId.Value))
            .Select(s => s.Course!)
            .GroupBy(c => c.Id)
            .Select(g => g.First())
            .OrderBy(c => c.Name)
            .ToList();

        var courses = allCourses
            .Where(c => !filters.DepartmentId.HasValue || c.DepartmentId == filters.DepartmentId.Value)
            .ToList();
        if (filters.CourseId.HasValue) courses = courses.Where(c => c.Id == filters.CourseId.Value).ToList();

        var semesters = eligible
            .Where(s => s.Semester != null && (!filters.DepartmentId.HasValue || s.Course!.DepartmentId == filters.DepartmentId.Value) && (!filters.CourseId.HasValue || s.CourseId == filters.CourseId.Value))
            .Select(s => s.Semester!)
            .GroupBy(s => s.Id)
            .Select(g => g.First())
            .OrderBy(s => s.Number)
            .ToList();
        if (filters.SemesterId.HasValue) semesters = semesters.Where(s => s.Id == filters.SemesterId.Value).ToList();

        var allInvigilators = await _db.Teachers.AsNoTracking()
            .Include(t => t.Department)
            .Where(t => t.Status == PersonStatus.Active && (!isHod || !filters.DepartmentId.HasValue || t.DepartmentId == filters.DepartmentId.Value))
            .OrderBy(t => t.FullName)
            .ToListAsync();

        var schedules = await _db.ExamSchedules.AsNoTracking()
            .Include(x => x.Subject!).ThenInclude(s => s.Semester)
            .Include(x => x.Subject!).ThenInclude(s => s.Course!).ThenInclude(c => c.Department)
            .Include(x => x.Subject!).ThenInclude(s => s.Teacher)
            .Include(x => x.Classroom)
            .Include(x => x.Invigilator)
            .Where(x => x.ExaminationId == examId)
            .OrderBy(x => x.Date).ThenBy(x => x.StartTime).ThenBy(x => x.Subject!.Semester!.Number).ThenBy(x => x.Subject!.Name)
            .ToListAsync();

        var byDept = schedules
            .Where(x => x.Subject?.Course != null)
            .GroupBy(x => x.Subject!.Course!.DepartmentId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var deptStatuses = allDepartments.Select(d =>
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
                ExaminationId = exam.Id,
                ExaminationName = exam.Name,
                ExaminationStartDate = exam.StartDate,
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

        var allSessions = await _db.AcademicSessions.AsNoTracking().OrderByDescending(s => s.StartDate).ToListAsync();
        bool Match(Subject s) => (!filters.DepartmentId.HasValue || s.Course?.DepartmentId == filters.DepartmentId)
            && (!filters.CourseId.HasValue || s.CourseId == filters.CourseId)
            && (!filters.SemesterId.HasValue || s.SemesterId == filters.SemesterId)
            && (!filters.SessionId.HasValue || s.Semester?.AcademicSessionId == filters.SessionId)
            && (string.IsNullOrWhiteSpace(filters.Search) || s.Name.Contains(filters.Search, StringComparison.OrdinalIgnoreCase) || s.Code.Contains(filters.Search, StringComparison.OrdinalIgnoreCase));

        var requireDept = !isHod && !filters.DepartmentId.HasValue;
        var filteredSchedules = requireDept ? new List<ExamSchedule>() : schedules.Where(x => x.Subject != null && Match(x.Subject)).ToList();
        var filteredAvailable = eligible.Where(s => (!isHod || !filters.DepartmentId.HasValue || s.Course?.DepartmentId == filters.DepartmentId.Value) && Match(s)).ToList();
        var allAvailable = isHod && filters.DepartmentId.HasValue
            ? eligible.Where(s => s.Course?.DepartmentId == filters.DepartmentId.Value).ToList()
            : eligible;
        var scheduledIds = schedules.Select(x => x.SubjectId).ToHashSet();
        var unscheduledCount = filters.DepartmentId.HasValue
            ? eligible.Count(s => s.Course?.DepartmentId == filters.DepartmentId.Value && !scheduledIds.Contains(s.Id))
            : 0;

        return new ExaminationPlannerVm
        {
            Examination = exam,
            IsHod = isHod,
            Days = filteredSchedules.GroupBy(x => x.Date).OrderBy(g => g.Key).Select(g => new ExamPlannerDayVm { Date = g.Key, Items = g.Select(x => new ExamPlannerItemVm { Schedule = x }).ToList() }).ToList(),
            AvailableSubjects = filteredAvailable,
            Classrooms = await _db.Classrooms.AsNoTracking().OrderBy(c => c.Name).ToListAsync(),
            Invigilators = filters.DepartmentId.HasValue ? allInvigilators.Where(t => t.DepartmentId == filters.DepartmentId.Value).ToList() : allInvigilators,
            Departments = allDepartments,
            Courses = courses,
            Semesters = semesters,
            Sessions = allSessions,
            AllDepartments = allDepartments,
            AllCourses = allCourses,
            AllAvailableSubjects = allAvailable,
            AllInvigilators = allInvigilators,
            DepartmentStatuses = deptStatuses,
            CurrentDeptStatus = filters.DepartmentId.HasValue ? deptStatuses.FirstOrDefault(x => x.DepartmentId == filters.DepartmentId.Value) : null,
            UnscheduledSubjectCount = unscheduledCount,
            ScheduledSubjectIds = scheduledIds,
            Filters = filters,
            Preview = preview,
            SubjectCount = filteredSchedules.Select(x => x.SubjectId).Distinct().Count(),
            SemesterCount = filteredSchedules.Select(x => x.Subject?.SemesterId).Where(x => x.HasValue).Distinct().Count()
        };
    }

    private static bool Overlaps(TimeOnly aStart, TimeOnly aEnd, TimeOnly bStart, TimeOnly bEnd) => aStart < bEnd && bStart < aEnd;
    private static DateOnly NextWeekday(DateOnly date)
    {
        while (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) date = date.AddDays(1);
        return date;
    }

    public async Task<ExamPlannerPreviewVm> BuildAutoPreviewAsync(int examId, int? departmentScopeId = null)
    {
        var exam = await _db.Examinations.AsNoTracking().FirstAsync(e => e.Id == examId);
        var existingSchedules = await _db.ExamSchedules.AsNoTracking()
            .Include(x => x.Subject)
            .Where(x => x.ExaminationId == examId)
            .ToListAsync();
        var existingSubjectIds = existingSchedules.Select(x => x.SubjectId).ToHashSet();

        var subjects = await EligibleSubjects(exam).AsNoTracking()
            .Where(s => !existingSubjectIds.Contains(s.Id) && (!departmentScopeId.HasValue || s.Course!.DepartmentId == departmentScopeId.Value))
            .OrderBy(s => s.Semester!.Number).ThenBy(s => s.Course!.Code).ThenBy(s => s.Name)
            .ToListAsync();
        var rooms = await _db.Classrooms.AsNoTracking().OrderBy(c => c.Name).ToListAsync();
        var invigilators = await _db.Teachers.AsNoTracking()
            .Where(t => t.Status == PersonStatus.Active && (!departmentScopeId.HasValue || t.DepartmentId == departmentScopeId.Value))
            .OrderBy(t => t.FullName).ToListAsync();

        var preview = new ExamPlannerPreviewVm();
        if (subjects.Count == 0) { preview.Conflicts.Add("All eligible subjects already have scheduled papers, or no subjects with semester assignments match this examination."); return preview; }
        if (rooms.Count == 0) preview.Conflicts.Add("No classrooms exist. Add classrooms before generating an automatic schedule.");
        if (invigilators.Count == 0) preview.Conflicts.Add("No active teachers are available to invigilate papers.");

        var groups = subjects.GroupBy(s => new { s.CourseId, s.SemesterId }).OrderBy(g => g.First().Semester!.Number).ThenBy(g => g.First().Course!.Code).ToList();
        var subjectStudents = new Dictionary<int, HashSet<int>>();
        foreach (var subject in subjects)
            subjectStudents[subject.Id] = (await _db.Students.AsNoTracking().Where(s => s.Status == PersonStatus.Active && s.CourseId == subject.CourseId && s.SemesterId == subject.SemesterId).Select(s => s.Id).ToListAsync()).ToHashSet();

        var date = NextWeekday(exam.StartDate);
        var studentDays = new Dictionary<DateOnly, HashSet<int>>();
        var roomSlots = new Dictionary<(DateOnly Date, TimeOnly Start), HashSet<int>>();
        var invigilatorSlots = new Dictionary<(DateOnly Date, TimeOnly Start), HashSet<int>>();

        foreach (var ex in existingSchedules)
        {
            if (ex.ClassroomId.HasValue)
            {
                var slotKey = (ex.Date, new TimeOnly(ex.StartTime.Hour, 0));
                if (!roomSlots.TryGetValue(slotKey, out var rs)) { rs = new HashSet<int>(); roomSlots[slotKey] = rs; }
                rs.Add(ex.ClassroomId.Value);
            }
            if (ex.InvigilatorTeacherId.HasValue)
            {
                var slotKey = (ex.Date, new TimeOnly(ex.StartTime.Hour, 0));
                if (!invigilatorSlots.TryGetValue(slotKey, out var iset)) { iset = new HashSet<int>(); invigilatorSlots[slotKey] = iset; }
                iset.Add(ex.InvigilatorTeacherId.Value);
            }
            if (ex.Subject != null)
            {
                var existingStu = await _db.Students.AsNoTracking().Where(s => s.Status == PersonStatus.Active && s.CourseId == ex.Subject.CourseId && s.SemesterId == ex.Subject.SemesterId).Select(s => s.Id).ToListAsync();
                if (!studentDays.TryGetValue(ex.Date, out var sset)) { sset = new HashSet<int>(); studentDays[ex.Date] = sset; }
                sset.UnionWith(existingStu);
            }
        }

        for (var paperIndex = 0; paperIndex < groups.Max(g => g.Count()); paperIndex++)
        {
            foreach (var group in groups)
            {
                var subject = group.Skip(paperIndex).FirstOrDefault();
                if (subject == null) continue;
                var assigned = false;
                for (var attempts = 0; attempts < 90 && !assigned; attempts++)
                {
                    date = NextWeekday(date);
                    var studentsToday = studentDays.GetValueOrDefault(date) ?? new HashSet<int>();
                    if (studentsToday.Overlaps(subjectStudents[subject.Id])) { date = date.AddDays(1); continue; }
                    for (var slotIndex = 0; slotIndex < 8 && !assigned; slotIndex++)
                    {
                        var start = new TimeOnly(9, 0).AddHours(slotIndex * 3);
                        var end = start.AddHours(3);
                        var roomSet = roomSlots.GetValueOrDefault((date, start)) ?? new HashSet<int>();
                        var studentCount = subjectStudents[subject.Id].Count;
                        var room = rooms.Where(r => !roomSet.Contains(r.Id) && (r.Capacity <= 0 || r.Capacity >= studentCount)).FirstOrDefault()
                            ?? rooms.FirstOrDefault(r => !roomSet.Contains(r.Id));
                        var invSet = invigilatorSlots.GetValueOrDefault((date, start)) ?? new HashSet<int>();
                        var inv = invigilators.FirstOrDefault(t => t.Id != subject.TeacherId && !invSet.Contains(t.Id));
                        if (room == null || inv == null) continue;
                        if (room.Capacity > 0 && room.Capacity < studentCount)
                            preview.Conflicts.Add($"Capacity warning: {room.Name} has capacity {room.Capacity}, but {subject.Code} has {studentCount} active students.");
                        roomSet.Add(room.Id); roomSlots[(date, start)] = roomSet;
                        invSet.Add(inv.Id); invigilatorSlots[(date, start)] = invSet;
                        studentsToday.UnionWith(subjectStudents[subject.Id]); studentDays[date] = studentsToday;
                        preview.Days.Add(new ExamPlannerDayVm { Date = date, Items = new List<ExamPlannerItemVm> { new() { Schedule = new ExamSchedule { ExaminationId = examId, SubjectId = subject.Id, Subject = subject, Date = date, StartTime = start, EndTime = end, ClassroomId = room.Id, Classroom = room, InvigilatorTeacherId = inv.Id, Invigilator = inv, TotalMarks = 100, IsAnnounced = false } } } });
                        assigned = true;
                    }
                    if (!assigned) date = date.AddDays(1);
                }
                if (!assigned) preview.Conflicts.Add($"Could not place {subject.Code} ({subject.Name}) without a student, classroom or invigilator conflict.");
            }
            date = date.AddDays(1);
        }
        preview.Days = preview.Days.GroupBy(x => x.Date).OrderBy(g => g.Key).Select(g => new ExamPlannerDayVm { Date = g.Key, Items = g.SelectMany(x => x.Items).OrderBy(x => x.Schedule.StartTime).ThenBy(x => x.SemesterLabel).ToList() }).ToList();
        return preview;
    }

    public async Task<string?> SaveAutoPreviewAsync(int examId, int? departmentScopeId = null, string actorRole = Roles.Admin)
    {
        var preview = await BuildAutoPreviewAsync(examId, departmentScopeId);
        if (!preview.CanSave) return preview.Conflicts.Count == 0 ? "No papers could be generated." : string.Join(" ", preview.Conflicts);
        var exam = await _db.Examinations.FirstAsync(e => e.Id == examId);
        var actor = await ResolveActorAsync(actorRole);
        foreach (var item in preview.Days.SelectMany(d => d.Items))
        {
            var s = item.Schedule;
            var existing = await _db.ExamSchedules.FirstOrDefaultAsync(x => x.ExaminationId == examId && x.SubjectId == s.SubjectId);
            if (existing != null) continue; // Do not overwrite already created schedules
            _db.ExamSchedules.Add(new ExamSchedule
            {
                ExaminationId = examId,
                SubjectId = s.SubjectId,
                Date = s.Date,
                StartTime = s.StartTime,
                EndTime = s.EndTime,
                ClassroomId = s.ClassroomId,
                InvigilatorTeacherId = s.InvigilatorTeacherId,
                TotalMarks = 100,
                IsAnnounced = false,
                CreatedByUserId = actor.UserId,
                CreatedByName = actor.Name,
                CreatedByRole = actor.Role
            });
        }
        var lastDate = preview.Days.Max(d => d.Date); if (lastDate > exam.EndDate) exam.EndDate = lastDate;
        await _db.SaveChangesAsync();
        return null;
    }

    public static bool IsLabOrPracticalSubject(Subject? s) => IsLabOrPracticalSubject(s?.Code, s?.Name);

    public static bool IsLabOrPracticalSubject(string? code, string? name)
    {
        var c = (code ?? "").Trim();
        if (c.EndsWith("L", StringComparison.OrdinalIgnoreCase) ||
            c.EndsWith("_L", StringComparison.OrdinalIgnoreCase) ||
            c.EndsWith("-L", StringComparison.OrdinalIgnoreCase))
            return true;

        var n = (name ?? "").Trim();
        if (System.Text.RegularExpressions.Regex.IsMatch(n, @"\b(lab|laboratory|practical|lab\s*work|practical\s*work)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            return true;

        return false;
    }

    public async Task<List<SessionActiveSemesterInfoVm>> GetSessionActiveSemestersAsync(int? departmentScopeId = null)
    {
        var sessions = await _db.AcademicSessions.AsNoTracking().OrderByDescending(s => s.StartDate).ToListAsync();
        var result = new List<SessionActiveSemesterInfoVm>();

        foreach (var sess in sessions)
        {
            var stuQuery = _db.Students.AsNoTracking()
                .Where(s => s.AcademicSessionId == sess.Id && s.Status == PersonStatus.Active && s.SemesterId != null);

            if (departmentScopeId.HasValue)
            {
                stuQuery = stuQuery.Where(s => s.DepartmentId == departmentScopeId.Value || s.Course!.DepartmentId == departmentScopeId.Value);
            }

            var group = await stuQuery
                .GroupBy(s => s.Semester!)
                .Select(g => new { Semester = g.Key, StudentCount = g.Count() })
                .OrderByDescending(x => x.StudentCount)
                .FirstOrDefaultAsync();

            Semester? activeSem = group?.Semester;
            int stuCount = group?.StudentCount ?? 0;

            if (activeSem == null)
            {
                activeSem = await _db.Semesters.AsNoTracking()
                    .Where(s => s.AcademicSessionId == sess.Id)
                    .OrderByDescending(s => s.IsCurrent)
                    .ThenBy(s => s.Number)
                    .FirstOrDefaultAsync();
            }

            var item = new SessionActiveSemesterInfoVm
            {
                SessionId = sess.Id,
                SessionName = sess.Name,
                IsCurrent = sess.IsCurrent,
                ActiveSemesterId = activeSem?.Id,
                ActiveSemesterNumber = activeSem?.Number,
                ActiveSemesterName = activeSem != null ? ExamBulkGridVm.CleanSemName(activeSem.Name, activeSem.Number) : null,
                ActiveStudentCount = stuCount
            };

            if (activeSem != null)
            {
                var timetableSubjectIds = await _db.Timetables.AsNoTracking()
                    .Where(t => !t.IsDeleted && t.Subject != null && t.Subject.SemesterId == activeSem.Id)
                    .Select(t => t.SubjectId)
                    .Distinct()
                    .ToListAsync();

                var subQuery = _db.Subjects.AsNoTracking()
                    .Where(s => s.SemesterId == activeSem.Id);

                if (timetableSubjectIds.Count > 0)
                {
                    subQuery = subQuery.Where(s => timetableSubjectIds.Contains(s.Id));
                }

                if (departmentScopeId.HasValue)
                {
                    subQuery = subQuery.Where(s => s.Course != null && s.Course.DepartmentId == departmentScopeId.Value);
                }
                var subjects = await subQuery.ToListAsync();
                item.TheorySubjectCount = subjects.Count(s => !IsLabOrPracticalSubject(s));
                item.LabSubjectCount = subjects.Count(s => IsLabOrPracticalSubject(s));
            }

            result.Add(item);
        }

        return result;
    }

    public async Task<AutoExamWizardInitVm> GetWizardInitAsync(int examId, int? departmentScopeId = null, bool isHod = false, string area = "Admin", string controller = "Examinations")
    {
        var exam = await _db.Examinations.AsNoTracking().Include(e => e.Department).FirstOrDefaultAsync(e => e.Id == examId);
        if (exam == null) throw new InvalidOperationException("Examination not found.");

        var sessions = await GetSessionActiveSemestersAsync(departmentScopeId);

        var deptQuery = _db.Departments.AsNoTracking();
        if (departmentScopeId.HasValue)
        {
            deptQuery = deptQuery.Where(d => d.Id == departmentScopeId.Value);
        }
        else if (exam.DepartmentId.HasValue)
        {
            deptQuery = deptQuery.Where(d => d.Id == exam.DepartmentId.Value);
        }
        var depts = await deptQuery.OrderBy(d => d.Name).ToListAsync();
        var deptHodMap = depts.Where(d => d.HodTeacherId.HasValue).ToDictionary(d => d.Id, d => d.HodTeacherId!.Value);

        var classrooms = await _db.Classrooms.AsNoTracking().OrderBy(c => c.Name).Select(c => (object)new { c.Id, c.Name, c.Capacity }).ToListAsync();

        var teacherQuery = _db.Teachers.AsNoTracking().Where(t => t.Status == PersonStatus.Active);
        if (departmentScopeId.HasValue)
        {
            teacherQuery = teacherQuery.Where(t => t.DepartmentId == departmentScopeId.Value);
        }
        var teachers = await teacherQuery.OrderBy(t => t.FullName).ToListAsync();

        var teacherObjs = teachers.Select(t => (object)new
        {
            t.Id,
            Name = t.FullName + (deptHodMap.TryGetValue(t.DepartmentId, out var hId) && hId == t.Id ? " (HOD)" : ""),
            t.DepartmentId,
            IsHod = deptHodMap.TryGetValue(t.DepartmentId, out var hid) && hid == t.Id
        }).ToList();

        var existingSchedules = await _db.ExamSchedules.AsNoTracking()
            .Where(x => x.ExaminationId == examId && (!departmentScopeId.HasValue || x.Subject!.Course!.DepartmentId == departmentScopeId.Value))
            .ToListAsync();

        var hodDept = departmentScopeId.HasValue ? depts.FirstOrDefault(d => d.Id == departmentScopeId.Value) : null;

        return new AutoExamWizardInitVm
        {
            ExaminationId = exam.Id,
            ExaminationName = exam.Name,
            ExamStartDate = exam.StartDate,
            ExamEndDate = exam.EndDate,
            IsHod = isHod,
            Area = area,
            Controller = controller,
            HodDepartmentId = departmentScopeId,
            HodDepartmentName = hodDept?.Name,
            Sessions = sessions,
            Departments = depts.Select(d => (object)new { d.Id, d.Name, d.Code, HodTeacherId = deptHodMap.GetValueOrDefault(d.Id, 0) }).ToList(),
            Classrooms = classrooms,
            Teachers = teacherObjs,
            ExistingDraftCount = existingSchedules.Count(x => !x.IsAnnounced),
            ExistingAnnouncedCount = existingSchedules.Count(x => x.IsAnnounced)
        };
    }

    public async Task<AutoExamPreviewResultVm> GenerateAutoSchedulePreviewAsync(AutoExamGenerateRequest req, int? departmentScopeId = null, string actorRole = Roles.Admin)
    {
        var exam = await _db.Examinations.AsNoTracking().FirstOrDefaultAsync(e => e.Id == req.ExaminationId);
        if (exam == null) throw new InvalidOperationException("Examination not found.");

        var result = new AutoExamPreviewResultVm
        {
            ExaminationId = exam.Id,
            ExaminationName = exam.Name
        };

        List<int> targetDeptIds;
        if (departmentScopeId.HasValue)
        {
            targetDeptIds = new List<int> { departmentScopeId.Value };
        }
        else if (req.DepartmentIds != null && req.DepartmentIds.Count > 0)
        {
            targetDeptIds = req.DepartmentIds;
        }
        else if (exam.DepartmentId.HasValue)
        {
            targetDeptIds = new List<int> { exam.DepartmentId.Value };
        }
        else
        {
            targetDeptIds = await _db.Departments.AsNoTracking().Select(d => d.Id).ToListAsync();
        }

        if (req.SessionIds == null || req.SessionIds.Count == 0)
        {
            result.Warnings.Add("Please select at least one academic session to generate the timetable.");
            result.CanSave = false;
            return result;
        }

        var sessionActiveInfo = await GetSessionActiveSemestersAsync(departmentScopeId);
        var activeSemMap = new Dictionary<int, SessionActiveSemesterInfoVm>();
        var activeSemesterIds = new List<int>();

        foreach (var sessId in req.SessionIds)
        {
            var info = sessionActiveInfo.FirstOrDefault(s => s.SessionId == sessId);
            if (info != null && info.ActiveSemesterId.HasValue)
            {
                activeSemMap[sessId] = info;
                activeSemesterIds.Add(info.ActiveSemesterId.Value);
                result.ActiveSemestersSummary.Add($"{info.SessionName} → {info.ActiveSemesterName} ({info.ActiveStudentCount} active students)");
            }
        }

        if (activeSemesterIds.Count == 0)
        {
            result.Warnings.Add("None of the selected academic sessions have an active semester.");
            result.CanSave = false;
            return result;
        }

        // Source subjects from existing class timetables first
        var timetableSubjectIds = await _db.Timetables.AsNoTracking()
            .Where(t => !t.IsDeleted && t.Subject != null && activeSemesterIds.Contains(t.Subject.SemesterId ?? 0))
            .Select(t => t.SubjectId)
            .Distinct()
            .ToListAsync();

        var subQuery = _db.Subjects.AsNoTracking()
            .Include(s => s.Course!).ThenInclude(c => c.Department)
            .Include(s => s.Semester!).ThenInclude(sem => sem.AcademicSession)
            .Include(s => s.Teacher)
            .Where(s => activeSemesterIds.Contains(s.SemesterId ?? 0) && s.Course != null && targetDeptIds.Contains(s.Course.DepartmentId));

        if (timetableSubjectIds.Count > 0)
        {
            subQuery = subQuery.Where(s => timetableSubjectIds.Contains(s.Id));
        }

        var subjects = await subQuery
            .OrderBy(s => s.Course!.DepartmentId)
            .ThenBy(s => s.Semester!.AcademicSessionId)
            .ThenBy(s => s.Semester!.Number)
            .ThenBy(s => s.Code)
            .ToListAsync();

        var theorySubjects = new List<Subject>();
        var excludedLabs = new List<Subject>();

        foreach (var s in subjects)
        {
            if (IsLabOrPracticalSubject(s))
            {
                excludedLabs.Add(s);
            }
            else
            {
                theorySubjects.Add(s);
            }
        }

        result.ExcludedLabsCount = excludedLabs.Count;
        result.ExcludedLabNames = excludedLabs.Select(l => $"{l.Code} - {l.Name}").ToList();

        if (theorySubjects.Count == 0)
        {
            result.Warnings.Add("No eligible theory subjects found for the selected sessions and departments. (All subjects were either excluded as labs or none are registered).");
            result.CanSave = false;
            return result;
        }

        var existingSchedules = await _db.ExamSchedules.AsNoTracking()
            .Include(x => x.Subject!).ThenInclude(s => s.Course)
            .Where(x => x.ExaminationId == exam.Id && x.Subject != null && x.Subject.Course != null && targetDeptIds.Contains(x.Subject.Course.DepartmentId))
            .ToListAsync();

        result.ExistingAnnouncedCount = existingSchedules.Count(x => x.IsAnnounced);
        result.ExistingDraftCount = existingSchedules.Count(x => !x.IsAnnounced);
        result.HasExistingAnnounced = result.ExistingAnnouncedCount > 0;
        result.HasExistingDraft = result.ExistingDraftCount > 0;

        if (result.HasExistingAnnounced && !req.OverwriteExisting)
        {
            result.Warnings.Add($"Schedule already contains {result.ExistingAnnouncedCount} announced paper(s). Check 'Overwrite existing schedule' to replace them.");
            result.CanSave = false;
        }

        var classrooms = await _db.Classrooms.AsNoTracking().OrderBy(c => c.Name).ToListAsync();
        var departments = await _db.Departments.AsNoTracking().Where(d => targetDeptIds.Contains(d.Id)).ToListAsync();
        var deptHodMap = departments.Where(d => d.HodTeacherId.HasValue).ToDictionary(d => d.Id, d => d.HodTeacherId!.Value);

        var teachers = await _db.Teachers.AsNoTracking()
            .Where(t => t.Status == PersonStatus.Active && (!departmentScopeId.HasValue || t.DepartmentId == departmentScopeId.Value))
            .ToListAsync();

        var shifts = new List<(string Name, TimeOnly Start, TimeOnly End)>();
        if (TimeOnly.TryParse(req.MorningStartTime, out var mStart) && TimeOnly.TryParse(req.MorningEndTime, out var mEnd))
        {
            shifts.Add(("Morning", mStart, mEnd));
        }
        else
        {
            shifts.Add(("Morning", new TimeOnly(9, 0), new TimeOnly(12, 0)));
        }

        if (req.EnableAfternoonShift)
        {
            if (TimeOnly.TryParse(req.AfternoonStartTime, out var aStart) && TimeOnly.TryParse(req.AfternoonEndTime, out var aEnd))
            {
                shifts.Add(("Afternoon", aStart, aEnd));
            }
            else
            {
                shifts.Add(("Afternoon", new TimeOnly(13, 30), new TimeOnly(16, 30)));
            }
        }

        var offDays = (req.OffDays != null && req.OffDays.Count > 0) ? req.OffDays.ToHashSet() : new HashSet<int> { 5, 0 };
        var holidaySet = new HashSet<DateOnly>();
        if (!string.IsNullOrWhiteSpace(req.Holidays))
        {
            foreach (var hStr in req.Holidays.Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (DateOnly.TryParse(hStr.Trim(), out var hd)) holidaySet.Add(hd);
            }
        }

        DateOnly GetNextValidDate(DateOnly d)
        {
            while (offDays.Contains((int)d.DayOfWeek) || holidaySet.Contains(d))
            {
                d = d.AddDays(1);
            }
            return d;
        }

        var startDate = req.StartDate;
        if (startDate < exam.StartDate) startDate = exam.StartDate;
        startDate = GetNextValidDate(startDate);

        var deptGroups = theorySubjects.GroupBy(s => s.Course!.DepartmentId).ToList();

        foreach (var deptGroup in deptGroups)
        {
            var deptId = deptGroup.Key;
            var dept = departments.FirstOrDefault(d => d.Id == deptId);
            var hodTeacherId = deptHodMap.GetValueOrDefault(deptId, 0);
            var hodTeacher = teachers.FirstOrDefault(t => t.Id == hodTeacherId);
            var deptTeachers = teachers.Where(t => t.DepartmentId == deptId).ToList();

            var sessionSubGroups = deptGroup
                .GroupBy(s => s.Semester!.AcademicSessionId)
                .Select(g => g.ToList())
                .ToList();

            var maxSessionPapers = sessionSubGroups.Max(g => g.Count);

            var deptCurrentDate = startDate;
            var shiftIndex = 0;

            for (var paperIdx = 0; paperIdx < maxSessionPapers; paperIdx++)
            {
                deptCurrentDate = GetNextValidDate(deptCurrentDate);
                var curShift = shifts[shiftIndex % shifts.Count];

                var sessionOrder = 0;
                foreach (var sessGroup in sessionSubGroups)
                {
                    if (paperIdx >= sessGroup.Count) continue;
                    var sub = sessGroup[paperIdx];

                    Classroom? assignedRoom = null;
                    if (classrooms.Count > 0)
                    {
                        var roomIdx = (paperIdx + sessionOrder) % classrooms.Count;
                        assignedRoom = classrooms[roomIdx];
                    }

                    Teacher? assignedInvigilator = null;
                    bool isHodInv = false;

                    if (req.DefaultInvigilator == "HOD" && hodTeacher != null)
                    {
                        assignedInvigilator = hodTeacher;
                        isHodInv = true;
                    }
                    else if (deptTeachers.Count > 0)
                    {
                        var invIdx = (paperIdx + sessionOrder) % deptTeachers.Count;
                        assignedInvigilator = deptTeachers[invIdx];
                        isHodInv = assignedInvigilator.Id == hodTeacherId;
                    }
                    else if (teachers.Count > 0)
                    {
                        assignedInvigilator = teachers[0];
                    }

                    var previewPaper = new AutoExamPreviewPaperVm
                    {
                        TempId = $"p_{sub.Id}_{deptCurrentDate:yyyyMMdd}_{curShift.Name}_{sessionOrder}",
                        SubjectId = sub.Id,
                        SubjectCode = sub.Code,
                        SubjectName = sub.Name,
                        DepartmentId = deptId,
                        DepartmentName = dept?.Name ?? "Department",
                        DepartmentCode = dept?.Code ?? "",
                        CourseId = sub.CourseId,
                        CourseCode = sub.Course?.Code ?? "",
                        CourseName = sub.Course?.Name ?? "",
                        SessionId = sub.Semester!.AcademicSessionId ?? 0,
                        SessionName = sub.Semester!.AcademicSession?.Name ?? "",
                        SemesterId = sub.SemesterId ?? 0,
                        SemesterNumber = sub.Semester!.Number,
                        SemesterName = ExamBulkGridVm.CleanSemName(sub.Semester!.Name, sub.Semester!.Number),
                        Date = deptCurrentDate,
                        StartTime = curShift.Start,
                        EndTime = curShift.End,
                        ShiftName = curShift.Name,
                        ClassroomId = assignedRoom?.Id,
                        ClassroomName = assignedRoom?.Name,
                        InvigilatorId = assignedInvigilator?.Id,
                        InvigilatorName = assignedInvigilator?.FullName + (isHodInv ? " (HOD)" : ""),
                        IsHodInvigilator = isHodInv,
                        TotalMarks = 100
                    };

                    result.Papers.Add(previewPaper);
                    sessionOrder++;
                }

                if (shifts.Count > 1 && (shiftIndex % shifts.Count == 0))
                {
                    shiftIndex++;
                }
                else
                {
                    shiftIndex = 0;
                    deptCurrentDate = deptCurrentDate.AddDays(1);
                }
            }
        }

        result.TotalPapers = result.Papers.Count;
        result.TotalSessions = result.Papers.Select(p => p.SessionId).Distinct().Count();
        result.TotalDepartments = result.Papers.Select(p => p.DepartmentId).Distinct().Count();

        var maxDate = result.Papers.Select(p => p.Date).DefaultIfEmpty(exam.EndDate).Max();
        if (maxDate > exam.EndDate)
        {
            result.Warnings.Add($"Generated schedule extends to {maxDate:dd MMM yyyy}, which is after the configured examination end date ({exam.EndDate:dd MMM yyyy}). Saving will update the examination end date.");
        }

        return result;
    }

    public async Task<(bool Success, string Message, int SavedCount)> SaveAutoScheduleAsync(AutoExamSaveRequest req, int? departmentScopeId = null, string actorRole = Roles.Admin)
    {
        if (req.Papers == null || req.Papers.Count == 0)
            return (false, "No exam papers provided to save.", 0);

        var exam = await _db.Examinations.FirstOrDefaultAsync(e => e.Id == req.ExaminationId);
        if (exam == null) return (false, "Examination not found.", 0);

        List<int> targetDeptIds;
        if (departmentScopeId.HasValue)
        {
            targetDeptIds = new List<int> { departmentScopeId.Value };
        }
        else if (req.DepartmentIds != null && req.DepartmentIds.Count > 0)
        {
            targetDeptIds = req.DepartmentIds;
        }
        else
        {
            targetDeptIds = await _db.Departments.Select(d => d.Id).ToListAsync();
        }

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var actor = await ResolveActorAsync(actorRole);

            if (req.OverwriteExisting)
            {
                var existingToDelete = await _db.ExamSchedules
                    .Include(x => x.Subject!).ThenInclude(s => s.Course)
                    .Where(x => x.ExaminationId == exam.Id && x.Subject != null && x.Subject.Course != null && targetDeptIds.Contains(x.Subject.Course.DepartmentId))
                    .ToListAsync();

                _db.ExamSchedules.RemoveRange(existingToDelete);
                await _db.SaveChangesAsync();
            }

            var alreadyScheduledSubjectIds = await _db.ExamSchedules
                .Where(x => x.ExaminationId == exam.Id)
                .Select(x => x.SubjectId)
                .ToHashSetAsync();

            var saved = 0;
            var maxDate = exam.EndDate;

            foreach (var p in req.Papers)
            {
                if (!req.OverwriteExisting && alreadyScheduledSubjectIds.Contains(p.SubjectId))
                    continue;

                var schedule = new ExamSchedule
                {
                    ExaminationId = exam.Id,
                    SubjectId = p.SubjectId,
                    Date = p.Date,
                    StartTime = p.StartTime,
                    EndTime = p.EndTime,
                    ClassroomId = p.ClassroomId,
                    InvigilatorTeacherId = p.InvigilatorTeacherId,
                    TotalMarks = p.TotalMarks > 0 ? p.TotalMarks : 100,
                    IsAnnounced = req.PublishNow,
                    AnnouncedAt = req.PublishNow ? DateTime.UtcNow : null,
                    AnnouncedByName = req.PublishNow ? actor.Name : null,
                    AnnouncedByRole = req.PublishNow ? actor.Role : null,
                    CreatedByUserId = actor.UserId,
                    CreatedByName = actor.Name,
                    CreatedByRole = actor.Role
                };

                _db.ExamSchedules.Add(schedule);
                if (p.Date > maxDate) maxDate = p.Date;
                saved++;
            }

            if (maxDate > exam.EndDate)
            {
                exam.EndDate = maxDate;
            }

            await _db.SaveChangesAsync();

            if (req.PublishNow && saved > 0)
            {
                foreach (var dId in targetDeptIds)
                {
                    await AnnounceScheduleAsync(exam.Id, dId, actorRole);
                }
            }

            await tx.CommitAsync();

            var statusMsg = req.PublishNow
                ? $"Successfully generated and published {saved} examination paper(s) across {targetDeptIds.Count} department(s). Notifications sent to students, faculty, and HOD."
                : $"Successfully generated {saved} examination paper(s) as Draft. Click 'Announce & Send Notifications' when ready.";

            return (true, statusMsg, saved);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            return (false, $"An error occurred while saving the schedule: {ex.Message}", 0);
        }
    }

    public async Task<string?> AddManualAsync(int examId, int subjectId, DateOnly date, TimeOnly start, TimeOnly end, int classroomId, int invigilatorTeacherId, int? departmentScopeId = null, string actorRole = Roles.Admin)
    {
        if (end <= start) return "End time must be after start time.";
        var exam = await _db.Examinations.FindAsync(examId);
        if (exam == null) return "The examination was not found.";
        if (date < exam.StartDate || date > exam.EndDate) return "Paper date must be inside the examination date range.";
        var subject = await EligibleSubjects(exam).FirstOrDefaultAsync(s => s.Id == subjectId);
        if (subject == null) return "The subject is not eligible for this examination.";
        if (departmentScopeId.HasValue && subject.Course?.DepartmentId != departmentScopeId.Value) return "This subject is outside your department scope.";
        if (departmentScopeId.HasValue && !await _db.Teachers.AnyAsync(t => t.Id == invigilatorTeacherId && t.DepartmentId == departmentScopeId.Value)) return "The invigilator must belong to your department.";
        if (subject.TeacherId == invigilatorTeacherId) return "The subject's assigned teacher cannot invigilate the same paper.";
        if (!await _db.Classrooms.AnyAsync(c => c.Id == classroomId)) return "Selected classroom was not found.";
        var roomCapacity = await _db.Classrooms.Where(c => c.Id == classroomId).Select(c => c.Capacity).FirstAsync();
        if (!await _db.Teachers.AnyAsync(t => t.Id == invigilatorTeacherId && t.Status == PersonStatus.Active)) return "Selected invigilator is not active.";
        var studentCount = await _db.Students.CountAsync(s => s.Status == PersonStatus.Active && s.CourseId == subject.CourseId && s.SemesterId == subject.SemesterId);
        if (roomCapacity > 0 && roomCapacity < studentCount) return $"Classroom capacity {roomCapacity} is lower than the {studentCount} active students for this paper.";
        var others = await _db.ExamSchedules.Include(x => x.Subject).Where(x => x.ExaminationId == examId && x.SubjectId != subjectId && x.Date == date).ToListAsync();
        if (others.Any(x => x.ClassroomId == classroomId && Overlaps(x.StartTime, x.EndTime, start, end))) return "Classroom conflict: this room is already occupied in the selected time.";
        var isHodInvigilator = await _db.Departments.AnyAsync(d => (d.Id == subject.Course!.DepartmentId || (departmentScopeId.HasValue && d.Id == departmentScopeId.Value)) && d.HodTeacherId == invigilatorTeacherId);
        var isDeptTeacher = await _db.Teachers.AnyAsync(t => t.Id == invigilatorTeacherId && (t.DepartmentId == subject.Course!.DepartmentId || (departmentScopeId.HasValue && t.DepartmentId == departmentScopeId.Value)));
        var isAllowedMultiSessionDuty = isHodInvigilator || (isDeptTeacher && others.Where(x => x.InvigilatorTeacherId == invigilatorTeacherId && Overlaps(x.StartTime, x.EndTime, start, end)).All(x => x.Subject?.Course?.DepartmentId == subject.Course?.DepartmentId));
        if (!isAllowedMultiSessionDuty && others.Any(x => x.InvigilatorTeacherId == invigilatorTeacherId && Overlaps(x.StartTime, x.EndTime, start, end))) return "Invigilator conflict: this teacher is already assigned in the selected time.";
        var studentIds = await _db.Students.Where(s => s.Status == PersonStatus.Active && s.CourseId == subject.CourseId && s.SemesterId == subject.SemesterId).Select(s => s.Id).ToListAsync();
        foreach (var other in others)
        {
            var otherIds = await _db.Students.Where(s => s.Status == PersonStatus.Active && s.CourseId == other.Subject!.CourseId && s.SemesterId == other.Subject.SemesterId).Select(s => s.Id).ToListAsync();
            if (studentIds.Intersect(otherIds).Any() && Overlaps(other.StartTime, other.EndTime, start, end)) return "Student conflict: one or more students would have two papers at the same time.";
        }
        var existing = await _db.ExamSchedules.FirstOrDefaultAsync(x => x.ExaminationId == examId && x.SubjectId == subjectId);
        if (existing != null) return "This subject already has a paper in this examination. Choose another subject.";

        var actor = await ResolveActorAsync(actorRole);
        var paper = new ExamSchedule
        {
            ExaminationId = examId,
            SubjectId = subjectId,
            Date = date,
            StartTime = start,
            EndTime = end,
            ClassroomId = classroomId,
            InvigilatorTeacherId = invigilatorTeacherId,
            TotalMarks = 100,
            IsAnnounced = false,
            CreatedByUserId = actor.UserId,
            CreatedByName = actor.Name,
            CreatedByRole = actor.Role
        };
        _db.ExamSchedules.Add(paper);
        if (date > exam.EndDate) exam.EndDate = date;
        await _db.SaveChangesAsync();
        return null;
    }

    /// <summary>
    /// Saves every paper of the schedule grid together as a Draft (not announced). Each row is validated
    /// exactly like a single paper (clashes are also checked against the other rows of the grid). If any row is wrong, nothing is saved.
    /// </summary>
    public async Task<(int Saved, List<(int Row, string Message)> Errors, int? PrimaryDepartmentId)> AddBulkAsync(int examId, List<ExamBulkRow>? rows, int? departmentScopeId = null, string actorRole = Roles.Admin)
    {
        var errors = new List<(int Row, string Message)>();
        rows = (rows ?? new()).Where(r => r.SubjectId.HasValue || r.ClassroomId.HasValue || r.InvigilatorTeacherId.HasValue).ToList();
        if (rows.Count == 0) { errors.Add((0, "Add at least one exam paper (choose a subject) before saving.")); return (0, errors, departmentScopeId); }

        await using var tx = await _db.Database.BeginTransactionAsync();
        var saved = 0;
        foreach (var r in rows)
        {
            if (!r.SubjectId.HasValue) { errors.Add((r.RowNo, "Choose a subject.")); continue; }
            if (!DateOnly.TryParse(r.Date, out var date)) { errors.Add((r.RowNo, "Enter a valid exam date.")); continue; }
            if (!TimeOnly.TryParse(r.StartTime, out var start) || !TimeOnly.TryParse(r.EndTime, out var end)) { errors.Add((r.RowNo, "Enter a valid start and end time.")); continue; }
            if (!r.ClassroomId.HasValue) { errors.Add((r.RowNo, "Choose a classroom.")); continue; }
            if (!r.InvigilatorTeacherId.HasValue) { errors.Add((r.RowNo, "Choose an invigilator.")); continue; }
            var err = await AddManualAsync(examId, r.SubjectId.Value, date, start, end, r.ClassroomId.Value, r.InvigilatorTeacherId.Value, departmentScopeId, actorRole);
            if (err != null) errors.Add((r.RowNo, err)); else saved++;
        }
        if (errors.Count > 0) { await tx.RollbackAsync(); return (0, errors, departmentScopeId); }

        var primaryDeptId = departmentScopeId;
        if (!primaryDeptId.HasValue)
        {
            var firstSubId = rows.FirstOrDefault(r => r.SubjectId.HasValue)?.SubjectId;
            if (firstSubId.HasValue)
            {
                primaryDeptId = await _db.Subjects.AsNoTracking()
                    .Where(s => s.Id == firstSubId.Value)
                    .Select(s => (int?)s.Course!.DepartmentId)
                    .FirstOrDefaultAsync();
            }
        }
        await tx.CommitAsync();
        return (saved, errors, primaryDeptId);
    }

    public async Task<string?> UpdateManualAsync(int scheduleId, DateOnly date, TimeOnly start, TimeOnly end, int classroomId, int invigilatorTeacherId, int? departmentScopeId = null)
    {
        if (end <= start) return "End time must be after start time.";
        var schedule = await _db.ExamSchedules.Include(x => x.Subject).ThenInclude(s => s!.Course).FirstOrDefaultAsync(x => x.Id == scheduleId);
        if (schedule == null) return "Exam paper schedule record not found.";

        var exam = await _db.Examinations.FindAsync(schedule.ExaminationId);
        if (exam == null) return "Examination not found.";
        if (date < exam.StartDate || date > exam.EndDate) return "Paper date must be inside the examination date range.";

        var subject = await EligibleSubjects(exam).FirstOrDefaultAsync(s => s.Id == schedule.SubjectId);
        if (subject == null) return "The subject is not eligible for this examination.";
        if (departmentScopeId.HasValue && subject.Course?.DepartmentId != departmentScopeId.Value) return "This subject is outside your department scope.";
        if (departmentScopeId.HasValue && !await _db.Teachers.AnyAsync(t => t.Id == invigilatorTeacherId && t.DepartmentId == departmentScopeId.Value)) return "The invigilator must belong to your department.";
        if (subject.TeacherId == invigilatorTeacherId) return "The subject's assigned teacher cannot invigilate the same paper.";

        if (!await _db.Classrooms.AnyAsync(c => c.Id == classroomId)) return "Selected classroom was not found.";
        var roomCapacity = await _db.Classrooms.Where(c => c.Id == classroomId).Select(c => c.Capacity).FirstAsync();
        if (!await _db.Teachers.AnyAsync(t => t.Id == invigilatorTeacherId && t.Status == PersonStatus.Active)) return "Selected invigilator is not active.";

        var studentCount = await _db.Students.CountAsync(s => s.Status == PersonStatus.Active && s.CourseId == subject.CourseId && s.SemesterId == subject.SemesterId);
        if (roomCapacity > 0 && roomCapacity < studentCount) return $"Classroom capacity {roomCapacity} is lower than the {studentCount} active students for this paper.";

        var others = await _db.ExamSchedules.Include(x => x.Subject).Where(x => x.ExaminationId == exam.Id && x.Id != scheduleId && x.Date == date).ToListAsync();
        if (others.Any(x => x.ClassroomId == classroomId && Overlaps(x.StartTime, x.EndTime, start, end))) return "Classroom conflict: this room is already occupied in the selected time.";
        var isHodInvigilator = await _db.Departments.AnyAsync(d => (d.Id == subject.Course!.DepartmentId || (departmentScopeId.HasValue && d.Id == departmentScopeId.Value)) && d.HodTeacherId == invigilatorTeacherId);
        var isDeptTeacher = await _db.Teachers.AnyAsync(t => t.Id == invigilatorTeacherId && (t.DepartmentId == subject.Course!.DepartmentId || (departmentScopeId.HasValue && t.DepartmentId == departmentScopeId.Value)));
        var isAllowedMultiSessionDuty = isHodInvigilator || (isDeptTeacher && others.Where(x => x.InvigilatorTeacherId == invigilatorTeacherId && Overlaps(x.StartTime, x.EndTime, start, end)).All(x => x.Subject?.Course?.DepartmentId == subject.Course?.DepartmentId));
        if (!isAllowedMultiSessionDuty && others.Any(x => x.InvigilatorTeacherId == invigilatorTeacherId && Overlaps(x.StartTime, x.EndTime, start, end))) return "Invigilator conflict: this teacher is already assigned in the selected time.";

        var studentIds = await _db.Students.Where(s => s.Status == PersonStatus.Active && s.CourseId == subject.CourseId && s.SemesterId == subject.SemesterId).Select(s => s.Id).ToListAsync();
        foreach (var other in others)
        {
            var otherIds = await _db.Students.Where(s => s.Status == PersonStatus.Active && s.CourseId == other.Subject!.CourseId && s.SemesterId == other.Subject.SemesterId).Select(s => s.Id).ToListAsync();
            if (studentIds.Intersect(otherIds).Any() && Overlaps(other.StartTime, other.EndTime, start, end)) return "Student conflict: one or more students would have two papers at the same time.";
        }

        schedule.Date = date;
        schedule.StartTime = start;
        schedule.EndTime = end;
        schedule.ClassroomId = classroomId;
        schedule.InvigilatorTeacherId = invigilatorTeacherId;
        if (date > exam.EndDate) exam.EndDate = date;

        await _db.SaveChangesAsync();
        return null;
    }

    public async Task<string?> DeleteManualAsync(int scheduleId, int? departmentScopeId = null)
    {
        var schedule = await _db.ExamSchedules.Include(x => x.Subject).ThenInclude(s => s!.Course).FirstOrDefaultAsync(x => x.Id == scheduleId);
        if (schedule == null) return "Exam paper schedule record not found.";
        if (departmentScopeId.HasValue && schedule.Subject?.Course?.DepartmentId != departmentScopeId.Value) return "This paper is outside your department scope.";

        _db.ExamSchedules.Remove(schedule);
        await _db.SaveChangesAsync();
        return null;
    }

    /// <summary>Deletes several exam papers together (each paper is checked against the department scope).</summary>
    public async Task<(int Deleted, List<string> Errors)> DeleteBulkAsync(IEnumerable<int>? scheduleIds, int? departmentScopeId = null)
    {
        var errors = new List<string>(); var n = 0;
        foreach (var id in (scheduleIds ?? Array.Empty<int>()).Distinct())
        {
            var err = await DeleteManualAsync(id, departmentScopeId);
            if (err == null) n++; else errors.Add(err);
        }
        return (n, errors);
    }

    public async Task<string?> AnnounceScheduleAsync(int examId, int? departmentScopeId = null, string actorRole = Roles.Admin)
    {
        var exam = await _db.Examinations.Include(e => e.Course).FirstOrDefaultAsync(e => e.Id == examId);
        if (exam == null) return "Examination not found.";

        var papers = await _db.ExamSchedules
            .Include(x => x.Subject!).ThenInclude(s => s.Course!).ThenInclude(c => c.Department)
            .Where(x => x.ExaminationId == examId && (!departmentScopeId.HasValue || x.Subject!.Course!.DepartmentId == departmentScopeId.Value))
            .ToListAsync();

        if (papers.Count == 0)
            return departmentScopeId.HasValue
                ? "No exam papers have been scheduled for this department in the selected examination yet. Save the schedule before announcing."
                : "No papers have been scheduled for this examination yet. Add papers before announcing.";

        var actor = await ResolveActorAsync(actorRole);
        var now = DateTime.UtcNow;
        foreach (var p in papers)
        {
            p.IsAnnounced = true;
            p.AnnouncedAt = now;
            p.AnnouncedByName = actor.Name;
            p.AnnouncedByRole = actor.Role;
        }

        var deptIds = papers.Where(p => p.Subject?.Course != null).Select(p => p.Subject!.Course!.DepartmentId).Distinct().ToList();
        if (departmentScopeId.HasValue && !deptIds.Contains(departmentScopeId.Value)) deptIds.Add(departmentScopeId.Value);

        var deptNames = papers.Where(p => p.Subject?.Course?.Department != null)
            .Select(p => p.Subject!.Course!.Department!.Name).Distinct().OrderBy(n => n).ToList();
        var deptLabel = deptNames.Count > 0 ? string.Join(", ", deptNames) : "selected department(s)";

        var courseIds = papers.Where(p => p.Subject != null).Select(p => p.Subject!.CourseId).Distinct().ToList();
        if (exam.CourseId.HasValue && !departmentScopeId.HasValue && !courseIds.Contains(exam.CourseId.Value))
            courseIds.Add(exam.CourseId.Value);
        var subjectIds = papers.Select(p => p.SubjectId).Distinct().ToList();

        var notifiedUserIds = new HashSet<string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(actor.UserId))
            notifiedUserIds.Add(actor.UserId); // Never send a notification to the announcer themselves

        void AddNotification(string? userId, string title, string message, string url)
        {
            if (string.IsNullOrWhiteSpace(userId) || !notifiedUserIds.Add(userId)) return;
            _db.Notifications.Add(new Notification { UserId = userId, Title = title, Message = message, Url = url });
        }

        // 1. Notify Department HOD(s)
        var hodDeptUserIds = await _db.Departments
            .Where(d => deptIds.Contains(d.Id) && d.HodTeacher != null && d.HodTeacher.UserId != null)
            .Select(d => d.HodTeacher!.UserId!)
            .ToListAsync();

        var hodRoleIds = await _db.Roles.Where(r => r.Name == Roles.HOD).Select(r => r.Id).ToListAsync();
        var hodTeacherUserIds = await _db.Teachers
            .Where(t => deptIds.Contains(t.DepartmentId) && t.UserId != null && _db.UserRoles.Any(ur => ur.UserId == t.UserId && hodRoleIds.Contains(ur.RoleId)))
            .Select(t => t.UserId!)
            .ToListAsync();

        foreach (var uid in hodDeptUserIds.Concat(hodTeacherUserIds).Distinct())
        {
            AddNotification(
                uid,
                $"Exam Schedule Announced: {exam.Name} ({deptLabel})",
                $"The {deptLabel} examination schedule for {exam.Name} ({papers.Count} paper(s)) has been announced by {actor.Role} ({actor.Name}).",
                $"/HOD/ExamSchedules?examinationId={exam.Id}");
        }

        // 2. Notify Admins (only when announced by a non-Admin role such as HOD; Admin never receives a notification about their own announcement)
        if (!string.Equals(actor.Role, Roles.Admin, StringComparison.OrdinalIgnoreCase) && !string.Equals(actorRole, Roles.Admin, StringComparison.OrdinalIgnoreCase))
        {
            var adminRoleIds = await _db.Roles.Where(r => r.Name == Roles.Admin).Select(r => r.Id).ToListAsync();
            var adminUserIds = await _db.UserRoles
                .Where(ur => adminRoleIds.Contains(ur.RoleId))
                .Join(_db.Users.Where(u => u.IsActive && u.IsApproved), ur => ur.UserId, u => u.Id, (ur, u) => u.Id)
                .Distinct()
                .ToListAsync();
            var adminUrl = departmentScopeId.HasValue
                ? $"/Admin/ExamSchedules?examinationId={exam.Id}&departmentId={departmentScopeId.Value}"
                : $"/Admin/ExamSchedules?examinationId={exam.Id}";
            foreach (var uid in adminUserIds)
            {
                AddNotification(
                    uid,
                    $"Exam Schedule Announced: {exam.Name} ({deptLabel})",
                    $"The {deptLabel} examination schedule for {exam.Name} ({papers.Count} paper(s)) has been announced by {actor.Role} ({actor.Name}).",
                    adminUrl);
            }
        }

        // 3. Notify Department Teachers + Assigned Invigilators / Subject Teachers
        var deptTeacherUserIds = await _db.Teachers
            .Where(t => t.Status == PersonStatus.Active && deptIds.Contains(t.DepartmentId) && t.UserId != null)
            .Select(t => t.UserId!)
            .ToListAsync();
        var dutyTeacherIds = papers.SelectMany(p => new[] { p.InvigilatorTeacherId, p.Subject?.TeacherId })
            .Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        var dutyTeacherUserIds = dutyTeacherIds.Count == 0
            ? new List<string>()
            : await _db.Teachers.Where(t => dutyTeacherIds.Contains(t.Id) && t.UserId != null).Select(t => t.UserId!).ToListAsync();

        foreach (var uid in deptTeacherUserIds.Concat(dutyTeacherUserIds).Distinct())
        {
            AddNotification(
                uid,
                $"Exam Schedule Announced: {exam.Name} ({deptLabel})",
                $"The {deptLabel} examination schedule for {exam.Name} ({papers.Count} paper(s)) is now announced. Check your dashboard for invigilation duties and paper dates.",
                "/Teacher/Dashboard");
        }

        // 4. Notify Department / Program / Enrolled Students
        var enrolledStudentIds = await _db.Enrollments
            .Where(e => subjectIds.Contains(e.SubjectId))
            .Select(e => e.StudentId)
            .Distinct()
            .ToListAsync();
        var studentUserIds = await _db.Students
            .Where(s => s.Status == PersonStatus.Active && s.UserId != null &&
                (courseIds.Contains(s.CourseId) || deptIds.Contains(s.DepartmentId) || enrolledStudentIds.Contains(s.Id)))
            .Select(s => s.UserId!)
            .Distinct()
            .ToListAsync();

        foreach (var uid in studentUserIds)
        {
            AddNotification(
                uid,
                $"Exam Schedule Announced: {exam.Name} ({deptLabel})",
                $"The {deptLabel} examination schedule for {exam.Name} ({papers.Count} paper(s)) has been announced. View your exam dates on your dashboard.",
                "/Student/Dashboard");
        }

        await _db.SaveChangesAsync();
        return null;
    }
}
