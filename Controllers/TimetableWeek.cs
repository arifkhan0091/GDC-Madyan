using CollegeMS.Data;
using CollegeMS.Models;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Controllers;

public class TimetableDayVm
{
    public DayOfWeek Day { get; set; }
    public bool IsToday { get; set; }
    public List<Timetable> Items { get; set; } = new();
}

public class TimetableEditorOption
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public int? DepartmentId { get; set; }
    public List<int> DepartmentIds { get; set; } = new();
    public int? CourseId { get; set; }
    public int? SemesterId { get; set; }
    public int? TeacherId { get; set; }
    public int? Capacity { get; set; }
}

public static class TeacherDepartmentHelper
{
    public static HashSet<int> ParseIds(string? raw, int? primaryDeptId = null)
    {
        var set = new HashSet<int>();
        if (primaryDeptId is > 0) set.Add(primaryDeptId.Value);
        if (!string.IsNullOrWhiteSpace(raw))
        {
            foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (int.TryParse(part, out var id) && id > 0)
                    set.Add(id);
        }
        return set;
    }

    public static string? FormatAdditionalIds(IEnumerable<int>? ids, int? primaryDeptId = null)
    {
        if (ids == null) return null;
        var list = ids.Where(id => id > 0 && id != primaryDeptId).Distinct().OrderBy(id => id).ToList();
        return list.Count == 0 ? null : string.Join(",", list);
    }

    public static string? FormatIds(IEnumerable<int>? ids, int? primaryDeptId = null)
        => FormatAdditionalIds(ids, primaryDeptId);

    public static Task<Dictionary<int, HashSet<int>>> GetTeacherDepartmentMapAsync(AppDbContext db)
        => BuildAllTeacherDepartmentsMapAsync(db);

    public static async Task<Dictionary<int, HashSet<int>>> BuildAllTeacherDepartmentsMapAsync(AppDbContext db)
    {
        var activeDeptIds = (await db.Departments.AsNoTracking().Where(d => d.IsActive).Select(d => d.Id).ToListAsync()).ToHashSet();
        var map = new Dictionary<int, HashSet<int>>();
        void Add(int tid, int did)
        {
            if (tid <= 0 || did <= 0 || !activeDeptIds.Contains(did)) return;
            if (!map.TryGetValue(tid, out var set)) map[tid] = set = new HashSet<int>();
            set.Add(did);
        }

        var teachers = await db.Teachers.AsNoTracking().Select(t => new { t.Id, t.DepartmentId, t.AdditionalDepartmentIds }).ToListAsync();
        foreach (var t in teachers)
        {
            foreach (var did in ParseIds(t.AdditionalDepartmentIds, t.DepartmentId))
                Add(t.Id, did);
        }

        foreach (var d in await db.Departments.AsNoTracking().Where(d => d.IsActive && d.HodTeacherId != null).Select(d => new { d.Id, Tid = d.HodTeacherId!.Value }).ToListAsync())
            Add(d.Tid, d.Id);

        foreach (var s in await db.Subjects.AsNoTracking().Where(s => s.TeacherId != null && s.Course != null).Select(s => new { Tid = s.TeacherId!.Value, Did = s.Course!.DepartmentId }).ToListAsync())
            Add(s.Tid, s.Did);

        foreach (var tt in await db.Timetables.AsNoTracking().Where(t => t.Subject != null && t.Subject.Course != null && (t.Subject.TeacherId == null || t.Subject.TeacherId == t.TeacherId)).Select(t => new { t.TeacherId, Did = t.Subject!.Course!.DepartmentId }).ToListAsync())
            Add(tt.TeacherId, tt.Did);

        return map;
    }

    public static async Task<List<int>> GetTeacherIdsForDepartmentAsync(AppDbContext db, int departmentId)
    {
        var map = await BuildAllTeacherDepartmentsMapAsync(db);
        return map.Where(kv => kv.Value.Contains(departmentId)).Select(kv => kv.Key).ToList();
    }

    public static async Task<List<int>> GetDepartmentIdsForTeacherAsync(AppDbContext db, int teacherId)
    {
        var map = await BuildAllTeacherDepartmentsMapAsync(db);
        return map.TryGetValue(teacherId, out var set) ? set.OrderBy(x => x).ToList() : new List<int>();
    }

    public static async Task EnsureTeacherAssociatedWithDepartmentAsync(AppDbContext db, int teacherId, int departmentId)
    {
        if (teacherId <= 0 || departmentId <= 0) return;
        var t = await db.Teachers.FirstOrDefaultAsync(x => x.Id == teacherId);
        if (t == null || t.DepartmentId == departmentId) return;
        var ids = ParseIds(t.AdditionalDepartmentIds, t.DepartmentId);
        if (ids.Add(departmentId))
        {
            t.AdditionalDepartmentIds = FormatAdditionalIds(ids, t.DepartmentId);
            await db.SaveChangesAsync();
        }
    }
}

public class TimetableWeekVm
{
    public string Title { get; set; } = "";
    public string Area { get; set; } = "";
    public string Controller { get; set; } = "";
    public bool CanManage { get; set; }
    public bool ShowTeacher { get; set; }
    public bool ShowSection { get; set; }
    public DayOfWeek SelectedDay { get; set; }
    public List<TimetableDayVm> Days { get; set; } = new();
    public List<SelectListItem> SectionOptions { get; set; } = new();
    public int? SectionId { get; set; }
    public List<SelectListItem> DepartmentOptions { get; set; } = new();
    public int? DepartmentId { get; set; }
    public List<SelectListItem> SemesterOptions { get; set; } = new();
    public int? SemesterId { get; set; }
    public List<SelectListItem> SessionOptions { get; set; } = new();
    public int? AcademicSessionId { get; set; }
    public List<SelectListItem> TeacherOptions { get; set; } = new();
    public int? TeacherId { get; set; }
    public string? SelectedTeacherName { get; set; }
    public List<string> SelectedTeacherDepartments { get; set; } = new();
    public List<RowAction> ToolbarActions { get; set; } = new();
    public List<string> Conflicts { get; set; } = new();
    public int Total { get; set; }
    public List<TimetableEditorOption> Departments { get; set; } = new();
    public List<TimetableEditorOption> Courses { get; set; } = new();
    public List<TimetableEditorOption> Semesters { get; set; } = new();
    public List<TimetableEditorOption> Subjects { get; set; } = new();
    public List<TimetableEditorOption> Teachers { get; set; } = new();
    public List<TimetableEditorOption> Sections { get; set; } = new();
    public List<TimetableEditorOption> Classrooms { get; set; } = new();
}

public static class TimetableWeek
{
    public static async Task<TimetableWeekVm> BuildAsync(IQueryable<Timetable> scoped, string title, string area, string controller,
        bool canManage, bool showTeacher, bool showSection, string? day, bool allowSectionFilter = false, int? sectionId = null,
        bool allowTeacherFilter = false, int? teacherId = null, List<RowAction>? toolbar = null,
        bool allowDepartmentFilter = false, int? departmentId = null, bool allowSemesterFilter = false, int? semesterId = null,
        bool allowSessionFilter = false, int? academicSessionId = null)
    {
        var q = scoped.AsNoTracking()
            .Include(t => t.Subject!).ThenInclude(s => s.Course!).ThenInclude(c => c.Department)
            .Include(t => t.Subject!).ThenInclude(s => s.Semester)
            .Include(t => t.Teacher).Include(t => t.Section).Include(t => t.Classroom)
            .Where(t => t.Subject != null && t.Teacher != null && (t.Subject.TeacherId == null || t.Subject.TeacherId == t.TeacherId))
            .AsQueryable();
        var vm = new TimetableWeekVm { Title = title, Area = area, Controller = controller, CanManage = canManage, ShowTeacher = showTeacher, ShowSection = showSection };
        if (allowDepartmentFilter)
        {
            vm.DepartmentOptions = await q.Where(t => t.Subject != null && t.Subject.Course != null && t.Subject.Course.Department != null)
                .Select(t => new { t.Subject!.Course!.Department!.Id, t.Subject.Course.Department.Name }).Distinct()
                .OrderBy(d => d.Name).Select(d => new SelectListItem(d.Name, d.Id.ToString())).ToListAsync();
            if (departmentId != null) { q = q.Where(t => t.Subject!.Course!.DepartmentId == departmentId); vm.DepartmentId = departmentId; }
        }
        if (allowSessionFilter)
        {
            var rawSessions = await q.Select(t => new
            {
                Direct = t.AcademicSession == null ? null : new { t.AcademicSession.Id, t.AcademicSession.Name, t.AcademicSession.StartDate },
                Fallback = t.Subject!.Semester == null || t.Subject.Semester.AcademicSession == null ? null : new { t.Subject.Semester.AcademicSession.Id, t.Subject.Semester.AcademicSession.Name, t.Subject.Semester.AcademicSession.StartDate }
            }).ToListAsync();
            vm.SessionOptions = rawSessions
                .Select(x => x.Direct ?? x.Fallback)
                .Where(s => s != null)
                .DistinctBy(s => s!.Id)
                .OrderByDescending(s => s!.StartDate)
                .Select(s => new SelectListItem(s!.Name, s.Id.ToString()))
                .ToList();
            if (academicSessionId != null)
            {
                q = q.Where(t => t.AcademicSessionId == academicSessionId
                    || (t.AcademicSessionId == null && t.Subject!.Semester != null && t.Subject.Semester.AcademicSessionId == academicSessionId));
                vm.AcademicSessionId = academicSessionId;
            }
        }
        if (allowSemesterFilter)
        {
            vm.SemesterOptions = await q.Where(t => t.Subject != null && t.Subject.Semester != null)
                .Select(t => new { t.Subject!.Semester!.Id, t.Subject.Semester.Number, t.Subject.Semester.Name }).Distinct()
                .OrderBy(s => s.Number).Select(s => new SelectListItem(s.Name, s.Id.ToString())).ToListAsync();
            if (semesterId != null) { q = q.Where(t => t.Subject!.SemesterId == semesterId); vm.SemesterId = semesterId; }
        }
        if (allowSectionFilter)
        {
            vm.SectionOptions = await q.Where(t => t.Section != null).Select(t => new { t.Section!.Id, t.Section.Name }).Distinct()
                .OrderBy(s => s.Name).Select(s => new SelectListItem(s.Name, s.Id.ToString())).ToListAsync();
            if (sectionId != null) { q = q.Where(t => t.SectionId == sectionId); vm.SectionId = sectionId; }
        }
        if (allowTeacherFilter)
        {
            vm.TeacherOptions = await q.Where(t => t.Teacher != null).Select(t => new { t.Teacher!.Id, t.Teacher.FullName }).Distinct()
                .OrderBy(t => t.FullName).Select(t => new SelectListItem(t.FullName, t.Id.ToString())).ToListAsync();
            if (teacherId != null)
            {
                q = q.Where(t => t.TeacherId == teacherId); vm.TeacherId = teacherId;
                vm.SelectedTeacherName = await q.Where(t => t.TeacherId == teacherId).Select(t => t.Teacher!.FullName).FirstOrDefaultAsync();
            }
        }
        else if (teacherId != null)
        {
            q = q.Where(t => t.TeacherId == teacherId); vm.TeacherId = teacherId;
            vm.SelectedTeacherName = await q.Where(t => t.TeacherId == teacherId).Select(t => t.Teacher!.FullName).FirstOrDefaultAsync();
        }
        var all = await q.ToListAsync();
        if (teacherId != null)
        {
            vm.SelectedTeacherDepartments = all
                .Select(x => x.Subject?.Course?.Department?.Name)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n)
                .Cast<string>()
                .ToList();
        }
        vm.Total = all.Count;
        if (toolbar != null) vm.ToolbarActions = toolbar;
        foreach (var g in all.GroupBy(t => new { t.Day, t.Period, t.TeacherId }).Where(g => g.Select(x => x.SubjectId).Distinct().Count() > 1))
            vm.Conflicts.Add($"{g.Key.Day} Period {g.Key.Period}: teacher {g.First().Teacher?.FullName} has {g.Select(x => x.SubjectId).Distinct().Count()} classes at the same time ({string.Join(", ", g.Select(x => x.Subject?.Code).Distinct())}).");
        foreach (var g in all.Where(t => t.SectionId != null).GroupBy(t => new { t.Day, t.Period, t.SectionId }).Where(g => g.Select(x => x.SubjectId).Distinct().Count() > 1))
            vm.Conflicts.Add($"{g.Key.Day} Period {g.Key.Period}: section {g.First().Section?.Name} has {g.Select(x => x.SubjectId).Distinct().Count()} classes at the same time ({string.Join(", ", g.Select(x => x.Subject?.Code).Distinct())}).");
        var today = DateTime.Today.DayOfWeek;
        var days = new List<DayOfWeek> { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday };
        if (all.Any(t => t.Day == DayOfWeek.Sunday)) days.Add(DayOfWeek.Sunday);
        foreach (var d in days) vm.Days.Add(new TimetableDayVm { Day = d, IsToday = d == today, Items = all.Where(t => t.Day == d).OrderBy(t => t.StartTime).ThenBy(t => t.Period).ToList() });
        if (Enum.TryParse<DayOfWeek>(day, true, out var parsed) && days.Contains(parsed))
        {
            vm.SelectedDay = parsed;
        }
        else if (days.Contains(today) && vm.Days.FirstOrDefault(d => d.Day == today)?.Items.Count > 0)
        {
            vm.SelectedDay = today;
        }
        else
        {
            vm.SelectedDay = vm.Days.FirstOrDefault(d => d.Items.Count > 0)?.Day ?? (days.Contains(today) ? today : DayOfWeek.Monday);
        }
        return vm;
    }

    public static async Task ApplySessionAsync(AppDbContext db, TimetableWeekVm vm, int? academicSessionId)
    {
        if (!academicSessionId.HasValue) return;
        var semIds = await db.Semesters.AsNoTracking().Where(s => s.AcademicSessionId == academicSessionId).Select(s => s.Id.ToString()).ToListAsync();
        vm.SemesterOptions = vm.SemesterOptions.Where(o => semIds.Contains(o.Value)).ToList();
        if (vm.SemesterId.HasValue && !semIds.Contains(vm.SemesterId.Value.ToString())) vm.SemesterId = null;
    }

    public static async Task PopulateEditorAsync(AppDbContext db, TimetableWeekVm vm, int? departmentId = null)
    {
        var teacherDeptsMap = await TeacherDepartmentHelper.BuildAllTeacherDepartmentsMapAsync(db);
        var departments = db.Departments.AsNoTracking().Where(d => d.IsActive).AsQueryable();
        var courses = db.Courses.AsNoTracking().Include(x => x.Department).AsQueryable();
        var subjects = db.Subjects.AsNoTracking().Include(x => x.Course).Include(x => x.Semester).AsQueryable();
        var teachersList = await db.Teachers.AsNoTracking().Include(x => x.Department).Where(x => x.Status == PersonStatus.Active).OrderBy(x => x.FullName).ToListAsync();
        var sections = db.Sections.AsNoTracking().AsQueryable();
        if (departmentId.HasValue)
        {
            var dval = departmentId.Value;
            departments = departments.Where(x => x.Id == dval);
            courses = courses.Where(x => x.DepartmentId == dval);
            subjects = subjects.Where(x => x.Course!.DepartmentId == dval);
            teachersList = teachersList.Where(x => x.DepartmentId == dval || (teacherDeptsMap.TryGetValue(x.Id, out var set) && set.Contains(dval))).ToList();
            sections = sections.Where(x => x.DepartmentId == dval);
        }
        vm.Departments = await departments.OrderBy(x => x.Name).Select(x => new TimetableEditorOption { Id = x.Id, Name = x.Name, Code = x.Code }).ToListAsync();
        vm.Courses = await courses.OrderBy(x => x.Name).Select(x => new TimetableEditorOption { Id = x.Id, Name = x.Name, Code = x.Code, DepartmentId = x.DepartmentId }).ToListAsync();
        vm.Semesters = await db.Semesters.AsNoTracking().OrderBy(x => x.Number).Select(x => new TimetableEditorOption { Id = x.Id, Name = $"Semester {x.Number} · {x.Name}", Code = x.Number.ToString() }).ToListAsync();
        vm.Subjects = await subjects.OrderBy(x => x.Course!.DepartmentId).ThenBy(x => x.Course!.Name).ThenBy(x => x.Semester!.Number).ThenBy(x => x.Name)
            .Select(x => new TimetableEditorOption { Id = x.Id, Name = x.Name, Code = x.Code, DepartmentId = x.Course!.DepartmentId, CourseId = x.CourseId, SemesterId = x.SemesterId, TeacherId = x.TeacherId }).ToListAsync();
        vm.Teachers = teachersList
            .Select(x => new TimetableEditorOption
            {
                Id = x.Id,
                Name = x.Department != null ? $"{x.FullName} ({x.Department.Code})" : x.FullName,
                DepartmentId = x.DepartmentId,
                DepartmentIds = teacherDeptsMap.TryGetValue(x.Id, out var dset) ? dset.OrderBy(id => id).ToList() : new List<int> { x.DepartmentId }
            }).ToList();
        vm.Sections = await sections.OrderBy(x => x.Name).Select(x => new TimetableEditorOption { Id = x.Id, Name = x.Name, DepartmentId = x.DepartmentId, SemesterId = x.SemesterId, Capacity = x.Capacity }).ToListAsync();
        vm.Classrooms = await db.Classrooms.AsNoTracking().OrderBy(x => x.Name).Select(x => new TimetableEditorOption { Id = x.Id, Name = x.Name, Capacity = x.Capacity }).ToListAsync();
    }
}

// ======================= Bulk timetable save (grid screen) =======================
public class TimetableBulkRow
{
    public int RowNo { get; set; }
    public int? DepartmentId { get; set; }
    public int? SubjectId { get; set; }
    public int? TeacherId { get; set; }
    public int? SectionId { get; set; }
    public int? ClassroomId { get; set; }
    public DayOfWeek? Day { get; set; }
    public int? Period { get; set; }
    public string? StartTime { get; set; }
    public string? EndTime { get; set; }
}

public class TimetableBulkError { public int Row { get; set; } public string Message { get; set; } = ""; }

public class TimetableBulkResult
{
    public bool Ok => Errors.Count == 0 && Saved > 0;
    public int Saved { get; set; }
    public List<TimetableBulkError> Errors { get; set; } = new();
}

public static class TimetableBulk
{
    /// <summary>Validates every row of the grid and saves them ALL together. If any row is wrong nothing is saved.</summary>
    public static async Task<TimetableBulkResult> SaveAsync(AppDbContext db, List<TimetableBulkRow>? rows, int? scopeDepartmentId = null)
    {
        var res = new TimetableBulkResult();
        rows = (rows ?? new()).Where(r => r.SubjectId.HasValue || r.TeacherId.HasValue).ToList();
        if (rows.Count == 0) { res.Errors.Add(new TimetableBulkError { Row = 0, Message = "Add at least one class (choose a subject) before saving." }); return res; }

        var subjectIds = rows.Where(r => r.SubjectId.HasValue).Select(r => r.SubjectId!.Value).Distinct().ToList();
        var teacherIds = rows.Where(r => r.TeacherId.HasValue).Select(r => r.TeacherId!.Value).Distinct().ToList();
        var sectionIds = rows.Where(r => r.SectionId.HasValue).Select(r => r.SectionId!.Value).Distinct().ToList();
        var roomIds = rows.Where(r => r.ClassroomId.HasValue).Select(r => r.ClassroomId!.Value).Distinct().ToList();
        var subjects = await db.Subjects.Include(s => s.Course).Include(s => s.Semester).Where(s => subjectIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id);
        var teachers = await db.Teachers.Where(t => teacherIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id);
        var sections = await db.Sections.Where(s => sectionIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id);
        var rooms = await db.Classrooms.Where(c => roomIds.Contains(c.Id)).Select(c => c.Id).ToListAsync();

        var days = rows.Where(r => r.Day.HasValue).Select(r => r.Day!.Value).Distinct().ToList();
        var existing = await db.Timetables.AsNoTracking()
            .Include(t => t.Subject)
            .Include(t => t.Teacher)
            .Include(t => t.Classroom)
            .Include(t => t.Section)
            .Where(t => days.Contains(t.Day) && t.Subject != null && t.Teacher != null && (t.Subject.TeacherId == null || t.Subject.TeacherId == t.TeacherId))
            .ToListAsync();
        var teacherDeptsMap = await TeacherDepartmentHelper.GetTeacherDepartmentMapAsync(db);
        var toAdd = new List<(TimetableBulkRow Row, Timetable Entity)>();

        void Err(TimetableBulkRow r, string m) => res.Errors.Add(new TimetableBulkError { Row = r.RowNo, Message = (r.Day.HasValue ? r.Day.Value + ": " : "") + m });

        foreach (var r in rows)
        {
            if (!r.SubjectId.HasValue || !subjects.TryGetValue(r.SubjectId.Value, out var subject)) { Err(r, "Choose a subject."); continue; }
            var deptId = subject.Course?.DepartmentId;
            if (scopeDepartmentId.HasValue && deptId != scopeDepartmentId) { Err(r, "This subject is outside your department."); continue; }
            if (r.DepartmentId.HasValue && deptId != r.DepartmentId) { Err(r, "The subject does not belong to the selected department."); continue; }
            if (!r.TeacherId.HasValue || !teachers.TryGetValue(r.TeacherId.Value, out var teacher)) { Err(r, "Choose a teacher."); continue; }
            var allowedForScope = !scopeDepartmentId.HasValue
                || teacher.DepartmentId == scopeDepartmentId.Value
                || (teacherDeptsMap.TryGetValue(teacher.Id, out var tdSet) && tdSet.Contains(scopeDepartmentId.Value));
            if (teacher.Status != PersonStatus.Active || !allowedForScope) { Err(r, "The teacher must be an active teacher associated with your department."); continue; }
            if (r.SectionId.HasValue && (!sections.TryGetValue(r.SectionId.Value, out var sec) || sec.DepartmentId != deptId)) { Err(r, "The section must belong to the same department."); continue; }
            if (r.ClassroomId.HasValue && !rooms.Contains(r.ClassroomId.Value)) { Err(r, "Selected classroom was not found."); continue; }
            if (!r.Day.HasValue) { Err(r, "Choose a day."); continue; }
            if (!r.Period.HasValue || r.Period < 1 || r.Period > 12) { Err(r, "Period must be between 1 and 12."); continue; }
            if (!TimeOnly.TryParse(r.StartTime, out var start) || !TimeOnly.TryParse(r.EndTime, out var end)) { Err(r, "Enter a valid start and end time."); continue; }
            if (end <= start) { Err(r, "End time must be after start time."); continue; }

            var e = new Timetable { SubjectId = subject.Id, AcademicSessionId = subject.Semester?.AcademicSessionId, TeacherId = teacher.Id, SectionId = r.SectionId, ClassroomId = r.ClassroomId, Day = r.Day.Value, Period = r.Period.Value, StartTime = start, EndTime = end };
            bool Overlaps(Timetable t) => t.Day == e.Day && (t.Period == e.Period || (t.StartTime < e.EndTime && e.StartTime < t.EndTime));
            bool IsBeingReplaced(Timetable t) => t.SubjectId == e.SubjectId;

            var teacherClash = existing.FirstOrDefault(t => Overlaps(t) && !IsBeingReplaced(t) && t.TeacherId == e.TeacherId);
            if (teacherClash != null)
            {
                var clashSub = teacherClash.Subject != null ? $"{teacherClash.Subject.Code} — {teacherClash.Subject.Name}" : $"Subject #{teacherClash.SubjectId}";
                Err(r, $"Schedule Conflict: {teacher.FullName} already has an active class on {teacherClash.Day} at {teacherClash.StartTime:HH:mm}–{teacherClash.EndTime:HH:mm} (Period {teacherClash.Period}) for {clashSub}.");
                continue;
            }
            var roomClash = e.ClassroomId != null ? existing.FirstOrDefault(t => Overlaps(t) && !IsBeingReplaced(t) && t.ClassroomId == e.ClassroomId) : null;
            if (roomClash != null)
            {
                var clashSub = roomClash.Subject != null ? $"{roomClash.Subject.Code} — {roomClash.Subject.Name}" : $"Subject #{roomClash.SubjectId}";
                Err(r, $"Classroom Conflict: {roomClash.Classroom?.Name ?? "Selected room"} is already booked on {roomClash.Day} at {roomClash.StartTime:HH:mm}–{roomClash.EndTime:HH:mm} (Period {roomClash.Period}) for {clashSub}.");
                continue;
            }
            var secClash = e.SectionId != null ? existing.FirstOrDefault(t => Overlaps(t) && !IsBeingReplaced(t) && t.SectionId == e.SectionId) : null;
            if (secClash != null)
            {
                var clashSub = secClash.Subject != null ? $"{secClash.Subject.Code} — {secClash.Subject.Name}" : $"Subject #{secClash.SubjectId}";
                Err(r, $"Section Conflict: Section {secClash.Section?.Name} already has a class on {secClash.Day} at {secClash.StartTime:HH:mm}–{secClash.EndTime:HH:mm} (Period {secClash.Period}) for {clashSub}.");
                continue;
            }
            var prev = toAdd.FirstOrDefault(x => Overlaps(x.Entity) && (x.Entity.TeacherId == e.TeacherId
                || (e.ClassroomId != null && x.Entity.ClassroomId == e.ClassroomId)
                || (e.SectionId != null && x.Entity.SectionId == e.SectionId)));
            if (prev.Entity != null) { Err(r, $"Clashes with row {prev.Row.RowNo} (same teacher, room or section in the same day and overlapping time/period)."); continue; }
            toAdd.Add((r, e));
        }
        if (res.Errors.Count > 0) return res;

        var ownTx = db.Database.CurrentTransaction == null;
        await using var tx = ownTx ? await db.Database.BeginTransactionAsync() : null;
        try
        {
            foreach (var g in toAdd.GroupBy(x => x.Entity.SubjectId))
            {
                var sub = subjects[g.Key];
                var last = g.Last().Entity;
                if (sub.TeacherId != last.TeacherId) sub.TeacherId = last.TeacherId;
                if (sub.Course?.DepartmentId != null)
                    await TeacherDepartmentHelper.EnsureTeacherAssociatedWithDepartmentAsync(db, last.TeacherId, sub.Course.DepartmentId);

                var oldTeacherRows = await db.Timetables.Where(t => t.SubjectId == g.Key && t.TeacherId != last.TeacherId).ToListAsync();
                foreach (var oldRow in oldTeacherRows) oldRow.IsDeleted = true;

                // Prevent duplicate timetable entries on the same Day + Period for the same subject
                var newDayPeriods = g.Select(x => (x.Entity.Day, x.Entity.Period)).ToHashSet();
                var sameSlotRows = await db.Timetables
                    .Where(t => t.SubjectId == g.Key && t.TeacherId == last.TeacherId)
                    .ToListAsync();
                foreach (var dup in sameSlotRows.Where(t => newDayPeriods.Contains((t.Day, t.Period))))
                    dup.IsDeleted = true;
            }
            db.Timetables.AddRange(toAdd.Select(x => x.Entity));
            await db.SaveChangesAsync();
            if (tx != null) await tx.CommitAsync();
        }
        catch
        {
            if (tx != null) await tx.RollbackAsync();
            throw;
        }

        // Send ONE consolidated notification per (Teacher, Subject) containing all assigned days, times & classrooms
        foreach (var pair in toAdd.Select(x => (x.Entity.TeacherId, x.Entity.SubjectId)).Distinct())
            await TeacherAssignmentNotifier.NotifyAsync(db, pair.TeacherId, pair.SubjectId);

        res.Saved = toAdd.Count;
        return res;
    }

    /// <summary>
    /// Checks whether reassigning a subject's existing timetable slots to <paramref name="newTeacherId"/>
    /// would conflict with any active class already assigned to <paramref name="newTeacherId"/> for a different subject.
    /// Returns a list of detailed conflict descriptions (Day, Time, Period, and Conflicting Subject).
    /// </summary>
    public static async Task<List<string>> CheckSubjectTeacherTransferConflictsAsync(AppDbContext db, int subjectId, int newTeacherId)
    {
        var conflicts = new List<string>();
        var subjectSlots = await db.Timetables.AsNoTracking()
            .Where(t => t.SubjectId == subjectId)
            .OrderBy(t => t.Day).ThenBy(t => t.Period)
            .ToListAsync();
        if (subjectSlots.Count == 0) return conflicts;

        var targetTeacher = await db.Teachers.AsNoTracking().FirstOrDefaultAsync(t => t.Id == newTeacherId);
        var teacherName = targetTeacher?.FullName ?? $"Teacher #{newTeacherId}";

        var teacherExistingSlots = await db.Timetables.AsNoTracking()
            .Include(t => t.Subject)
            .Where(t => t.TeacherId == newTeacherId && t.SubjectId != subjectId && t.Subject != null && (t.Subject.TeacherId == null || t.Subject.TeacherId == t.TeacherId))
            .ToListAsync();

        var seenSlots = new HashSet<(DayOfWeek, int)>();
        foreach (var slot in subjectSlots)
        {
            if (!seenSlots.Add((slot.Day, slot.Period))) continue;
            var clash = teacherExistingSlots.FirstOrDefault(t =>
                t.Day == slot.Day && (t.Period == slot.Period || (t.StartTime < slot.EndTime && slot.StartTime < t.EndTime)));
            if (clash != null)
            {
                var clashSub = clash.Subject != null ? $"{clash.Subject.Code} — {clash.Subject.Name}" : $"Subject #{clash.SubjectId}";
                conflicts.Add($"{teacherName} already has {clashSub} on {clash.Day} at {clash.StartTime:HH:mm}–{clash.EndTime:HH:mm} (Period {clash.Period}).");
            }
        }
        return conflicts;
    }

    /// <summary>
    /// Transfers or edits a timetable class slot (or all weekly slots of that subject) to a target teacher,
    /// preserving the existing day & time by default unless optional timing changes are provided.
    /// Runs inside a database transaction and aborts cleanly if any conflict is detected.
    /// </summary>
    public static async Task<(bool Ok, string Message)> TransferClassAsync(
        AppDbContext db,
        int timetableId,
        int newTeacherId,
        bool transferAllSubjectSlots,
        DayOfWeek? newDay = null,
        int? newPeriod = null,
        TimeOnly? newStart = null,
        TimeOnly? newEnd = null,
        int? newClassroomId = null,
        int? scopeDepartmentId = null,
        string? actorLabel = null,
        string? actorUserId = null)
    {
        var slot = await db.Timetables
            .Include(t => t.Subject!).ThenInclude(s => s.Course)
            .Include(t => t.Teacher)
            .FirstOrDefaultAsync(t => t.Id == timetableId);
        if (slot == null || slot.Subject == null)
            return (false, "Timetable class slot was not found.");

        var deptId = slot.Subject.Course?.DepartmentId;
        if (scopeDepartmentId.HasValue && deptId != scopeDepartmentId.Value)
            return (false, "You can only transfer classes belonging to your own department.");

        var newTeacher = await db.Teachers.FirstOrDefaultAsync(t => t.Id == newTeacherId && t.Status == PersonStatus.Active);
        if (newTeacher == null)
            return (false, "Please select an active teacher.");

        if (scopeDepartmentId.HasValue)
        {
            var deptTeacherIds = await TeacherDepartmentHelper.GetTeacherIdsForDepartmentAsync(db, scopeDepartmentId.Value);
            if (!deptTeacherIds.Contains(newTeacherId))
                return (false, "Selected teacher is not associated with your department.");
        }

        var targetStart = newStart ?? slot.StartTime;
        var targetEnd = newEnd ?? slot.EndTime;
        if (targetEnd <= targetStart)
            return (false, "End time must be after start time.");

        var targetPeriod = newPeriod ?? slot.Period;
        var targetRoomId = newClassroomId ?? slot.ClassroomId;

        var slotsToUpdate = transferAllSubjectSlots
            ? await db.Timetables.Where(t => t.SubjectId == slot.SubjectId).OrderBy(t => t.Day).ThenBy(t => t.Period).ToListAsync()
            : new List<Timetable> { slot };

        var otherActiveSlots = await db.Timetables.AsNoTracking()
            .Include(t => t.Subject)
            .Include(t => t.Classroom)
            .Where(t => t.Subject != null && (t.Subject.TeacherId == null || t.Subject.TeacherId == t.TeacherId))
            .ToListAsync();

        var updatingIds = slotsToUpdate.Select(s => s.Id).ToHashSet();

        foreach (var s in slotsToUpdate)
        {
            var checkDay = (!transferAllSubjectSlots && newDay.HasValue) ? newDay.Value : s.Day;
            var checkPeriod = targetPeriod;
            var checkStart = targetStart;
            var checkEnd = targetEnd;

            var teacherClash = otherActiveSlots.FirstOrDefault(o =>
                !updatingIds.Contains(o.Id)
                && o.SubjectId != slot.SubjectId
                && o.TeacherId == newTeacherId
                && o.Day == checkDay
                && (o.Period == checkPeriod || (o.StartTime < checkEnd && checkStart < o.EndTime)));

            if (teacherClash != null)
            {
                var clashSub = teacherClash.Subject != null ? $"{teacherClash.Subject.Code} — {teacherClash.Subject.Name}" : $"Subject #{teacherClash.SubjectId}";
                return (false, $"Schedule Conflict: {newTeacher.FullName} already has an active class on {teacherClash.Day} at {teacherClash.StartTime:HH:mm}–{teacherClash.EndTime:HH:mm} (Period {teacherClash.Period}) for {clashSub}.");
            }

            if (targetRoomId.HasValue)
            {
                var roomClash = otherActiveSlots.FirstOrDefault(o =>
                    !updatingIds.Contains(o.Id)
                    && o.SubjectId != slot.SubjectId
                    && o.ClassroomId == targetRoomId
                    && o.Day == checkDay
                    && (o.Period == checkPeriod || (o.StartTime < checkEnd && checkStart < o.EndTime)));
                if (roomClash != null)
                {
                    var clashSub = roomClash.Subject != null ? $"{roomClash.Subject.Code} — {roomClash.Subject.Name}" : $"Subject #{roomClash.SubjectId}";
                    return (false, $"Classroom Conflict: {roomClash.Classroom?.Name ?? "Selected room"} is already booked on {roomClash.Day} at {roomClash.StartTime:HH:mm}–{roomClash.EndTime:HH:mm} (Period {roomClash.Period}) for {clashSub}.");
                }
            }
        }

        var ownTx = db.Database.CurrentTransaction == null;
        await using var tx = ownTx ? await db.Database.BeginTransactionAsync() : null;
        try
        {
            var seen = new HashSet<(DayOfWeek, int, int?)>();
            foreach (var s in slotsToUpdate)
            {
                if (!transferAllSubjectSlots && newDay.HasValue)
                    s.Day = newDay.Value;
                s.Period = targetPeriod;
                s.StartTime = targetStart;
                s.EndTime = targetEnd;
                if (newClassroomId.HasValue)
                    s.ClassroomId = newClassroomId.Value;
                s.TeacherId = newTeacherId;

                if (!seen.Add((s.Day, s.Period, s.SectionId)))
                    s.IsDeleted = true;
            }

            if (transferAllSubjectSlots || slotsToUpdate.Count == await db.Timetables.CountAsync(t => t.SubjectId == slot.SubjectId))
            {
                slot.Subject.TeacherId = newTeacherId;
            }
            if (deptId.HasValue)
                await TeacherDepartmentHelper.EnsureTeacherAssociatedWithDepartmentAsync(db, newTeacherId, deptId.Value);

            await db.SaveChangesAsync();
            if (tx != null) await tx.CommitAsync();
        }
        catch
        {
            if (tx != null) await tx.RollbackAsync();
            throw;
        }

        await TeacherAssignmentNotifier.NotifyAsync(db, newTeacherId, slot.SubjectId, actorLabel, actorUserId);
        return (true, $"Class '{slot.Subject.Code} — {slot.Subject.Name}' successfully transferred to {newTeacher.FullName} ({targetStart:HH:mm}–{targetEnd:HH:mm}).");
    }

    /// <summary>
    /// Synchronizes Subject.TeacherId and existing Timetables when a subject's teacher assignment is updated.
    /// If a new timetable has not been created, retains existing valid timetable slots by default and updates their TeacherId,
    /// while removing any duplicate slots on the same Day + Period.
    /// </summary>
    public static async Task SynchronizeSubjectTeacherAsync(AppDbContext db, int subjectId, int newTeacherId)
    {
        var ownTx = db.Database.CurrentTransaction == null;
        await using var tx = ownTx ? await db.Database.BeginTransactionAsync() : null;
        try
        {
            var sub = await db.Subjects.Include(s => s.Course).FirstOrDefaultAsync(s => s.Id == subjectId);
            if (sub != null && sub.TeacherId != newTeacherId)
                sub.TeacherId = newTeacherId;
            if (sub?.Course?.DepartmentId != null)
                await TeacherDepartmentHelper.EnsureTeacherAssociatedWithDepartmentAsync(db, newTeacherId, sub.Course.DepartmentId);

            var allSlots = await db.Timetables
                .Where(t => t.SubjectId == subjectId)
                .OrderByDescending(t => t.TeacherId == newTeacherId)
                .ThenByDescending(t => t.Id)
                .ToListAsync();

            var seenDayPeriods = new HashSet<(DayOfWeek Day, int Period, int? SectionId)>();
            foreach (var slot in allSlots)
            {
                var key = (slot.Day, slot.Period, slot.SectionId);
                if (!seenDayPeriods.Add(key))
                {
                    slot.IsDeleted = true;
                    continue;
                }
                if (slot.TeacherId != newTeacherId)
                    slot.TeacherId = newTeacherId;
            }

            await db.SaveChangesAsync();
            if (tx != null) await tx.CommitAsync();
        }
        catch
        {
            if (tx != null) await tx.RollbackAsync();
            throw;
        }
    }

    /// <summary>
    /// Synchronizes Subject.TeacherId and Timetables when new timetable slots are created/edited for a subject.
    /// Updates Subject.TeacherId to the new teacher and soft-deletes previous teacher's old timetable rows or duplicate slots.
    /// </summary>
    public static async Task SynchronizeTimetableSaveAsync(AppDbContext db, int subjectId, int newTeacherId, List<int> savedTimetableIds)
    {
        var ownTx = db.Database.CurrentTransaction == null;
        await using var tx = ownTx ? await db.Database.BeginTransactionAsync() : null;
        try
        {
            var sub = await db.Subjects.Include(s => s.Course).FirstOrDefaultAsync(s => s.Id == subjectId);
            if (sub != null && sub.TeacherId != newTeacherId)
                sub.TeacherId = newTeacherId;
            if (sub?.Course?.DepartmentId != null)
                await TeacherDepartmentHelper.EnsureTeacherAssociatedWithDepartmentAsync(db, newTeacherId, sub.Course.DepartmentId);

            var oldTeacherRows = await db.Timetables
                .Where(t => t.SubjectId == subjectId && t.TeacherId != newTeacherId && !savedTimetableIds.Contains(t.Id))
                .ToListAsync();
            foreach (var oldRow in oldTeacherRows)
                oldRow.IsDeleted = true;

            var activeRows = await db.Timetables
                .Where(t => t.SubjectId == subjectId && t.TeacherId == newTeacherId && !t.IsDeleted)
                .OrderByDescending(t => savedTimetableIds.Contains(t.Id))
                .ThenByDescending(t => t.Id)
                .ToListAsync();
            var seen = new HashSet<(DayOfWeek Day, int Period, int? SectionId)>();
            foreach (var r in activeRows)
            {
                if (!seen.Add((r.Day, r.Period, r.SectionId)))
                    r.IsDeleted = true;
            }

            await db.SaveChangesAsync();
            if (tx != null) await tx.CommitAsync();
        }
        catch
        {
            if (tx != null) await tx.RollbackAsync();
            throw;
        }
    }
}

/// <summary>Sends a single consolidated notification per teacher+subject with complete department, semester, days, periods, times & room details.</summary>
public static class TeacherAssignmentNotifier
{
    private static string ShortDay(DayOfWeek d) => d.ToString()[..3];

    public static async Task NotifyAsync(AppDbContext db, int teacherId, int subjectId, string? actorLabel = null, string? actorUserId = null)
    {
        var teacher = await db.Teachers.AsNoTracking().FirstOrDefaultAsync(t => t.Id == teacherId);
        if (teacher?.UserId == null || (!string.IsNullOrWhiteSpace(actorUserId) && teacher.UserId == actorUserId)) return;

        var sub = await db.Subjects.AsNoTracking()
            .Include(s => s.Course!).ThenInclude(c => c.Department)
            .Include(s => s.Semester)
            .FirstOrDefaultAsync(s => s.Id == subjectId);
        if (sub == null) return;

        var slots = await db.Timetables.AsNoTracking()
            .Include(t => t.Classroom)
            .Where(t => t.TeacherId == teacherId && t.SubjectId == subjectId)
            .OrderBy(t => t.Day).ThenBy(t => t.Period).ThenBy(t => t.StartTime)
            .ToListAsync();

        var deptName = sub.Course?.Department?.Name ?? "Department";
        var courseName = sub.Course?.Name ?? "";
        var semName = sub.Semester?.Name ?? "All Semesters";
        var prefix = string.IsNullOrWhiteSpace(actorLabel) ? "" : $"Assigned by {actorLabel} · ";

        string schedulePart;
        if (slots.Count == 0)
        {
            schedulePart = "Timetable schedule will be updated shortly.";
        }
        else
        {
            // Group identical period/time/room across days (e.g. "Mon, Tue, Wed · P2 (09:15-10:00, Room 101)")
            var grouped = slots
                .GroupBy(s => new { s.Period, s.StartTime, s.EndTime, Room = s.Classroom?.Name ?? "TBA" })
                .Select(g =>
                {
                    var dayStr = string.Join(", ", g.Select(x => ShortDay(x.Day)).Distinct());
                    return $"{dayStr} · P{g.Key.Period} ({g.Key.StartTime:HH:mm}-{g.Key.EndTime:HH:mm}, Room: {g.Key.Room})";
                });
            schedulePart = $"Classes ({slots.Count}/wk): {string.Join(" | ", grouped)}";
        }

        var title = $"Subject & Timetable Assigned: {sub.Code} - {sub.Name}";
        var message = $"{prefix}{deptName} ({courseName}, {semName}) · {sub.CreditHours} Cr.Hrs | {schedulePart}";
        if (message.Length > 980) message = message[..980] + "...";

        // Consolidate into existing unread notification for the same teacher + subject within 6 hours (no spam!)
        var cutoff = DateTime.UtcNow.AddHours(-6);
        var existing = await db.Notifications
            .Where(n => n.UserId == teacher.UserId && !n.IsRead && n.Category == "Timetable"
                     && n.CreatedAt >= cutoff && n.Title.Contains(sub.Code))
            .OrderByDescending(n => n.Id)
            .FirstOrDefaultAsync();

        if (existing != null)
        {
            existing.Title = title;
            existing.Message = message;
            existing.Url = "/Teacher/Timetables";
            existing.UpdatedAt = DateTime.UtcNow;
        }
        else
        {
            db.Notifications.Add(new Notification
            {
                UserId = teacher.UserId,
                Category = "Timetable",
                Title = title,
                Message = message,
                Url = "/Teacher/Timetables"
            });
        }
        await db.SaveChangesAsync();
    }
}
