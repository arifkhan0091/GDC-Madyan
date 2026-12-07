using CollegeMS.Controllers;
using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using CollegeMS.ViewModels;
using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

// ===================================================================
//  TEACHER AREA
// ===================================================================
namespace CollegeMS.TeacherArea
{
    public class TeacherDashVm
    {
        public Teacher? Teacher { get; set; }
        public List<Department> AssignedDepartments { get; set; } = new();
        public List<Semester> Semesters { get; set; } = new();
        public int? SelectedDepartmentId { get; set; }
        public int? SelectedSemesterId { get; set; }
        public bool IsMultiDepartment => AssignedDepartments.Count > 1;
        public List<Subject> Subjects { get; set; } = new();
        public List<Timetable> Today { get; set; } = new();
        public bool AbsentToday { get; set; }
        public string? AbsentNote { get; set; }
        public int StudentCount { get; set; }
        public List<Student> StruckOffStudents { get; set; } = new();
        public List<Notice> Notices { get; set; } = new();
        public List<ExamSchedule> UpcomingExams { get; set; } = new();
    }

    internal static class TeacherScope
    {
        public static async Task<List<int>> SubjectIdsAsync(AppDbContext db, Teacher? t)
        {
            if (t == null) return new List<int>();

            // Assignments can be stored directly on the subject or on a timetable row
            // when the subject does not belong to a different active teacher.
            var directIds = await db.Subjects.AsNoTracking()
                .Where(s => s.TeacherId == t.Id)
                .Select(s => s.Id)
                .ToListAsync();
            var timetableIds = await db.Timetables.AsNoTracking()
                .Where(x => x.TeacherId == t.Id && (x.Subject == null || x.Subject.TeacherId == null || x.Subject.TeacherId == t.Id))
                .Select(x => x.SubjectId)
                .ToListAsync();

            return directIds.Concat(timetableIds).Distinct().ToList();
        }

        public static async Task<List<Department>> AssignedDepartmentsAsync(AppDbContext db, Teacher? t)
        {
            if (t == null) return new List<Department>();
            var subIds = await SubjectIdsAsync(db, t);
            var deptIds = await db.Subjects.AsNoTracking()
                .Where(s => subIds.Contains(s.Id) && s.Course != null)
                .Select(s => s.Course!.DepartmentId)
                .Distinct()
                .ToListAsync();
            foreach (var extraId in TeacherDepartmentHelper.ParseIds(t.AdditionalDepartmentIds))
            {
                if (!deptIds.Contains(extraId)) deptIds.Add(extraId);
            }
            if ((deptIds.Count == 0 || !string.IsNullOrWhiteSpace(t.AdditionalDepartmentIds)) && t.DepartmentId > 0 && !deptIds.Contains(t.DepartmentId))
                deptIds.Add(t.DepartmentId);
            return await db.Departments.AsNoTracking()
                .Where(d => d.IsActive && deptIds.Contains(d.Id))
                .OrderBy(d => d.Name)
                .ToListAsync();
        }

        public static IQueryable<Subject> SubjectsQuery(AppDbContext db, Teacher? t)
        {
            if (t == null) return db.Subjects.Where(_ => false);
            return db.Subjects.Include(s => s.Course!).ThenInclude(c => c.Department).Include(s => s.Semester)
                .Where(s => s.TeacherId == t.Id || (s.TeacherId == null && db.Timetables.Any(x => x.SubjectId == s.Id && x.TeacherId == t.Id)))
                .OrderByDescending(s => s.TeacherId == t.Id)
                .ThenBy(s => s.SemesterId)
                .ThenBy(s => s.Code);
        }
    }

    [Area("Teacher"), Authorize(Roles = Roles.Teacher + "," + Roles.HOD)]
    public class DashboardController : Controller
    {
        private readonly AppDbContext _db; private readonly CurrentPerson _me; private readonly TeacherScheduleService _schedule;
        public DashboardController(AppDbContext db, CurrentPerson me, TeacherScheduleService schedule) { _db = db; _me = me; _schedule = schedule; }
        public async Task<IActionResult> Index(int? departmentId = null, int? semesterId = null)
        {
            var t = await _me.TeacherAsync();
            var vm = new TeacherDashVm { Teacher = t, SelectedDepartmentId = departmentId, SelectedSemesterId = semesterId };
            if (t != null)
            {
                vm.AssignedDepartments = await TeacherScope.AssignedDepartmentsAsync(_db, t);
                if (vm.AssignedDepartments.Count == 1)
                    vm.SelectedDepartmentId = vm.AssignedDepartments[0].Id;
                else if (vm.SelectedDepartmentId.HasValue && !vm.AssignedDepartments.Any(d => d.Id == vm.SelectedDepartmentId.Value))
                    vm.SelectedDepartmentId = null;

                var schedule = await _schedule.GetTeacherScheduleAsync(t.Id, "Teacher");
                var subjectIds = await TeacherScope.SubjectIdsAsync(_db, t);
                var assignedSemIds = await _db.Subjects.AsNoTracking()
                    .Where(s => subjectIds.Contains(s.Id) && s.SemesterId != null)
                    .Select(s => s.SemesterId!.Value)
                    .Distinct()
                    .ToListAsync();
                vm.Semesters = await _db.Semesters.AsNoTracking()
                    .Where(s => assignedSemIds.Count == 0 || assignedSemIds.Contains(s.Id))
                    .OrderBy(s => s.Number)
                    .ToListAsync();
                if (vm.SelectedSemesterId.HasValue && !vm.Semesters.Any(s => s.Id == vm.SelectedSemesterId.Value))
                    vm.SelectedSemesterId = null;

                var subQ = _db.Subjects.AsNoTracking()
                    .Include(s => s.Course!).ThenInclude(c => c.Department)
                    .Include(s => s.Semester)
                    .Where(s => subjectIds.Contains(s.Id));
                if (vm.SelectedDepartmentId.HasValue)
                    subQ = subQ.Where(s => s.Course!.DepartmentId == vm.SelectedDepartmentId.Value);
                if (vm.SelectedSemesterId.HasValue)
                    subQ = subQ.Where(s => s.SemesterId == vm.SelectedSemesterId.Value);
                vm.Subjects = await subQ.OrderBy(s => s.SemesterId).ThenBy(s => s.Code).ToListAsync();

                var todayList = schedule?.Days.FirstOrDefault(d => d.IsToday)?.Classes ?? new List<Timetable>();
                if (vm.SelectedDepartmentId.HasValue)
                    todayList = todayList.Where(c => c.Subject?.Course?.DepartmentId == vm.SelectedDepartmentId.Value).ToList();
                if (vm.SelectedSemesterId.HasValue)
                    todayList = todayList.Where(c => c.Subject?.SemesterId == vm.SelectedSemesterId.Value).ToList();
                vm.Today = todayList;

                var todayDate = DateOnly.FromDateTime(DateTime.Today);
                var absence = await _db.TeacherAbsences.AsNoTracking().FirstOrDefaultAsync(a => a.TeacherId == t.Id && a.Date == todayDate);
                vm.AbsentToday = absence != null; vm.AbsentNote = absence?.Note;
                var att = new AttendanceService(_db);
                var ids = new HashSet<int>();
                foreach (var s in vm.Subjects) foreach (var st in await att.RosterAsync(s)) ids.Add(st.Id);
                vm.StudentCount = ids.Count;

                vm.StruckOffStudents = await _db.Students.AsNoTracking().Include(s => s.Course)
                    .Where(s => s.Status == PersonStatus.StruckOff && ids.Contains(s.Id))
                    .OrderBy(s => s.FullName.Contains("(mig)") ? 2 : (s.FullName.Contains("(SR)") || s.RollNo == null || s.RollNo == "" ? 1 : 0)).ThenBy(s => s.RollNo).ThenBy(s => s.FullName).ToListAsync();

                var assignedDeptIds = vm.AssignedDepartments.Select(d => d.Id).ToList();
                var examQ = _db.ExamSchedules.AsNoTracking()
                    .Include(e => e.Examination)
                    .Include(e => e.Subject!).ThenInclude(s => s.Course)
                    .Include(e => e.Classroom)
                    .Include(e => e.Invigilator)
                    .Where(e => e.IsAnnounced && e.Examination != null && e.Date >= todayDate
                        && (subjectIds.Contains(e.SubjectId) || e.InvigilatorTeacherId == t.Id));
                if (vm.SelectedDepartmentId.HasValue)
                    examQ = examQ.Where(e => e.Subject!.Course!.DepartmentId == vm.SelectedDepartmentId.Value);
                if (vm.SelectedSemesterId.HasValue)
                    examQ = examQ.Where(e => e.Subject!.SemesterId == vm.SelectedSemesterId.Value);
                vm.UpcomingExams = await examQ.OrderBy(e => e.Date).ThenBy(e => e.StartTime).Take(10).ToListAsync();
            }
            var today = DateOnly.FromDateTime(DateTime.Today);
            var deptIds = vm.AssignedDepartments.Select(d => d.Id).ToList();
            vm.Notices = await _db.Notices.AsNoTracking()
                .Where(n => n.IsPublished
                    && (n.Audience == Audience.Everyone || n.Audience == Audience.Teachers || n.Audience == Audience.TeachersAndHOD)
                    && (n.DepartmentId == null || deptIds.Contains(n.DepartmentId.Value))
                    && (n.ExpiresOn == null || n.ExpiresOn >= today))
                .OrderByDescending(n => n.PublishedOn)
                .Take(5)
                .ToListAsync();
            return View(vm);
        }

        /// <summary>Teacher marks himself absent for today: today's classes are cancelled and students are told.</summary>
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAbsent(string? note)
        {
            var t = await _me.TeacherAsync();
            if (t == null) return NotFound();
            var today = DateOnly.FromDateTime(DateTime.Today);
            if (!await _db.TeacherAbsences.AnyAsync(a => a.TeacherId == t.Id && a.Date == today))
            {
                _db.TeacherAbsences.Add(new TeacherAbsence { TeacherId = t.Id, Date = today, Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim() });
                await _db.SaveChangesAsync();
                await NotifyAsync(t, absent: true, note);
            }
            TempData["Success"] = "You are marked absent for today. Your classes today show as cancelled to students and are not counted as lectures held.";
            return RedirectToAction(nameof(Index));
        }

        /// <summary>Tells the department HOD, the Admins and the students of today's classes that this teacher is absent (or back).</summary>
        private async Task NotifyAsync(Teacher t, bool absent, string? note)
        {
            var dow = DateTime.Today.DayOfWeek;
            var classes = await _db.Timetables.AsNoTracking().Include(x => x.Subject).Where(x => x.TeacherId == t.Id && x.Day == dow).ToListAsync();
            var reason = string.IsNullOrWhiteSpace(note) ? "" : $" Reason: {note.Trim()}.";
            var list = new List<Notification>();
            // Admin
            list.Add(new Notification
            {
                Role = Roles.Admin, Url = "/Admin/Dashboard",
                Title = absent ? $"Teacher absent today: {t.FullName}" : $"Teacher is present today: {t.FullName}",
                Message = absent ? $"{t.FullName} marked absent for today; {classes.Count} class(es) cancelled.{reason}" : $"{t.FullName} is present today; classes are active again."
            });
            // Department HOD
            var hodUserId = await _db.Departments.AsNoTracking().Where(d => d.Id == t.DepartmentId).Select(d => d.HodTeacher!.UserId).FirstOrDefaultAsync();
            if (!string.IsNullOrEmpty(hodUserId) && hodUserId != t.UserId)
                list.Add(new Notification
                {
                    UserId = hodUserId, Url = "/HOD/Dashboard",
                    Title = absent ? $"Teacher absent today: {t.FullName}" : $"Teacher is present today: {t.FullName}",
                    Message = absent ? $"{t.FullName} marked absent for today; {classes.Count} class(es) cancelled.{reason}" : $"{t.FullName} is present today; classes are active again."
                });
            // Students of today's classes
            var studentUserIds = new HashSet<string>();
            foreach (var c in classes)
            {
                if (c.Subject == null) continue;
                var q = _db.Students.AsNoTracking().Where(s => s.UserId != null && s.CourseId == c.Subject.CourseId && s.Status == PersonStatus.Active);
                if (c.SectionId != null) q = q.Where(s => s.SectionId == null || s.SectionId == c.SectionId);
                if (c.Subject.SemesterId != null) q = q.Where(s => s.SemesterId == null || s.SemesterId == c.Subject.SemesterId);
                foreach (var uid in await q.Select(s => s.UserId!).ToListAsync()) studentUserIds.Add(uid);
            }
            var subjectNames = string.Join(", ", classes.Select(c => c.Subject?.Name).Where(n => n != null).Distinct());
            foreach (var uid in studentUserIds)
                list.Add(new Notification
                {
                    UserId = uid, Url = "/Student/Dashboard",
                    Title = absent ? $"Class cancelled today: {subjectNames}" : $"Class is on today: {subjectNames}",
                    Message = absent ? $"{t.FullName} is absent today, so the {subjectNames} class is cancelled.{reason}" : $"{t.FullName} is present today, so the {subjectNames} class will be held as scheduled."
                });
            _db.Notifications.AddRange(list);
            await _db.SaveChangesAsync();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UndoAbsent()
        {
            var t = await _me.TeacherAsync();
            if (t == null) return NotFound();
            var today = DateOnly.FromDateTime(DateTime.Today);
            var rows = await _db.TeacherAbsences.Where(a => a.TeacherId == t.Id && a.Date == today).ToListAsync();
            foreach (var r in rows) r.IsDeleted = true;
            await _db.SaveChangesAsync();
            if (rows.Count > 0) await NotifyAsync(t, absent: false, null);
            TempData["Success"] = "Absence removed. Your classes today are active again.";
            return RedirectToAction(nameof(Index));
        }
    }

    [Area("Teacher"), Authorize(Roles = Roles.Teacher + "," + Roles.HOD)]
    public class ProfileController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CurrentPerson _me;
        private readonly FileService _files;
        private readonly AuditService _audit;
        public ProfileController(AppDbContext db, CurrentPerson me, FileService files, AuditService audit)
        {
            _db = db; _me = me; _files = files; _audit = audit;
        }

        public async Task<IActionResult> Index()
        {
            var t = await _me.TeacherAsync();
            if (t == null) return NotFound();
            var assignedDepts = await TeacherScope.AssignedDepartmentsAsync(_db, t);
            ViewBag.AssignedDepartments = assignedDepts.Select(d => d.Name).ToList();
            return View("~/Areas/Teacher/Views/Profile/Index.cshtml", t);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(string fullName, string? phone, string? qualification, int experienceYears, string? designation, string? address, IFormFile? photo, bool removePhoto = false)
        {
            var t = await _me.TeacherAsync();
            if (t == null) return NotFound();
            if (!string.IsNullOrWhiteSpace(fullName)) t.FullName = fullName.Trim();
            t.Phone = phone?.Trim();
            t.Qualification = qualification?.Trim();
            t.ExperienceYears = Math.Clamp(experienceYears, 0, 60);
            t.Designation = designation?.Trim();
            t.Address = address?.Trim();
            if (photo is { Length: > 0 })
            {
                var (url, err) = await _files.SaveAsync(photo, "teacher", imagesOnly: true, recordMedia: false);
                if (err != null) { TempData["Error"] = err; return RedirectToAction(nameof(Index)); }
                t.Photo = url;
                t.ShowInGallery = true;
            }
            else if (removePhoto) t.Photo = null;

            await _db.SaveChangesAsync();
            await _audit.LogAsync("UpdateProfile", "Teacher", $"{t.FullName} updated profile/photo");
            TempData["Success"] = "Your profile and photograph have been updated and are now visible on the college website.";
            return RedirectToAction(nameof(Index));
        }
    }

    [Area("Teacher"), Authorize(Roles = Roles.Teacher + "," + Roles.HOD)]
    public class SubjectsController : CrudController<Subject>
    {
        protected override string Title => "My Classes (Subjects)";
        protected override bool CanCreate => false; protected override bool CanEdit => false; protected override bool CanDelete => false;
        protected override string[]? ListProps => new[] { "Code", "Name", "CreditHours", "CourseId", "SemesterId" };
        protected override async Task<IQueryable<Subject>> ScopeAsync(IQueryable<Subject> q)
        {
            var t = await Svc<CurrentPerson>().TeacherAsync();
            if (t == null) return q.Where(_ => false);
            var subIds = await TeacherScope.SubjectIdsAsync(Db, t);
            return q.Where(s => subIds.Contains(s.Id));
        }
        protected override List<RowAction> RowActions => new() { new("Mark attendance", "Mark", "bi-check2-square", "btn-outline-primary", Controller: "Attendance", IdParam: "subjectId") };

        public override async Task<IActionResult> Index(string? q, string? sort, string? dir, int page = 1, string? export = null, bool deleted = false)
        {
            var t = await Svc<CurrentPerson>().TeacherAsync();
            if (t != null)
            {
                var schedSvc = Svc<TeacherScheduleService>();
                var vm = await schedSvc.GetTeacherScheduleAsync(t.Id, AreaName, Request.Query["day"].ToString());
                if (vm != null)
                {
                    vm.CanManage = false;
                    vm.BackUrl = "/Teacher/Dashboard";
                    return View("~/Views/Shared/Subjects/TeacherSchedule.cshtml", vm);
                }
            }
            return await base.Index(q, sort, dir, page, export);
        }
    }

    [Area("Teacher"), Authorize(Roles = Roles.Teacher + "," + Roles.HOD)]
    public class StudentsController : CrudController<Student>
    {
        protected override string Title => "My Students";
        protected override string SearchPlaceholder => "Search students by Name, Roll No, or Registration No...";
        protected override bool CanCreate => false; protected override bool CanEdit => false; protected override bool CanDelete => false;
        protected override bool CanChangeStudentStatus => true;
        protected override async Task<string[]?> ExcludeFiltersAsync()
        {
            var t = await Svc<CurrentPerson>().TeacherAsync();
            var depts = await TeacherScope.AssignedDepartmentsAsync(Db, t);
            return depts.Count > 1
                ? new[] { "CourseId", "SectionId" }
                : new[] { "DepartmentId", "CourseId", "SectionId" };
        }
        protected override async Task<List<SelectListItem>> FilterOptionsAsync(string name, Type principal)
        {
            if (name == "DepartmentId")
            {
                var t = await Svc<CurrentPerson>().TeacherAsync();
                var depts = await TeacherScope.AssignedDepartmentsAsync(Db, t);
                return depts.Select(d => new SelectListItem(d.Name, d.Id.ToString())).ToList();
            }
            return await base.FilterOptionsAsync(name, principal);
        }
        protected override string[]? ListProps => new[] { "RollNo", "RegistrationNo", "FullName", "FatherName", "DepartmentId", "SemesterId", "Status" };
        protected override string DefaultSort => "RollNo";
        protected override List<RowAction> RowActions => new()
        {
            new("Transcript", "Transcript", "bi-file-earmark-medical", "btn-outline-primary"),
            new("Update Status", "UpdateStatus", "bi-person-gear", "btn-outline-warning"),
            new("Struck Off", "StruckOff", "bi-person-slash", "btn-outline-danger", true, "Mark this student as Struck Off due to 10+ days absence? This will be visible to Student, Teacher, HOD & Admin.", "Status", "Active"),
            new("Re-Admit", "ReAdmit", "bi-person-check", "btn-outline-success", true, "Restore this Struck-Off student back to Active status?", "Status", "!Active")
        };
        protected override async Task<IQueryable<Student>> ScopeAsync(IQueryable<Student> q)
        {
            var t = await Svc<CurrentPerson>().TeacherAsync();
            if (t == null) return q.Where(_ => false);
            var subs = await TeacherScope.SubjectsQuery(Db, t).ToListAsync();
            var ids = new HashSet<int>(); var att = Svc<AttendanceService>();
            foreach (var s in subs) foreach (var st in await att.RosterAsync(s)) ids.Add(st.Id);
            var deptIds = (await TeacherScope.AssignedDepartmentsAsync(Db, t)).Select(d => d.Id).ToList();
            return q.Where(s => deptIds.Contains(s.DepartmentId) || ids.Contains(s.Id));
        }
        public async Task<IActionResult> Transcript(int id, [FromQuery] int[]? sem)
        {
            var vm = await Svc<ExamService>().BuildTranscriptAsync(id, "Teacher", sem);
            return vm == null ? NotFound() : View("~/Views/Shared/Transcript.cshtml", vm);
        }
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> StruckOff(int id)
        {
            var t = await Svc<CurrentPerson>().TeacherAsync();
            var st = await Svc<AttendanceService>().SetStudentStruckOffAsync(id, true, $"Teacher {t?.FullName ?? User.Identity?.Name}");
            if (st == null) return NotFound();
            await Audit.LogAsync("StruckOff", "Student", $"{st.RollNo} - {st.FullName} marked Struck Off");
            TempData["Success"] = $"{st.FullName} (Roll No: {st.RollNo ?? st.RegistrationNo}) has been marked Struck Off. Visible to Student, Teacher, HOD & Admin.";
            return RedirectToAction(nameof(Index));
        }
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ReAdmit(int id)
        {
            var t = await Svc<CurrentPerson>().TeacherAsync();
            var st = await Svc<AttendanceService>().SetStudentStruckOffAsync(id, false, $"Teacher {t?.FullName ?? User.Identity?.Name}");
            if (st == null) return NotFound();
            await Audit.LogAsync("ReAdmit", "Student", $"{st.RollNo} - {st.FullName} re-admitted");
            TempData["Success"] = $"{st.FullName} has been restored to Active status.";
            return RedirectToAction(nameof(Index));
        }
    }

    [Area("Teacher"), Authorize(Roles = Roles.Teacher + "," + Roles.HOD)]
    public class AttendanceController : CrudController<Attendance>
    {
        protected override string Title => "Attendance Records";
        protected override bool CanCreate => false; protected override bool CanEdit => false; protected override bool CanDelete => false;
        protected override string[]? ListProps => new[] { "Date", "StudentId", "SubjectId", "Status" };
        protected override string DefaultSort => "Date";
        protected override List<RowAction> ToolbarActions => new() { new("Mark attendance", "Mark", "bi-check2-square", "btn-primary") };
        protected override bool HasDateFilter => true;
        protected override DateOnly? DefaultDateFilter => DateOnly.FromDateTime(DateTime.Today);
        protected override IQueryable<Attendance> ApplyDateFilter(IQueryable<Attendance> q, DateOnly date) => q.Where(a => a.Date == date);
        protected override async Task<List<SelectListItem>> FilterOptionsAsync(string name, Type principal)
        {
            var t = await Svc<CurrentPerson>().TeacherAsync();
            if (name == "MarkedByTeacherId")
                return t == null ? new List<SelectListItem>() : new List<SelectListItem> { new(t.FullName, t.Id.ToString()) };
            if (name == "SubjectId")
            {
                var subjects = await TeacherScope.SubjectsQuery(Db, t).AsNoTracking().ToListAsync();
                return subjects.Select(s => new SelectListItem($"{s.Code} - {s.Name}", s.Id.ToString())).ToList();
            }
            return await base.FilterOptionsAsync(name, principal);
        }
        protected override async Task<IQueryable<Attendance>> ScopeAsync(IQueryable<Attendance> q)
        {
            var t = await Svc<CurrentPerson>().TeacherAsync();
            if (t == null) return q.Where(_ => false);
            var subjectIds = await TeacherScope.SubjectIdsAsync(Db, t);
            return q.Where(a => subjectIds.Contains(a.SubjectId) || a.MarkedByTeacherId == t.Id);
        }

        public override async Task<IActionResult> Index(string? q, string? sort, string? dir, int page = 1, string? export = null, bool deleted = false)
        {
            if (deleted)
                return await base.Index(q, sort, dir, page, export, deleted);
            var t = await Svc<CurrentPerson>().TeacherAsync();
            var assignedDepts = await TeacherScope.AssignedDepartmentsAsync(Db, t);
            var allowedDeptIds = assignedDepts.Select(d => d.Id).ToList();
            var allowedSubIds = await TeacherScope.SubjectIdsAsync(Db, t);

            var rawDept = Request.Query["DepartmentId"].ToString();
            if (string.IsNullOrEmpty(rawDept)) rawDept = Request.Query["departmentId"].ToString();
            int? departmentId = int.TryParse(rawDept, out var did) ? did : null;

            var rawSem = Request.Query["SemesterId"].ToString();
            if (string.IsNullOrEmpty(rawSem)) rawSem = Request.Query["semesterId"].ToString();
            int? semesterId = int.TryParse(rawSem, out var semId) ? semId : null;

            var rawSub = Request.Query["SubjectId"].ToString();
            if (string.IsNullOrEmpty(rawSub)) rawSub = Request.Query["subjectId"].ToString();
            int? subjectId = int.TryParse(rawSub, out var subId) ? subId : null;

            var rawSt = Request.Query["StudentId"].ToString();
            if (string.IsNullOrEmpty(rawSt)) rawSt = Request.Query["studentId"].ToString();
            int? studentId = int.TryParse(rawSt, out var stId) ? stId : null;

            DateOnly? date = DateOnly.TryParse(Request.Query["date"].ToString(), out var dt) ? dt : null;
            var subjectQuery = Request.Query["subjectQuery"].ToString();
            bool isExport = export is "xlsx" or "pdf";

            var vm = await Svc<AttendanceService>().BuildRecordsAsync("Teacher", Title, departmentId, semesterId, null, subjectId, studentId, q, subjectQuery, date, page,
                allowedDepartmentIds: allowedDeptIds, allowedSubjectIds: allowedSubIds, fixedTeacherId: t?.Id,
                showDepartmentFilter: allowedDeptIds.Count > 1, showTeacherFilter: false, canMarkAttendance: true, exportAll: isExport,
                academicSessionId: int.TryParse(Request.Query["AcademicSessionId"].ToString(), out var asid) ? asid : null);
            if (isExport)
            {
                var facultyName = t != null ? $"{t.FullName} ({t.Designation ?? "Faculty Member"}, {t.Department?.Name ?? "Faculty"})" : (User.Identity?.Name ?? "Faculty Member");
                var table = CollegeMS.AdminArea.AttendanceController.BuildFilteredRecordsReportTable(vm, facultyName);
                return export == "pdf"
                    ? File(Reports.ToPdf(table), "application/pdf", $"Attendance_Records_{DateTime.Now:yyyyMMdd}.pdf")
                    : File(Reports.ToExcel(table), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Attendance_Records_{DateTime.Now:yyyyMMdd}.xlsx");
            }
            return View("~/Views/Shared/Attendance/Records.cshtml", vm);
        }

        public async Task<IActionResult> StudentReport(int id, int? semesterId = null, int? subjectId = null, string? format = null)
        {
            var uid = Svc<CurrentPerson>().UserId;
            var t = await Db.Teachers.AsNoTracking().Include(x => x.Department).FirstOrDefaultAsync(x => x.UserId == uid);
            var allowedSubIds = await TeacherScope.SubjectIdsAsync(Db, t);
            var facultyName = t != null ? $"{t.FullName} ({t.Designation ?? "Lecturer"}, {t.Department?.Name ?? "Faculty"})" : (User.Identity?.Name ?? "Faculty Member");
            var vm = await Svc<AttendanceService>().BuildStudentAttendanceReportAsync(id, "Teacher", semesterId, subjectId, facultyName, "Faculty / Subject Teacher", allowedSubIds);
            if (vm == null) return NotFound();
            if (format is "pdf" or "xlsx")
            {
                var table = CollegeMS.AdminArea.AttendanceController.BuildStudentReportTable(vm);
                var rep = Svc<ReportService>();
                return format == "pdf"
                    ? File(rep.ToPdf(table), "application/pdf", $"Attendance_{vm.Student.RollNo ?? vm.Student.RegistrationNo}.pdf")
                    : File(rep.ToExcel(table), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Attendance_{vm.Student.RollNo ?? vm.Student.RegistrationNo}.xlsx");
            }
            return View("~/Views/Shared/Attendance/StudentReport.cshtml", vm);
        }

        public async Task<IActionResult> Mark(int? subjectId, DateOnly? date, int? departmentId = null, int? semesterId = null)
        {
            var t = await Svc<CurrentPerson>().TeacherAsync();
            var assignedDepts = await TeacherScope.AssignedDepartmentsAsync(Db, t);
            var allSubjects = await TeacherScope.SubjectsQuery(Db, t).AsNoTracking().ToListAsync();
            if (assignedDepts.Count == 1) departmentId = assignedDepts[0].Id;
            else if (departmentId.HasValue && !assignedDepts.Any(d => d.Id == departmentId.Value)) departmentId = null;

            var subjects = allSubjects.AsEnumerable();
            if (departmentId.HasValue) subjects = subjects.Where(s => s.Course?.DepartmentId == departmentId.Value);
            if (semesterId.HasValue) subjects = subjects.Where(s => s.SemesterId == semesterId.Value);
            var filteredSubjects = subjects.ToList();

            if (subjectId.HasValue && !allSubjects.Any(s => s.Id == subjectId.Value)) return Forbid();
            if (subjectId.HasValue && !filteredSubjects.Any(s => s.Id == subjectId.Value)) subjectId = null;
            var markDate = date ?? DateOnly.FromDateTime(DateTime.Today);
            if (t != null && await Db.TeacherAbsences.AnyAsync(a => a.TeacherId == t.Id && a.Date == markDate))
                TempData["Error"] = "You are marked absent on this date, so your classes are cancelled and attendance cannot be marked. Remove your absence from the dashboard if you did take the class.";
            var vm = await Svc<AttendanceService>().SheetAsync(filteredSubjects, subjectId, markDate);
            var assignedSemIds = allSubjects.Where(s => s.SemesterId.HasValue).Select(s => s.SemesterId!.Value).Distinct().ToHashSet();
            vm.Departments = assignedDepts;
            vm.Semesters = await Db.Semesters.AsNoTracking().Where(s => assignedSemIds.Count == 0 || assignedSemIds.Contains(s.Id)).OrderBy(s => s.Number).ToListAsync();
            vm.DepartmentId = departmentId;
            vm.SemesterId = semesterId;
            vm.Area = "Teacher"; vm.Controller = "Attendance";
            return View("~/Views/Shared/Attendance/Mark.cshtml", vm);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveMark(int subjectId, DateOnly date, Dictionary<int, AttendanceStatus> status)
        {
            var t = await Svc<CurrentPerson>().TeacherAsync();
            if (t == null || !await TeacherScope.SubjectsQuery(Db, t).AnyAsync(s => s.Id == subjectId)) return Forbid();
            if (date > DateOnly.FromDateTime(DateTime.Today)) { TempData["Error"] = "Cannot mark attendance for a future date."; return RedirectToAction(nameof(Mark), new { subjectId, date }); }
            if (await Db.TeacherAbsences.AnyAsync(a => a.TeacherId == t.Id && a.Date == date)) { TempData["Error"] = "You are marked absent on this date: the class is cancelled, so attendance was not saved."; return RedirectToAction(nameof(Mark), new { subjectId, date }); }
            await Svc<AttendanceService>().SaveAsync(subjectId, date, status, t.Id);
            await Audit.LogAsync("MarkAttendance", "Attendance", $"Subject {subjectId} on {date} ({status.Count} students)");
            TempData["Success"] = $"Attendance saved for {status.Count} students.";
            return RedirectToAction(nameof(Mark), new { subjectId, date });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> StruckOff(int id, int? subjectId, DateOnly? date)
        {
            var t = await Svc<CurrentPerson>().TeacherAsync();
            var st = await Svc<AttendanceService>().SetStudentStruckOffAsync(id, true, $"Teacher {t?.FullName ?? User.Identity?.Name}");
            if (st == null) return NotFound();
            await Audit.LogAsync("StruckOff", "Student", $"{st.RollNo} - {st.FullName} marked Struck Off from Attendance sheet");
            TempData["Success"] = $"{st.FullName} (Roll No: {st.RollNo ?? st.RegistrationNo}) marked Struck Off. Visible to Student, Teacher, HOD & Admin.";
            return RedirectToAction(nameof(Mark), new { subjectId, date });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ReAdmit(int id, int? subjectId, DateOnly? date)
        {
            var t = await Svc<CurrentPerson>().TeacherAsync();
            var st = await Svc<AttendanceService>().SetStudentStruckOffAsync(id, false, $"Teacher {t?.FullName ?? User.Identity?.Name}");
            if (st == null) return NotFound();
            await Audit.LogAsync("ReAdmit", "Student", $"{st.RollNo} - {st.FullName} restored to Active");
            TempData["Success"] = $"{st.FullName} restored to Active status.";
            return RedirectToAction(nameof(Mark), new { subjectId, date });
        }
    }

    [Area("Teacher"), Authorize(Roles = Roles.Teacher + "," + Roles.HOD)]
    public class ExaminationsController : Controller
    {
        private readonly ExamService _exams; private readonly CurrentPerson _me; private readonly AppDbContext _db; private readonly AuditService _audit;
        public ExaminationsController(ExamService e, CurrentPerson me, AppDbContext db, AuditService a) { _exams = e; _me = me; _db = db; _audit = a; }
        public IActionResult Index() => RedirectToAction(nameof(Marks));

        // Marks must be limited to subjects actually assigned to this teacher.
        // Reuse the same scope as attendance so all teacher permissions agree.
        private async Task<List<int>> MySubjects()
        {
            var t = await _me.TeacherAsync();
            return await TeacherScope.SubjectIdsAsync(_db, t);
        }

        public async Task<IActionResult> Marks(int? examinationId, int? subjectId, int? departmentId = null, int? semesterId = null, string? q = null)
        {
            var t = await _me.TeacherAsync();
            var allowedSubjectIds = await TeacherScope.SubjectIdsAsync(_db, t);
            var allowedDeptIds = (await TeacherScope.AssignedDepartmentsAsync(_db, t)).Select(d => d.Id).ToList();
            if (subjectId.HasValue && !allowedSubjectIds.Contains(subjectId.Value)) return Forbid();

            var vm = await _exams.SheetAsync(examinationId, subjectId, allowedSubjectIds, departmentId, semesterId, q, allowedDeptIds);
            vm.Area = "Teacher"; vm.Controller = "Examinations";
            return View("~/Views/Shared/Marks/Sheet.cshtml", vm);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveMarks(
            int examinationId,
            int subjectId,
            decimal totalMarks = 100,
            Dictionary<int, decimal?>? obtained = null,
            Dictionary<int, decimal?>? presentation = null,
            Dictionary<int, decimal?>? quiz = null,
            Dictionary<int, decimal?>? assignment = null,
            Dictionary<int, decimal?>? midterm = null,
            Dictionary<int, decimal?>? finalTerm = null)
        {
            if (!(await MySubjects()).Contains(subjectId)) return Forbid();
            var exam = await _db.Examinations.FindAsync(examinationId);
            if (exam is { IsPublished: true }) { TempData["Error"] = "Results are already published; marks can no longer be changed by teachers."; return RedirectToAction(nameof(Marks), new { examinationId, subjectId }); }
            var err = await _exams.SaveMarksAsync(examinationId, subjectId, totalMarks, obtained, presentation, quiz, assignment, midterm, finalTerm);
            if (err != null) TempData["Error"] = err; else { TempData["Success"] = "Marks saved (Internal 20: Presentation 10 + Quiz 5 + Assignment 5 | Mid Term 20 | Final Term 60 = Total 100)."; await _audit.LogAsync("EnterMarks", "Mark", $"Exam {examinationId}, subject {subjectId}"); }
            return RedirectToAction(nameof(Marks), new { examinationId, subjectId });
        }
    }

    [Area("Teacher"), Authorize(Roles = Roles.Teacher + "," + Roles.HOD)]
    public class ExamSchedulesController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CurrentPerson _me;
        public ExamSchedulesController(AppDbContext db, CurrentPerson me) { _db = db; _me = me; }

        public async Task<IActionResult> Index(int? examinationId = null)
        {
            var t = await _me.TeacherAsync();
            if (t == null) return Forbid();

            var subjectIds = await TeacherScope.SubjectIdsAsync(_db, t);

            var exams = await _db.Examinations.AsNoTracking()
                .OrderByDescending(e => e.StartDate)
                .ThenBy(e => e.Name)
                .ToListAsync();

            var selectedExamId = examinationId ?? exams.FirstOrDefault()?.Id;

            var query = _db.ExamSchedules.AsNoTracking()
                .Include(e => e.Examination)
                .Include(e => e.Subject!).ThenInclude(s => s.Course!).ThenInclude(c => c.Department)
                .Include(e => e.Subject!).ThenInclude(s => s.Semester)
                .Include(e => e.Classroom)
                .Include(e => e.Invigilator)
                .Where(e => e.IsAnnounced && e.Examination != null
                    && (subjectIds.Contains(e.SubjectId) || e.InvigilatorTeacherId == t.Id));

            if (selectedExamId.HasValue)
            {
                query = query.Where(e => e.ExaminationId == selectedExamId.Value);
            }

            var list = await query.OrderBy(e => e.Date).ThenBy(e => e.StartTime).ToListAsync();

            var vm = new TeacherExamScheduleVm
            {
                Teacher = t,
                SelectedExaminationId = selectedExamId,
                Examinations = exams,
                Items = list.Select(e => new TeacherExamScheduleItemVm
                {
                    Schedule = e,
                    IsSubjectTeacher = subjectIds.Contains(e.SubjectId),
                    IsInvigilator = e.InvigilatorTeacherId == t.Id
                }).ToList()
            };

            return View("~/Views/Shared/Examinations/TeacherSchedule.cshtml", vm);
        }
    }

    [Area("Teacher"), Authorize(Roles = Roles.Teacher + "," + Roles.HOD)]
    public class MarksController : CrudController<Mark>
    {
        protected override string Title => "My Subject Marks";
        protected override bool CanCreate => false; protected override bool CanEdit => false; protected override bool CanDelete => false;
        protected override string[]? ListProps => new[] { "ExaminationId", "SubjectId", "StudentId", "PresentationMarks", "QuizMarks", "AssignmentMarks", "MidtermMarks", "FinalMarks", "ObtainedMarks", "TotalMarks" };
        protected override async Task<IQueryable<Mark>> ScopeAsync(IQueryable<Mark> q)
        {
            var t = await Svc<CurrentPerson>().TeacherAsync();
            var subIds = await TeacherScope.SubjectIdsAsync(Db, t);
            return q.Where(m => subIds.Contains(m.SubjectId));
        }

        public override async Task<IActionResult> Index(string? q, string? sort, string? dir, int page = 1, string? export = null, bool deleted = false)
        {
            if (export is "xlsx" or "pdf" || deleted)
                return await base.Index(q, sort, dir, page, export, deleted);
            var t = await Svc<CurrentPerson>().TeacherAsync();
            var allowedSubIds = await TeacherScope.SubjectIdsAsync(Db, t);
            var allowedDeptIds = (await TeacherScope.AssignedDepartmentsAsync(Db, t)).Select(d => d.Id).ToList();
            int? departmentId = int.TryParse(Request.Query["DepartmentId"], out var did) ? did : null;
            int? semesterId = int.TryParse(Request.Query["SemesterId"], out var semId) ? semId : null;
            int? subjectId = int.TryParse(Request.Query["SubjectId"], out var subId) ? subId : null;
            int? examinationId = int.TryParse(Request.Query["ExaminationId"], out var exId) ? exId : null;
            var vm = await Svc<ExamService>().BuildMarksOverviewAsync("Teacher", "Marks", Title,
                departmentId: departmentId, semesterId: semesterId, subjectId: subjectId, examinationId: examinationId, q: q, page: page,
                allowedSubjectIds: allowedSubIds, allowedDepartmentIds: allowedDeptIds,
                academicSessionId: int.TryParse(Request.Query["AcademicSessionId"].ToString(), out var asid) ? asid : null);
            return View("~/Views/Shared/Marks/Overview.cshtml", vm);
        }
    }

    [Area("Teacher"), Authorize(Roles = Roles.Teacher + "," + Roles.HOD)]
    public class ResultsController : CrudController<Result>
    {
        protected override string Title => "Results (GPA & CGPA)";
        protected override bool CanCreate => false; protected override bool CanEdit => false; protected override bool CanDelete => false;
        protected override string[]? ListProps => new[] { "ExaminationId", "StudentId", "TotalMarks", "ObtainedMarks", "Percentage", "Gpa", "Cgpa", "Grade", "IsPass", "IsPublished" };
        protected override async Task<IQueryable<Result>> ScopeAsync(IQueryable<Result> q)
        {
            var t = await Svc<CurrentPerson>().TeacherAsync();
            var deptIds = (await TeacherScope.AssignedDepartmentsAsync(Db, t)).Select(d => d.Id).ToList();
            var subIds = await TeacherScope.SubjectIdsAsync(Db, t);
            return q.Where(r => deptIds.Contains(r.Student!.DepartmentId) && Db.Marks.Any(m => m.StudentId == r.StudentId && m.ExaminationId == r.ExaminationId && subIds.Contains(m.SubjectId)));
        }

        public override async Task<IActionResult> Index(string? q, string? sort, string? dir, int page = 1, string? export = null, bool deleted = false)
        {
            if (export is "xlsx" or "pdf" || deleted)
                return await base.Index(q, sort, dir, page, export, deleted);
            var t = await Svc<CurrentPerson>().TeacherAsync();
            var assignedDepts = await TeacherScope.AssignedDepartmentsAsync(Db, t);
            var allowedDeptIds = assignedDepts.Select(d => d.Id).ToList();
            string Q(string k1, string k2) { var v = Request.Query[k1].ToString(); return string.IsNullOrEmpty(v) ? Request.Query[k2].ToString() : v; }
            int? departmentId = int.TryParse(Q("DepartmentId", "departmentId"), out var did) && allowedDeptIds.Contains(did) ? did : (allowedDeptIds.Count == 1 ? allowedDeptIds[0] : null);
            int? academicSessionId = int.TryParse(Q("AcademicSessionId", "academicSessionId"), out var asid) ? asid : null;
            int? semesterId = int.TryParse(Q("SemesterId", "semesterId"), out var semId) ? semId : null;
            int? examinationId = int.TryParse(Q("ExaminationId", "examinationId"), out var exId) ? exId : null;
            var allowedSubIds = await TeacherScope.SubjectIdsAsync(Db, t);
            var vm = await Svc<ExamService>().BuildStudentResultDirectoryAsync("Teacher", Title, departmentId, academicSessionId, semesterId, examinationId, q, page,
                showDepartmentFilter: allowedDeptIds.Count > 1, allowedSubjectIds: allowedSubIds, allowedDepartmentIds: allowedDeptIds);
            if (allowedDeptIds.Count > 0)
            {
                vm.Departments = vm.Departments.Where(d => allowedDeptIds.Contains(d.Id)).ToList();
            }
            return View("~/Views/Shared/Results/StudentDirectory.cshtml", vm);
        }
    }

    [Area("Teacher"), Authorize(Roles = Roles.Teacher + "," + Roles.HOD)]
    public class TimetablesController : CrudController<Timetable>
    {
        protected override string Title => "My Timetable";
        protected override bool CanCreate => false; protected override bool CanEdit => false; protected override bool CanDelete => false;
        protected override string[]? ListProps => new[] { "Day", "Period", "StartTime", "EndTime", "SubjectId", "SectionId", "ClassroomId" };
        protected override async Task<IQueryable<Timetable>> ScopeAsync(IQueryable<Timetable> q)
        {
            var t = await Svc<CurrentPerson>().TeacherAsync();
            var id = t?.Id ?? -1;
            var subjectIds = await TeacherScope.SubjectIdsAsync(Db, t);
            return q.Where(x => x.TeacherId == id && subjectIds.Contains(x.SubjectId));
        }
        public override async Task<IActionResult> Index(string? q, string? sort, string? dir, int page = 1, string? export = null, bool deleted = false)
        {
            var t = await Svc<CurrentPerson>().TeacherAsync();
            var assignedDepts = await TeacherScope.AssignedDepartmentsAsync(Db, t);
            int? departmentId = int.TryParse(Request.Query["departmentId"].ToString(), out var did) ? did : null;
            int? semesterId = int.TryParse(Request.Query["semesterId"].ToString(), out var sid) ? sid : null;
            int? academicSessionId = int.TryParse(Request.Query["academicSessionId"].ToString(), out var asid) ? asid : null;
            if (assignedDepts.Count == 1) departmentId = null;
            var scoped = await ScopeAsync(Db.Timetables);
            var vm = await TimetableWeek.BuildAsync(scoped, Title, AreaName, ControllerName, canManage: false, showTeacher: false, showSection: true,
                day: Request.Query["day"].ToString(),
                allowDepartmentFilter: assignedDepts.Count > 1, departmentId: departmentId,
                allowSemesterFilter: true, semesterId: semesterId,
                allowSessionFilter: true, academicSessionId: academicSessionId);
            if (assignedDepts.Count > 1 && vm.DepartmentOptions.Count < assignedDepts.Count)
                vm.DepartmentOptions = assignedDepts.Select(d => new SelectListItem(d.Name, d.Id.ToString())).ToList();
            if (vm.SemesterOptions.Count == 0 && t != null)
            {
                var subSems = await TeacherScope.SubjectsQuery(Db, t)
                    .Where(s => s.SemesterId != null && s.Semester != null)
                    .Select(s => new { Id = s.SemesterId!.Value, s.Semester!.Name, s.Semester.Number })
                    .Distinct().OrderBy(x => x.Number).ToListAsync();
                vm.SemesterOptions = subSems.Select(x => new SelectListItem(x.Name, x.Id.ToString())).ToList();
            }
            await TimetableWeek.ApplySessionAsync(Db, vm, academicSessionId);
            return View("~/Views/Shared/Timetable/Week.cshtml", vm);
        }
    }

    [Area("Teacher"), Authorize(Roles = Roles.Teacher + "," + Roles.HOD)]
    public class NoticesController : CollegeMS.AdminArea.ScopedNoticesBase
    {
        protected override async Task OnCreatedDefaults(Notice e)
        {
            e.Audience = Audience.Students;
            var t = await Svc<CurrentPerson>().TeacherAsync();
            var depts = await TeacherScope.AssignedDepartmentsAsync(Db, t);
            if (depts.Count == 1) e.DepartmentId = depts[0].Id;
        }
        protected override async Task<List<SelectListItem>> FormOptionsAsync(string name, Type principal)
        {
            if (name == "DepartmentId")
            {
                var t = await Svc<CurrentPerson>().TeacherAsync();
                var depts = await TeacherScope.AssignedDepartmentsAsync(Db, t);
                return depts.Select(d => new SelectListItem(d.Name, d.Id.ToString())).ToList();
            }
            return await base.FormOptionsAsync(name, principal);
        }
        protected override async Task<List<SelectListItem>> FilterOptionsAsync(string name, Type principal)
        {
            if (name == "DepartmentId")
            {
                var t = await Svc<CurrentPerson>().TeacherAsync();
                var depts = await TeacherScope.AssignedDepartmentsAsync(Db, t);
                return depts.Select(d => new SelectListItem(d.Name, d.Id.ToString())).ToList();
            }
            return await base.FilterOptionsAsync(name, principal);
        }
        protected override async Task<string?> ValidateAsync(Notice e, bool isNew)
        {
            if (e.DepartmentId.HasValue)
            {
                var t = await Svc<CurrentPerson>().TeacherAsync();
                var depts = await TeacherScope.AssignedDepartmentsAsync(Db, t);
                if (!depts.Any(d => d.Id == e.DepartmentId.Value))
                    return "You can only target departments where you are assigned to teach.";
            }
            return null;
        }
        protected override async Task<IQueryable<Notice>> ScopeAsync(IQueryable<Notice> q)
        {
            var uid = CurrentUserId;
            var t = await Svc<CurrentPerson>().TeacherAsync();
            var deptIds = (await TeacherScope.AssignedDepartmentsAsync(Db, t)).Select(d => d.Id).ToList();
            return q.Where(n => n.CreatedByUserId == uid
                || ((n.Audience == Audience.Everyone || n.Audience == Audience.Teachers || n.Audience == Audience.TeachersAndHOD)
                    && (n.DepartmentId == null || deptIds.Contains(n.DepartmentId.Value))));
        }
    }

    [Area("Teacher"), Authorize(Roles = Roles.Teacher + "," + Roles.HOD)]
    public class ComplaintsController : ComplaintsBase { }
}

// ===================================================================
//  HOD AREA
// ===================================================================
namespace CollegeMS.HodArea
{
    internal static class HodScope
    {
        public static async Task<int> DeptId(HttpContext ctx)
        {
            var uid = ctx.RequestServices.GetRequiredService<CurrentPerson>().UserId;
            var db = ctx.RequestServices.GetRequiredService<AppDbContext>();
            var id = await db.Departments.Where(d => d.HodTeacher!.UserId == uid).Select(d => d.Id).FirstOrDefaultAsync();
            if (id != 0) return id;
            // Fallback: HOD role given but not set as department head -> use the department of the HOD's own teacher profile
            var tDept = await db.Teachers.Where(t => t.UserId == uid).Select(t => t.DepartmentId).FirstOrDefaultAsync();
            return tDept != 0 ? tDept : -1;
        }
    }

    [Area("HOD"), Authorize(Roles = Roles.HOD)]
    public class DashboardController : AnalyticsDashboardBase
    {
        protected override string Mode => "hod";
        protected override async Task<int?> ForcedDepartmentAsync() => await HodScope.DeptId(HttpContext);
    }

    [Area("HOD"), Authorize(Roles = Roles.HOD)]
    public class StudentFeesController : StudentFeesBase
    {
        protected override bool CanCreate => false;
        protected override bool CanEdit => false;
        protected override bool CanDelete => false;
        protected override bool CanGenerateInvoices => false;
        protected override List<RowAction> RowActions => new();
        protected override List<RowAction> ToolbarActions => new();
        protected override string[]? ListProps => new[] { "StudentId" };
        protected override string DisplayCell(PropertyInfo p, StudentFee e, Dictionary<string, Microsoft.EntityFrameworkCore.Metadata.IForeignKey> fks)
        {
            if (p.Name == "StudentId" && e.Student != null)
                return $"{e.Student.FullName} | {e.Student.FatherName} | {e.Student.RegistrationNo ?? "-"}";
            return base.DisplayCell(p, e, fks);
        }
        protected override async Task<IQueryable<StudentFee>> ScopeAsync(IQueryable<StudentFee> q)
        {
            q = await base.ScopeAsync(q);
            var deptId = await HodScope.DeptId(HttpContext);
            q = q.Where(f => f.Student!.DepartmentId == deptId);
            var state = Request.Query["state"].ToString();
            return state == "paid"
                ? q.Where(f => f.Status == FeeStatus.Paid)
                : state == "pending" ? q.Where(f => f.Status != FeeStatus.Paid) : q;
        }
    }

    [Area("HOD"), Authorize(Roles = Roles.HOD)]
    public class AdmissionsController : Controller
    {
        private readonly AppDbContext _db;
        private readonly AdmissionService _admissions;
        public AdmissionsController(AppDbContext db, AdmissionService admissions)
        {
            _db = db;
            _admissions = admissions;
        }

        public async Task<IActionResult> Index([FromQuery] AdminAdmissionFilterVm filter)
        {
            var deptId = await HodScope.DeptId(HttpContext);
            filter.DepartmentId = deptId;
            filter.Page = Math.Max(1, filter.Page);
            const int pageSize = 20;
            var (items, totalFiltered) = await _admissions.QueryAsync(filter, forcedDepartmentId: deptId, pageSize: pageSize);
            var stats = await _admissions.GetStatsAsync(deptId, filter.SessionId, filter.From, filter.To);

            var vm = new AdminAdmissionIndexVm
            {
                Stats = stats,
                Filter = filter,
                Items = items,
                TotalFiltered = totalFiltered,
                Page = filter.Page,
                TotalPages = Math.Max(1, (int)Math.Ceiling(totalFiltered / (double)pageSize)),
                Departments = await _db.Departments.AsNoTracking().Where(d => d.Id == deptId).ToListAsync(),
                Courses = await _db.Courses.AsNoTracking().Include(c => c.Department).Where(c => c.DepartmentId == deptId).OrderBy(c => c.Name).ToListAsync(),
                Sessions = await _db.AcademicSessions.AsNoTracking().OrderByDescending(s => s.IsCurrent).ThenByDescending(s => s.StartDate).ToListAsync(),
                IsHodReadOnly = true
            };
            return View("~/Areas/Admin/Views/Admissions/Index.cshtml", vm);
        }

        public async Task<IActionResult> Details(int id)
        {
            var deptId = await HodScope.DeptId(HttpContext);
            var app = await _admissions.GetDetailsByIdAsync(id);
            if (app == null || (app.DepartmentId ?? app.Course?.DepartmentId) != deptId)
                return NotFound();

            var vm = new AdminAdmissionDetailsVm
            {
                Application = app,
                StudentSummary = await _admissions.GetStudentSummaryAsync(app.StudentId),
                IsHodReadOnly = true
            };
            return View("~/Areas/Admin/Views/Admissions/Details.cshtml", vm);
        }
    }

    [Area("HOD"), Authorize(Roles = Roles.HOD)]
    public class ReportsController : ReportsBase
    {
        protected override string[] AllowedKeys => new[] { "enrollment", "semesters", "attendance", "exams", "teachers", "performance", "admissions" };
        protected override async Task<int?> ForcedDepartmentAsync() => await HodScope.DeptId(HttpContext);
    }

    [Area("HOD"), Authorize(Roles = Roles.HOD)]
    public class StudentsController : CrudController<Student>
    {
        protected override string Title => "Department Students";
        protected override bool CanCreate => false; protected override bool CanEdit => false; protected override bool CanDelete => false;
        protected override bool CanChangeStudentStatus => true;
        protected override string DefaultSort => "RollNo";
        protected override string[]? ExcludeFilters => new[] { "DepartmentId", "CourseId", "SectionId" };
        protected override string[]? ListProps => new[] { "RollNo", "RegistrationNo", "FullName", "FatherName", "Gender", "CourseId", "SemesterId", "Status" };
        protected override List<RowAction> RowActions => new()
        {
            new("Transcript", "Transcript", "bi-file-earmark-medical", "btn-outline-primary"),
            new("Update Status", "UpdateStatus", "bi-person-gear", "btn-outline-warning"),
            new("Struck Off", "StruckOff", "bi-person-slash", "btn-outline-danger", true, "Mark this student as Struck Off due to 10+ days absence?", "Status", "Active"),
            new("Re-Admit", "ReAdmit", "bi-person-check", "btn-outline-success", true, "Restore this Struck-Off student back to Active status?", "Status", "!Active")
        };
        protected override async Task<IQueryable<Student>> ScopeAsync(IQueryable<Student> q) { var d = await HodScope.DeptId(HttpContext); return q.Where(s => s.DepartmentId == d); }
        public override async Task<IActionResult> Details(int id)
        {
            var deptId = await HodScope.DeptId(HttpContext);
            var vm = await Svc<AdmissionService>().BuildStudent360Async(id, AreaName, CanEdit, forcedDepartmentId: deptId);
            return vm == null ? NotFound() : View("~/Views/Shared/Students/Details360.cshtml", vm);
        }
        public async Task<IActionResult> Transcript(int id, [FromQuery] int[]? sem)
        {
            var vm = await Svc<ExamService>().BuildTranscriptAsync(id, "HOD", sem);
            return vm == null ? NotFound() : View("~/Views/Shared/Transcript.cshtml", vm);
        }
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> StruckOff(int id)
        {
            var st = await Svc<AttendanceService>().SetStudentStruckOffAsync(id, true, $"HOD ({User.Identity?.Name})");
            if (st == null) return NotFound();
            await Audit.LogAsync("StruckOff", "Student", $"{st.RollNo} - {st.FullName} marked Struck Off by HOD");
            TempData["Success"] = $"{st.FullName} marked Struck Off. Visible to Student, Teacher, HOD & Admin.";
            return RedirectToAction(nameof(Index));
        }
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ReAdmit(int id)
        {
            var st = await Svc<AttendanceService>().SetStudentStruckOffAsync(id, false, $"HOD ({User.Identity?.Name})");
            if (st == null) return NotFound();
            await Audit.LogAsync("ReAdmit", "Student", $"{st.RollNo} - {st.FullName} re-admitted by HOD");
            TempData["Success"] = $"{st.FullName} restored to Active status.";
            return RedirectToAction(nameof(Index));
        }
    }

    [Area("HOD"), Authorize(Roles = Roles.HOD)]
    public class TeachersController : CrudController<Teacher>
    {
        protected override string Title => "Department Faculty";
        protected override string SearchPlaceholder => "Search department faculty by ID, name, email, or phone...";
        protected override string[]? ExcludeFilters => new[] { "DepartmentId", "Status" };
        // HOD cannot enroll new system users or delete entire user accounts; HOD views department faculty and manages department association
        protected override bool CanCreate => false;
        protected override bool CanEdit => false;
        protected override bool CanDelete => false;
        protected override string[]? ListProps => new[] { "TeacherCode", "FullName", "Email", "Phone", "Designation", "Qualification", "Status" };
        protected override List<RowAction> RowActions => new()
        {
            new("Subjects & Classes", "Details", "bi-book", "btn-outline-primary"),
            new("Timetable", "Index", "bi-clock", "btn-outline-secondary", Controller: "Timetables", IdParam: "teacherId"),
            new("Remove from Dept", "RemoveFromDepartment", "bi-person-dash", "btn-outline-danger", true,
                "Remove this teacher from your department? Their subjects and classes in your department will be unassigned, while their user account and other department assignments remain intact.")
        };
        public override async Task<IActionResult> Details(int id)
        {
            var deptId = await HodScope.DeptId(HttpContext);
            var schedSvc = Svc<TeacherScheduleService>();
            var vm = await schedSvc.GetTeacherScheduleAsync(id, AreaName, departmentId: deptId);
            if (vm == null) return NotFound();
            return View("~/Views/Shared/Subjects/TeacherSchedule.cshtml", vm);
        }
        protected override async Task<IQueryable<Teacher>> ScopeAsync(IQueryable<Teacher> q)
        {
            var d = await HodScope.DeptId(HttpContext);
            var deptTeacherIds = await TeacherDepartmentHelper.GetTeacherIdsForDepartmentAsync(Db, d);
            return q.Where(s => deptTeacherIds.Contains(s.Id));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveFromDepartment(int id)
        {
            var deptId = await HodScope.DeptId(HttpContext);
            var teacher = await Db.Teachers.FirstOrDefaultAsync(t => t.Id == id);
            if (teacher == null) return NotFound();

            var dept = await Db.Departments.AsNoTracking().FirstOrDefaultAsync(d => d.Id == deptId);
            if (dept?.HodTeacherId == id)
            {
                TempData["Error"] = "You cannot remove the Head of Department from their own department.";
                return BackToIndexWithState();
            }

            // Unassign subjects and soft-delete timetable slots for this teacher in THIS department only
            var deptSubjects = await Db.Subjects.Include(s => s.Course)
                .Where(s => s.TeacherId == id && s.Course != null && s.Course.DepartmentId == deptId)
                .ToListAsync();
            foreach (var sub in deptSubjects)
                sub.TeacherId = null;

            var deptSlots = await Db.Timetables.Include(t => t.Subject!).ThenInclude(s => s.Course)
                .Where(t => t.TeacherId == id && t.Subject != null && t.Subject.Course != null && t.Subject.Course.DepartmentId == deptId)
                .ToListAsync();
            foreach (var slot in deptSlots)
                slot.IsDeleted = true;

            // Remove deptId from AdditionalDepartmentIds
            var extraIds = TeacherDepartmentHelper.ParseIds(teacher.AdditionalDepartmentIds);
            extraIds.Remove(deptId);

            // If this department was the teacher's primary department, shift primary to another active department if available
            if (teacher.DepartmentId == deptId)
            {
                var otherSubDept = await Db.Subjects.AsNoTracking()
                    .Where(s => s.TeacherId == id && s.Course != null && s.Course.DepartmentId != deptId)
                    .Select(s => (int?)s.Course!.DepartmentId)
                    .FirstOrDefaultAsync();
                var nextPrimary = extraIds.FirstOrDefault(x => x != deptId);
                if (nextPrimary > 0)
                {
                    teacher.DepartmentId = nextPrimary;
                    extraIds.Remove(nextPrimary);
                }
                else if (otherSubDept.HasValue && otherSubDept.Value > 0)
                {
                    teacher.DepartmentId = otherSubDept.Value;
                }
            }
            teacher.AdditionalDepartmentIds = TeacherDepartmentHelper.FormatIds(extraIds);

            await Db.SaveChangesAsync();
            await Audit.LogAsync("RemoveTeacherFromDept", "Teacher", $"Removed {teacher.FullName} from department #{deptId} ({deptSubjects.Count} subjects unassigned, {deptSlots.Count} classes cleared)");
            TempData["Success"] = $"{teacher.FullName} has been removed from {dept?.Name ?? "your department"} ({deptSubjects.Count} subject(s) and {deptSlots.Count} class slot(s) unassigned). Their account and assignments in other departments remain intact.";
            return BackToIndexWithState();
        }
    }

    [Area("HOD"), Authorize(Roles = Roles.HOD)]
    public class AttendanceController : CrudController<Attendance>
    {
        protected override string Title => "Department Attendance";
        protected override bool CanCreate => false; protected override bool CanEdit => false; protected override bool CanDelete => false;
        protected override string[]? ListProps => new[] { "Date", "StudentId", "SubjectId", "Status", "MarkedByTeacherId" };
        protected override string DefaultSort => "Date";
        protected override async Task<IQueryable<Attendance>> ScopeAsync(IQueryable<Attendance> q) { var d = await HodScope.DeptId(HttpContext); return q.Where(a => a.Student!.DepartmentId == d); }

        public override async Task<IActionResult> Index(string? q, string? sort, string? dir, int page = 1, string? export = null, bool deleted = false)
        {
            if (deleted)
                return await base.Index(q, sort, dir, page, export, deleted);
            var deptId = await HodScope.DeptId(HttpContext);
            var rawSem = Request.Query["SemesterId"].ToString();
            if (string.IsNullOrEmpty(rawSem)) rawSem = Request.Query["semesterId"].ToString();
            int? semesterId = int.TryParse(rawSem, out var semId) ? semId : null;

            var rawTid = Request.Query["MarkedByTeacherId"].ToString();
            if (string.IsNullOrEmpty(rawTid)) rawTid = Request.Query["markedByTeacherId"].ToString();
            int? markedByTeacherId = int.TryParse(rawTid, out var tid) ? tid : null;

            var rawSub = Request.Query["SubjectId"].ToString();
            if (string.IsNullOrEmpty(rawSub)) rawSub = Request.Query["subjectId"].ToString();
            int? subjectId = int.TryParse(rawSub, out var subId) ? subId : null;

            var rawSt = Request.Query["StudentId"].ToString();
            if (string.IsNullOrEmpty(rawSt)) rawSt = Request.Query["studentId"].ToString();
            int? studentId = int.TryParse(rawSt, out var stId) ? stId : null;

            DateOnly? date = DateOnly.TryParse(Request.Query["date"].ToString(), out var dt) ? dt : null;
            var subjectQuery = Request.Query["subjectQuery"].ToString();
            bool isExport = export is "xlsx" or "pdf";

            var vm = await Svc<AttendanceService>().BuildRecordsAsync("HOD", Title, deptId, semesterId, markedByTeacherId, subjectId, studentId, q, subjectQuery, date, page,
                allowedDepartmentIds: new List<int> { deptId },
                showDepartmentFilter: false, showTeacherFilter: true, canMarkAttendance: false, exportAll: isExport,
                academicSessionId: int.TryParse(Request.Query["AcademicSessionId"].ToString(), out var asid) ? asid : null);
            if (isExport)
            {
                var uid = Svc<CurrentPerson>().UserId;
                var t = await Db.Teachers.AsNoTracking().Include(x => x.Department).FirstOrDefaultAsync(x => x.UserId == uid);
                var hodName = t != null ? $"{t.FullName} (Head of Department, {t.Department?.Name ?? "Department"})" : (User.Identity?.Name ?? "Head of Department");
                var table = CollegeMS.AdminArea.AttendanceController.BuildFilteredRecordsReportTable(vm, hodName);
                return export == "pdf"
                    ? File(Reports.ToPdf(table), "application/pdf", $"Attendance_Records_{DateTime.Now:yyyyMMdd}.pdf")
                    : File(Reports.ToExcel(table), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Attendance_Records_{DateTime.Now:yyyyMMdd}.xlsx");
            }
            return View("~/Views/Shared/Attendance/Records.cshtml", vm);
        }

        public async Task<IActionResult> StudentReport(int id, int? semesterId = null, int? subjectId = null, string? format = null)
        {
            var uid = Svc<CurrentPerson>().UserId;
            var t = await Db.Teachers.AsNoTracking().Include(x => x.Department).FirstOrDefaultAsync(x => x.UserId == uid);
            var hodName = t != null ? $"{t.FullName} (Head of Department, {t.Department?.Name ?? "Department"})" : (User.Identity?.Name ?? "Head of Department");
            var vm = await Svc<AttendanceService>().BuildStudentAttendanceReportAsync(id, "HOD", semesterId, subjectId, hodName, "Head of Department (HOD)");
            if (vm == null) return NotFound();
            if (format is "pdf" or "xlsx")
            {
                var table = CollegeMS.AdminArea.AttendanceController.BuildStudentReportTable(vm);
                var rep = Svc<ReportService>();
                return format == "pdf"
                    ? File(rep.ToPdf(table), "application/pdf", $"Attendance_{vm.Student.RollNo ?? vm.Student.RegistrationNo}.pdf")
                    : File(rep.ToExcel(table), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Attendance_{vm.Student.RollNo ?? vm.Student.RegistrationNo}.xlsx");
            }
            return View("~/Views/Shared/Attendance/StudentReport.cshtml", vm);
        }
    }

    [Area("HOD"), Authorize(Roles = Roles.HOD)]
    public class MarksController : CrudController<Mark>
    {
        protected override string Title => "Department Marks";
        protected override bool CanCreate => false; protected override bool CanEdit => false; protected override bool CanDelete => false;
        protected override string[]? ListProps => new[] { "ExaminationId", "SubjectId", "StudentId", "PresentationMarks", "QuizMarks", "AssignmentMarks", "MidtermMarks", "FinalMarks", "ObtainedMarks", "TotalMarks" };
        protected override List<RowAction> ToolbarActions => new() { new("Enter marks", "Marks", "bi-pencil-square", "btn-primary", Controller: "Examinations") };
        protected override async Task<IQueryable<Mark>> ScopeAsync(IQueryable<Mark> q)
        {
            var d = await HodScope.DeptId(HttpContext);
            return q.Where(m => m.Student!.DepartmentId == d || m.Subject!.Course!.DepartmentId == d);
        }

        public override async Task<IActionResult> Index(string? q, string? sort, string? dir, int page = 1, string? export = null, bool deleted = false)
        {
            if (export is "xlsx" or "pdf" || deleted)
                return await base.Index(q, sort, dir, page, export, deleted);
            var deptId = await HodScope.DeptId(HttpContext);
            int? semesterId = int.TryParse(Request.Query["SemesterId"], out var semId) ? semId : null;
            int? subjectId = int.TryParse(Request.Query["SubjectId"], out var subId) ? subId : null;
            int? examinationId = int.TryParse(Request.Query["ExaminationId"], out var exId) ? exId : null;
            var vm = await Svc<ExamService>().BuildMarksOverviewAsync("HOD", "Marks", Title, departmentId: deptId, semesterId: semesterId, subjectId: subjectId, examinationId: examinationId, q: q, page: page, academicSessionId: int.TryParse(Request.Query["AcademicSessionId"].ToString(), out var asid) ? asid : null);
            return View("~/Views/Shared/Marks/Overview.cshtml", vm);
        }
    }

    [Area("HOD"), Authorize(Roles = Roles.HOD)]
    public class ResultsController : CrudController<Result>
    {
        protected override string Title => "Department Results (GPA & CGPA)";
        protected override bool CanCreate => false; protected override bool CanEdit => false; protected override bool CanDelete => false;
        protected override string[]? ListProps => new[] { "ExaminationId", "StudentId", "TotalMarks", "ObtainedMarks", "Percentage", "Gpa", "Cgpa", "Grade", "IsPass", "IsPublished" };
        protected override async Task<IQueryable<Result>> ScopeAsync(IQueryable<Result> q) { var d = await HodScope.DeptId(HttpContext); return q.Where(a => a.Student!.DepartmentId == d); }

        public override async Task<IActionResult> Index(string? q, string? sort, string? dir, int page = 1, string? export = null, bool deleted = false)
        {
            if (export is "xlsx" or "pdf" || deleted)
                return await base.Index(q, sort, dir, page, export, deleted);
            var deptId = await HodScope.DeptId(HttpContext);
            string Q(string k1, string k2) { var v = Request.Query[k1].ToString(); return string.IsNullOrEmpty(v) ? Request.Query[k2].ToString() : v; }
            int? academicSessionId = int.TryParse(Q("AcademicSessionId", "academicSessionId"), out var asid) ? asid : null;
            int? semesterId = int.TryParse(Q("SemesterId", "semesterId"), out var semId) ? semId : null;
            int? examinationId = int.TryParse(Q("ExaminationId", "examinationId"), out var exId) ? exId : null;
            var vm = await Svc<ExamService>().BuildStudentResultDirectoryAsync("HOD", Title, deptId, academicSessionId, semesterId, examinationId, q, page, showDepartmentFilter: false);
            return View("~/Views/Shared/Results/StudentDirectory.cshtml", vm);
        }
    }

    [Area("HOD"), Authorize(Roles = Roles.HOD)]
    public class SubjectsController : CrudController<Subject>
    {
        protected override int PageSize => 10;
        protected override string Title => "Department Subjects (Assign Teachers)";
        protected override string SearchPlaceholder => "Search department subjects by code, name, or teacher...";
        protected override bool CanCreate => true; protected override bool CanEdit => true; protected override bool CanDelete => false;
        protected override string[]? ListProps => new[] { "Code", "Name", "CreditHours", "CourseId", "SemesterId", "TeacherId" };
        protected override List<RowAction> RowActions => new()
        {
            new("Timetable", "Index", "bi-clock", "btn-outline-primary", Controller: "Timetables", IdParam: "SubjectId")
        };
        protected override async Task<IQueryable<Subject>> ScopeAsync(IQueryable<Subject> q) { var d = await HodScope.DeptId(HttpContext); return q.Where(a => a.Course!.DepartmentId == d); }
        protected override async Task<List<SelectListItem>> FilterOptionsAsync(string name, Type principal)
        {
            var d = await HodScope.DeptId(HttpContext);
            if (name == "TeacherId")
            {
                var deptTeacherIds = await TeacherDepartmentHelper.GetTeacherIdsForDepartmentAsync(Db, d);
                return await Db.Teachers.AsNoTracking().Include(t => t.Department)
                    .Where(t => deptTeacherIds.Contains(t.Id) && t.Status == PersonStatus.Active)
                    .OrderBy(t => t.FullName)
                    .Select(t => new SelectListItem(t.Department != null ? $"{t.FullName} ({t.Department.Code})" : t.FullName, t.Id.ToString()))
                    .ToListAsync();
            }
            if (name == "CourseId")
                return await Db.Courses.AsNoTracking().Where(c => c.DepartmentId == d)
                    .OrderBy(c => c.Name).Select(c => new SelectListItem($"{c.Code} — {c.Name}", c.Id.ToString())).ToListAsync();
            if (name == "SemesterId")
            {
                var maxSems = await Db.Courses.AsNoTracking().Where(c => c.DepartmentId == d).Select(c => (int?)c.DurationYears).MaxAsync() ?? 4;
                var maxSemNumber = Math.Max(4, maxSems * 2);
                return await Db.Semesters.AsNoTracking().Where(s => s.Number <= maxSemNumber)
                    .OrderBy(s => s.Number).Select(s => new SelectListItem(s.Name, s.Id.ToString())).ToListAsync();
            }
            return await base.FilterOptionsAsync(name, principal);
        }

        protected override Task<List<SelectListItem>> FormOptionsAsync(string name, Type principal)
            => FilterOptionsAsync(name, principal);

        protected override async Task<string?> ValidateAsync(Subject e, bool isNew)
        {
            var d = await HodScope.DeptId(HttpContext);
            var courseOk = await Db.Courses.AsNoTracking().AnyAsync(c => c.Id == e.CourseId && c.DepartmentId == d);
            if (!courseOk)
                return "Selected course does not belong to your department.";

            if (e.TeacherId.HasValue)
            {
                var deptTeacherIds = await TeacherDepartmentHelper.GetTeacherIdsForDepartmentAsync(Db, d);
                if (!deptTeacherIds.Contains(e.TeacherId.Value))
                    return "Selected teacher is not associated with your department.";

                if (!isNew)
                {
                    var conflicts = await TimetableBulk.CheckSubjectTeacherTransferConflictsAsync(Db, e.Id, e.TeacherId.Value);
                    if (conflicts.Count > 0)
                        return "Schedule Conflict Detected — Transfer Cancelled: " + string.Join(" | ", conflicts);
                }
            }
            return await base.ValidateAsync(e, isNew);
        }

        public override async Task<IActionResult> Index(string? q, string? sort, string? dir, int page = 1, string? export = null, bool deleted = false)
        {
            return await base.Index(q, sort, dir, page, export);
        }

        protected override async Task AfterSaveAsync(Subject e, bool isNew)
        {
            if (e.TeacherId.HasValue)
            {
                await TimetableBulk.SynchronizeSubjectTeacherAsync(Db, e.Id, e.TeacherId.Value);
                await TeacherAssignmentNotifier.NotifyAsync(Db, e.TeacherId.Value, e.Id, "HOD");
            }
        }
    }

    [Area("HOD"), Authorize(Roles = Roles.HOD)]
    public class TimetablesController : CrudController<Timetable>
    {
        protected override string Title => "Department Timetable (Teachers & Students)";
        protected override string? MultiSelectEnumField => "Day";
        protected override bool CanCreate => true; protected override bool CanEdit => true; protected override bool CanDelete => true;
        protected override string[]? ListProps => new[] { "Day", "Period", "StartTime", "EndTime", "SubjectId", "TeacherId", "SectionId", "ClassroomId" };
        protected override async Task<IQueryable<Timetable>> ScopeAsync(IQueryable<Timetable> q)
        {
            var d = await HodScope.DeptId(HttpContext);
            return q.Where(t => t.Subject!.Course!.DepartmentId == d);
        }
        public override async Task<IActionResult> Index(string? q, string? sort, string? dir, int page = 1, string? export = null, bool deleted = false)
        {
            var deptId = await HodScope.DeptId(HttpContext);
            var scoped = await ScopeAsync(Db.Timetables);
            int? semesterId = int.TryParse(Request.Query["semesterId"].ToString(), out var semId) ? semId : null;
            int? sectionId = int.TryParse(Request.Query["sectionId"].ToString(), out var sid) ? sid : null;
            var rawTeacherId = Request.Query["teacherId"].ToString();
            if (string.IsNullOrEmpty(rawTeacherId)) rawTeacherId = Request.Query["TeacherId"].ToString();
            int? teacherId = int.TryParse(rawTeacherId, out var tid) ? tid : null;
            int? academicSessionId = int.TryParse(Request.Query["academicSessionId"].ToString(), out var asid) ? asid : null;

            var vm = await TimetableWeek.BuildAsync(scoped, Title, AreaName, ControllerName, canManage: true, showTeacher: true, showSection: true,
                day: Request.Query["day"].ToString(), allowSectionFilter: true, sectionId: sectionId, allowTeacherFilter: true, teacherId: teacherId,
                allowDepartmentFilter: false, allowSemesterFilter: true, semesterId: semesterId,
                allowSessionFilter: true, academicSessionId: academicSessionId);
            vm.DepartmentOptions.Clear();
            var deptSemIds = await Db.Subjects.AsNoTracking()
                .Where(s => s.Course != null && s.Course.DepartmentId == deptId && s.SemesterId != null)
                .Select(s => s.SemesterId!.Value)
                .Distinct()
                .ToListAsync();
            vm.SemesterOptions = await Db.Semesters.AsNoTracking()
                .Where(s => deptSemIds.Count == 0 || deptSemIds.Contains(s.Id))
                .OrderBy(s => s.Number)
                .Select(s => new SelectListItem(s.Name, s.Id.ToString()))
                .ToListAsync();
            await TimetableWeek.ApplySessionAsync(Db, vm, academicSessionId);
            var deptTeacherIds = await TeacherDepartmentHelper.GetTeacherIdsForDepartmentAsync(Db, deptId);
            vm.TeacherOptions = await Db.Teachers.AsNoTracking()
                .Where(t => deptTeacherIds.Contains(t.Id) && t.Status == PersonStatus.Active)
                .OrderBy(t => t.FullName).Select(t => new SelectListItem(t.FullName, t.Id.ToString())).ToListAsync();
            await TimetableWeek.PopulateEditorAsync(Db, vm, deptId);
            return View("~/Views/Shared/Timetable/Week.cshtml", vm);
        }
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkSave([FromForm] List<TimetableBulkRow> rows)
        {
            var scope = await HodScope.DeptId(HttpContext);
            var res = await TimetableBulk.SaveAsync(Db, rows, scope);
            if (res.Ok) TempData["Success"] = $"{res.Saved} department timetable classes saved.";
            return Json(new { ok = res.Ok, saved = res.Saved, errors = res.Errors.Select(e => new { row = e.Row, message = e.Message }) });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> TransferClass(int timetableId, int newTeacherId, bool transferAllSubjectSlots = true, DayOfWeek? day = null, int? period = null, string? startTime = null, string? endTime = null, int? classroomId = null)
        {
            var scope = await HodScope.DeptId(HttpContext);
            TimeOnly? st = TimeOnly.TryParse(startTime, out var sVal) ? sVal : null;
            TimeOnly? et = TimeOnly.TryParse(endTime, out var eVal) ? eVal : null;
            var actorUid = Svc<CurrentPerson>().UserId;
            var (ok, msg) = await TimetableBulk.TransferClassAsync(Db, timetableId, newTeacherId, transferAllSubjectSlots, day, period, st, et, classroomId, scope, "HOD", actorUid);
            if (ok)
            {
                await Audit.LogAsync("TransferClass", "Timetable", msg);
                TempData["Success"] = msg;
            }
            return Json(new { ok, message = msg });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AddClass(int departmentId, int subjectId, int teacherId, int? sectionId, int? classroomId, DayOfWeek day, int period, TimeOnly startTime, TimeOnly endTime)
        {
            var scope = await HodScope.DeptId(HttpContext);
            var deptTeacherIds = await TeacherDepartmentHelper.GetTeacherIdsForDepartmentAsync(Db, scope);
            var subject = await Db.Subjects.Include(x => x.Course).FirstOrDefaultAsync(x => x.Id == subjectId && x.Course!.DepartmentId == scope && departmentId == scope);
            var teacher = await Db.Teachers.FirstOrDefaultAsync(x => x.Id == teacherId && deptTeacherIds.Contains(x.Id) && x.Status == PersonStatus.Active);
            var sectionOk = !sectionId.HasValue || await Db.Sections.AnyAsync(x => x.Id == sectionId && x.DepartmentId == scope);
            if (subject == null || teacher == null || !sectionOk) { TempData["Error"] = "Choose a subject, teacher and section from your department."; return RedirectToAction(nameof(Index)); }
            var e = new Timetable { SubjectId = subjectId, TeacherId = teacherId, SectionId = sectionId, ClassroomId = classroomId, Day = day, Period = period, StartTime = startTime, EndTime = endTime };
            var error = await ValidateAsync(e, true);
            if (error != null) TempData["Error"] = error;
            else { Db.Timetables.Add(e); await Db.SaveChangesAsync(); await AfterSaveAsync(e, true); TempData["Success"] = "Department timetable class added."; }
            return RedirectToAction(nameof(Index), new { day });
        }

        protected override async Task<string?> ValidateAsync(Timetable e, bool isNew)
        {
            if (e.EndTime <= e.StartTime) return "End time must be after start time.";
            var clash = Db.Timetables
                .Include(t => t.Subject)
                .Include(t => t.Teacher)
                .Include(t => t.Classroom)
                .Include(t => t.Section)
                .Where(t => t.Id != e.Id
                    && t.Day == e.Day
                    && (t.Period == e.Period || (t.StartTime < e.EndTime && e.StartTime < t.EndTime))
                    && t.Subject != null
                    && (t.Subject.TeacherId == null || t.Subject.TeacherId == t.TeacherId)
                    && t.SubjectId != e.SubjectId);
            var teacherClash = await clash.FirstOrDefaultAsync(t => t.TeacherId == e.TeacherId);
            if (teacherClash != null)
                return $"Schedule Conflict: {teacherClash.Teacher?.FullName ?? "Selected teacher"} already has an active class on {teacherClash.Day} at {teacherClash.StartTime:HH:mm}–{teacherClash.EndTime:HH:mm} (Period {teacherClash.Period}) for {teacherClash.Subject?.Code} — {teacherClash.Subject?.Name}.";
            if (e.ClassroomId != null)
            {
                var roomClash = await clash.FirstOrDefaultAsync(t => t.ClassroomId == e.ClassroomId);
                if (roomClash != null)
                    return $"Classroom Conflict: {roomClash.Classroom?.Name ?? "Selected room"} is already booked on {roomClash.Day} at {roomClash.StartTime:HH:mm}–{roomClash.EndTime:HH:mm} (Period {roomClash.Period}) for {roomClash.Subject?.Code} — {roomClash.Subject?.Name}.";
            }
            if (e.SectionId != null)
            {
                var secClash = await clash.FirstOrDefaultAsync(t => t.SectionId == e.SectionId);
                if (secClash != null)
                    return $"Section Conflict: Section {secClash.Section?.Name} already has a class on {secClash.Day} at {secClash.StartTime:HH:mm}–{secClash.EndTime:HH:mm} (Period {secClash.Period}) for {secClash.Subject?.Code} — {secClash.Subject?.Name}.";
            }
            return null;
        }
        protected override async Task AfterSaveBatchAsync(List<Timetable> saved, bool isNew)
        {
            foreach (var g in saved.GroupBy(x => x.SubjectId))
            {
                var last = g.Last();
                await TimetableBulk.SynchronizeTimetableSaveAsync(Db, g.Key, last.TeacherId, g.Select(x => x.Id).ToList());
            }
            foreach (var pair in saved.Select(x => (x.TeacherId, x.SubjectId)).Distinct())
                await TeacherAssignmentNotifier.NotifyAsync(Db, pair.TeacherId, pair.SubjectId, "HOD");

            if (isNew)
            {
                foreach (var g in saved.GroupBy(x => x.SubjectId))
                {
                    var sub = await Db.Subjects.AsNoTracking().FirstOrDefaultAsync(s => s.Id == g.Key);
                    if (sub == null) continue;
                    var daysText = string.Join(", ", g.Select(x => x.Day.ToString()[..3]).Distinct());
                    var first = g.First();
                    var room = first.ClassroomId == null ? null : await Db.Classrooms.AsNoTracking().FirstOrDefaultAsync(c => c.Id == first.ClassroomId);
                    var studentUserIds = await Db.Students
                        .Where(s => s.CourseId == sub.CourseId && (sub.SemesterId == null || s.SemesterId == sub.SemesterId) && s.UserId != null)
                        .Select(s => s.UserId!).ToListAsync();
                    foreach (var suid in studentUserIds)
                    {
                        Db.Notifications.Add(new Notification
                        {
                            UserId = suid,
                            Category = "Timetable",
                            Title = $"Timetable Updated: {sub.Code} ({daysText})",
                            Message = $"{daysText} · Period {first.Period} ({first.StartTime:HH:mm}-{first.EndTime:HH:mm}) · {sub.Name}" + (room != null ? $" · Room: {room.Name}" : ""),
                            Url = "/Student/Timetables"
                        });
                    }
                }
                await Db.SaveChangesAsync();
            }
        }
        protected override Task AfterSaveAsync(Timetable e, bool isNew) => AfterSaveBatchAsync(new List<Timetable> { e }, isNew);
    }

    [Area("HOD"), Authorize(Roles = Roles.HOD)]
    public class NoticesController : CollegeMS.AdminArea.ScopedNoticesBase
    {
        protected override async Task OnCreatedDefaults(Notice e)
        {
            e.Audience = Audience.Students;
            var deptId = await HodScope.DeptId(HttpContext);
            if (deptId > 0) e.DepartmentId = deptId;
        }
        protected override async Task<List<SelectListItem>> FormOptionsAsync(string name, Type principal)
        {
            if (name == "DepartmentId")
            {
                var deptId = await HodScope.DeptId(HttpContext);
                return await Db.Departments.AsNoTracking()
                    .Where(d => d.Id == deptId)
                    .Select(d => new SelectListItem(d.Name, d.Id.ToString()))
                    .ToListAsync();
            }
            return await base.FormOptionsAsync(name, principal);
        }
        protected override async Task<List<SelectListItem>> FilterOptionsAsync(string name, Type principal)
        {
            if (name == "DepartmentId")
            {
                var deptId = await HodScope.DeptId(HttpContext);
                return await Db.Departments.AsNoTracking()
                    .Where(d => d.Id == deptId)
                    .Select(d => new SelectListItem(d.Name, d.Id.ToString()))
                    .ToListAsync();
            }
            return await base.FilterOptionsAsync(name, principal);
        }
        protected override async Task<string?> ValidateAsync(Notice e, bool isNew)
        {
            var deptId = await HodScope.DeptId(HttpContext);
            if (deptId <= 0)
                return "Unable to determine your department for this notice.";
            e.DepartmentId = deptId;
            return null;
        }
        protected override async Task BeforeSaveAsync(Notice e, bool isNew)
        {
            var deptId = await HodScope.DeptId(HttpContext);
            if (deptId > 0) e.DepartmentId = deptId;
            await base.BeforeSaveAsync(e, isNew);
        }
        protected override async Task<IQueryable<Notice>> ScopeAsync(IQueryable<Notice> q)
        {
            var uid = CurrentUserId;
            var deptId = await HodScope.DeptId(HttpContext);
            return q.Where(n => n.CreatedByUserId == uid
                || ((n.Audience == Audience.Everyone || n.Audience == Audience.HOD || n.Audience == Audience.Teachers || n.Audience == Audience.TeachersAndHOD)
                    && (n.DepartmentId == null || n.DepartmentId == deptId)));
        }
    }

    [Area("HOD"), Authorize(Roles = Roles.HOD)]
    public class UsersController : Controller
    {
        public IActionResult Index() => RedirectToAction("Index", "Teachers", new { area = "HOD" });
    }

    [Area("HOD"), Authorize(Roles = Roles.HOD)]
    public class ComplaintsController : ComplaintsBase { }
}

// ===================================================================
//  HOD EXAMINATION SCHEDULING
// ===================================================================
namespace CollegeMS.HodArea
{
    [Area("HOD"), Authorize(Roles = Roles.HOD)]
    public class ExamSchedulesController : Controller
    {
        private readonly ExamCalendarService _calendar;
        private readonly ExamPlannerService _planner;
        public ExamSchedulesController(ExamCalendarService calendar, ExamPlannerService planner) { _calendar = calendar; _planner = planner; }
        public async Task<IActionResult> Index(int? examinationId)
        {
            var deptId = await HodScope.DeptId(HttpContext);
            return View("~/Views/Shared/Examinations/Calendar.cshtml", await _calendar.BuildAsync("HOD", "ExamSchedules", examinationId, deptId, isHod: true));
        }
        /// <summary>Saves the whole exam-schedule grid (every subject) in one go as a draft.</summary>
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkAddPapers(int examinationId, [FromForm] List<ExamBulkRow> rows)
        {
            var deptId = await HodScope.DeptId(HttpContext);
            var (saved, errors, _) = await _planner.AddBulkAsync(examinationId, rows, deptId, Roles.HOD);
            if (errors.Count == 0) TempData["Success"] = $"{saved} exam paper(s) saved as draft (not announced yet). Click 'Announce & Send Notifications' when ready.";
            return Json(new { ok = errors.Count == 0, saved, departmentId = deptId, errors = errors.Select(e => new { row = e.Row, message = e.Message }) });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AddPaper(int examinationId, int subjectId, DateOnly date, TimeOnly startTime, TimeOnly endTime, int? classroomId, int? invigilatorTeacherId)
        {
            var deptId = await HodScope.DeptId(HttpContext);
            var error = !classroomId.HasValue || !invigilatorTeacherId.HasValue ? "A classroom and an invigilator are required." : await _planner.AddManualAsync(examinationId, subjectId, date, startTime, endTime, classroomId.Value, invigilatorTeacherId.Value, deptId, Roles.HOD);
            TempData[error == null ? "Success" : "Error"] = error ?? "Department exam paper saved to schedule as draft (not announced yet).";
            return RedirectToAction(nameof(Index), new { examinationId });
        }
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> EditPaper(int scheduleId, int examinationId, DateOnly date, TimeOnly startTime, TimeOnly endTime, int? classroomId, int? invigilatorTeacherId)
        {
            var deptId = await HodScope.DeptId(HttpContext);
            var error = !classroomId.HasValue || !invigilatorTeacherId.HasValue ? "A classroom and an invigilator are required." : await _planner.UpdateManualAsync(scheduleId, date, startTime, endTime, classroomId.Value, invigilatorTeacherId.Value, deptId);
            TempData[error == null ? "Success" : "Error"] = error ?? "Department exam paper updated successfully.";
            return RedirectToAction(nameof(Index), new { examinationId });
        }
        /// <summary>Deletes all selected exam papers together.</summary>
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkDeletePapers(int? examinationId, int[] ids)
        {
            var deptId = await HodScope.DeptId(HttpContext);
            var (n, errors) = await _planner.DeleteBulkAsync(ids, deptId);
            TempData[ids == null || ids.Length == 0 ? "Error" : "Success"] = ids == null || ids.Length == 0 ? "Select at least one paper first (Ctrl+click on papers)." : $"{n} exam paper(s) removed from the schedule.";
            if (errors.Count > 0) TempData["Error"] = string.Join(" ", errors.Distinct());
            return RedirectToAction(nameof(Index), new { examinationId });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> DeletePaper(int scheduleId, int examinationId)
        {
            var deptId = await HodScope.DeptId(HttpContext);
            var error = await _planner.DeleteManualAsync(scheduleId, deptId);
            TempData[error == null ? "Success" : "Error"] = error ?? "Exam paper removed from schedule.";
            return RedirectToAction(nameof(Index), new { examinationId });
        }
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AnnounceSchedule(int examinationId)
        {
            var deptId = await HodScope.DeptId(HttpContext);
            var error = await _planner.AnnounceScheduleAsync(examinationId, deptId, Roles.HOD);
            TempData[error == null ? "Success" : "Error"] = error ?? "Department exam schedule announced and notifications sent to students, teachers, HOD, and admin.";
            return RedirectToAction(nameof(Index), new { examinationId });
        }
    }

    [Area("HOD"), Authorize(Roles = Roles.HOD)]
    public class ExaminationsController : CrudController<Examination>
    {
        protected override string Title => "Department Examinations";
        protected override bool CanCreate => false;
        protected override bool CanEdit => false;
        protected override bool CanDelete => false;
        protected override string[]? ListProps => new[] { "Name", "Type", "AcademicSessionId", "SemesterId", "StartDate", "EndDate", "IsPublished" };
        protected override string[]? ExcludeFilters => new[] { "DepartmentId", "CourseId" };
        protected override List<RowAction> RowActions => new()
        {
            new("Exam Schedule & Auto Generator", "Details", "bi-magic", "btn-warning"),
            new("Enter marks", "Marks", "bi-pencil-square", "btn-outline-primary", false, null, null, null, null, "examinationId")
        };
        protected override async Task<List<SelectListItem>> FilterOptionsAsync(string name, Type principal)
        {
            if (name == "SemesterId")
            {
                return await Db.Semesters.AsNoTracking()
                    .Include(s => s.AcademicSession)
                    .OrderBy(s => s.Number)
                    .Select(s => new SelectListItem(s.AcademicSession != null ? $"Semester {s.Number} ({s.AcademicSession.Name})" : $"Semester {s.Number}", s.Id.ToString()))
                    .ToListAsync();
            }
            if (name == "AcademicSessionId")
            {
                return await Db.AcademicSessions.AsNoTracking().OrderByDescending(s => s.StartDate).Select(s => new SelectListItem(s.Name, s.Id.ToString())).ToListAsync();
            }
            return await base.FilterOptionsAsync(name, principal);
        }
        protected override async Task<IQueryable<Examination>> ScopeAsync(IQueryable<Examination> q)
        {
            var deptId = await HodScope.DeptId(HttpContext);
            return q.Where(e => (e.DepartmentId == null || e.DepartmentId == deptId) && (e.CourseId == null || e.Course!.DepartmentId == deptId));
        }
        private async Task<int?> ScopeIdAsync() => await HodScope.DeptId(HttpContext);

        [NonAction]
        public override Task<IActionResult> Details(int id) => base.Details(id);

        public async Task<IActionResult> Details(int id, int? courseId, int? semesterId, string? q, int? sessionId = null)
        {
            var deptId = await ScopeIdAsync();
            var exam = await Db.Examinations.Include(e => e.Course).FirstOrDefaultAsync(e => e.Id == id && (e.DepartmentId == null || e.DepartmentId == deptId) && (e.CourseId == null || e.Course!.DepartmentId == deptId));
            if (exam == null) return NotFound();
            var vm = await Svc<ExamPlannerService>().BuildDashboardAsync(id, new ExamPlannerFilters { DepartmentId = deptId, CourseId = courseId, SemesterId = semesterId, SessionId = sessionId, Search = q }, isHod: true);
            if (vm == null) return NotFound();
            vm.Area = "HOD"; vm.Controller = "Examinations";
            return View("~/Views/Shared/Examinations/Details.cshtml", vm);
        }

        [HttpGet]
        public async Task<IActionResult> AutoScheduleWizard(int id)
        {
            try
            {
                var deptId = await ScopeIdAsync();
                var init = await Svc<ExamPlannerService>().GetWizardInitAsync(id, deptId, isHod: true, area: "HOD", controller: "Examinations");
                return Json(new { ok = true, data = init });
            }
            catch (Exception ex)
            {
                return Json(new { ok = false, message = ex.Message });
            }
        }

        [HttpPost, IgnoreAntiforgeryToken]
        public async Task<IActionResult> PreviewAutoSchedule([FromBody] AutoExamGenerateRequest req)
        {
            try
            {
                var deptId = await ScopeIdAsync();
                var result = await Svc<ExamPlannerService>().GenerateAutoSchedulePreviewAsync(req, departmentScopeId: deptId, actorRole: Roles.HOD);
                return Json(new { ok = true, data = result });
            }
            catch (Exception ex)
            {
                return Json(new { ok = false, message = ex.Message });
            }
        }

        [HttpPost, IgnoreAntiforgeryToken]
        public async Task<IActionResult> SaveAutoSchedule([FromBody] AutoExamSaveRequest req)
        {
            try
            {
                var deptId = await ScopeIdAsync();
                var (success, msg, saved) = await Svc<ExamPlannerService>().SaveAutoScheduleAsync(req, departmentScopeId: deptId, actorRole: Roles.HOD);
                if (success)
                {
                    await Audit.LogAsync("GenerateExamSchedule", "Examination", $"HOD generated {saved} paper(s) for Dept {deptId} (Published: {req.PublishNow})");
                }
                return Json(new { ok = success, message = msg, saved });
            }
            catch (Exception ex)
            {
                return Json(new { ok = false, message = ex.Message });
            }
        }

        /// <summary>Saves the whole exam-schedule grid (every subject) in one go as a draft.</summary>
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkAddPapers(int examinationId, [FromForm] List<ExamBulkRow> rows)
        {
            var deptId = await ScopeIdAsync();
            var (saved, errors, _) = await Svc<ExamPlannerService>().AddBulkAsync(examinationId, rows, deptId, Roles.HOD);
            if (errors.Count == 0) TempData["Success"] = $"{saved} exam paper(s) saved as draft (not announced yet). Click 'Announce & Send Notifications' when ready.";
            return Json(new { ok = errors.Count == 0, saved, departmentId = deptId, errors = errors.Select(e => new { row = e.Row, message = e.Message }) });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AddPaper(int id, int subjectId, DateOnly date, TimeOnly startTime, TimeOnly endTime, int? classroomId, int? invigilatorTeacherId)
        {
            var deptId = await ScopeIdAsync();
            var error = !classroomId.HasValue || !invigilatorTeacherId.HasValue ? "A classroom and an invigilator are required." :
                await Svc<ExamPlannerService>().AddManualAsync(id, subjectId, date, startTime, endTime, classroomId.Value, invigilatorTeacherId.Value, deptId, Roles.HOD);
            TempData[error == null ? "Success" : "Error"] = error ?? "Paper saved to department examination timetable as draft (not announced yet).";
            return RedirectToAction(nameof(Details), new { id });
        }
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> EditPaper(int scheduleId, int id, DateOnly date, TimeOnly startTime, TimeOnly endTime, int? classroomId, int? invigilatorTeacherId)
        {
            var deptId = await ScopeIdAsync();
            var error = !classroomId.HasValue || !invigilatorTeacherId.HasValue ? "A classroom and an invigilator are required." :
                await Svc<ExamPlannerService>().UpdateManualAsync(scheduleId, date, startTime, endTime, classroomId.Value, invigilatorTeacherId.Value, deptId);
            TempData[error == null ? "Success" : "Error"] = error ?? "Paper updated successfully.";
            return RedirectToAction(nameof(Details), new { id });
        }
        /// <summary>Deletes all selected exam papers together.</summary>
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkDeletePapers(int examinationId, int[] ids)
        {
            var deptId = await ScopeIdAsync();
            var (n, errors) = await Svc<ExamPlannerService>().DeleteBulkAsync(ids, deptId);
            TempData[ids == null || ids.Length == 0 ? "Error" : "Success"] = ids == null || ids.Length == 0 ? "Select at least one paper first (Ctrl+click on papers)." : $"{n} exam paper(s) removed from the schedule.";
            if (errors.Count > 0) TempData["Error"] = string.Join(" ", errors.Distinct());
            return RedirectToAction(nameof(Details), new { id = examinationId });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> DeletePaper(int scheduleId, int id)
        {
            var deptId = await ScopeIdAsync();
            var error = await Svc<ExamPlannerService>().DeleteManualAsync(scheduleId, deptId);
            TempData[error == null ? "Success" : "Error"] = error ?? "Paper removed from schedule.";
            return RedirectToAction(nameof(Details), new { id });
        }
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AnnounceSchedule(int id)
        {
            var deptId = await ScopeIdAsync();
            var error = await Svc<ExamPlannerService>().AnnounceScheduleAsync(id, deptId, Roles.HOD);
            TempData[error == null ? "Success" : "Error"] = error ?? "Exam schedule announced and notifications sent to students, teachers, HOD, and admin.";
            return RedirectToAction(nameof(Details), new { id });
        }

        public async Task<IActionResult> Marks(int? examinationId, int? subjectId, int? semesterId = null, string? q = null)
        {
            var deptId = await ScopeIdAsync();
            var deptSubjectIds = await Db.Subjects.AsNoTracking().Where(s => s.Course!.DepartmentId == deptId).Select(s => s.Id).ToListAsync();
            if (subjectId.HasValue && !deptSubjectIds.Contains(subjectId.Value)) return Forbid();
            var vm = await Svc<ExamService>().SheetAsync(examinationId, subjectId, deptSubjectIds, deptId, semesterId, q, deptId.HasValue ? new[] { deptId.Value } : null);
            vm.Area = "HOD"; vm.Controller = "Examinations";
            return View("~/Views/Shared/Marks/Sheet.cshtml", vm);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveMarks(
            int examinationId,
            int subjectId,
            decimal totalMarks = 100,
            Dictionary<int, decimal?>? obtained = null,
            Dictionary<int, decimal?>? presentation = null,
            Dictionary<int, decimal?>? quiz = null,
            Dictionary<int, decimal?>? assignment = null,
            Dictionary<int, decimal?>? midterm = null,
            Dictionary<int, decimal?>? finalTerm = null)
        {
            var deptId = await ScopeIdAsync();
            var deptSubjectIds = await Db.Subjects.AsNoTracking().Where(s => s.Course!.DepartmentId == deptId).Select(s => s.Id).ToListAsync();
            if (!deptSubjectIds.Contains(subjectId)) return Forbid();
            var err = await Svc<ExamService>().SaveMarksAsync(examinationId, subjectId, totalMarks, obtained, presentation, quiz, assignment, midterm, finalTerm);
            if (err != null) TempData["Error"] = err;
            else { TempData["Success"] = "Marks saved (Internal 20: Presentation 10 + Quiz 5 + Assignment 5 | Mid Term 20 | Final Term 60 = Total 100)."; await Audit.LogAsync("EnterMarks", "Mark", $"Exam {examinationId}, subject {subjectId}"); }
            return RedirectToAction(nameof(Marks), new { examinationId, subjectId });
        }
    }
}

// ===================================================================
//  ACCOUNTANT AREA
// ===================================================================
namespace CollegeMS.AccountantArea
{
    public class AccountantDashVm
    {
        public decimal TotalBilled { get; set; }
        public decimal TotalDiscount { get; set; }
        public decimal TotalCollected { get; set; }
        public decimal TotalPending { get; set; }
        public int PaidInvoices { get; set; }
        public int PendingInvoices { get; set; }
        public int ActiveScholarships { get; set; }
        public int TotalStudents { get; set; }
        public List<Payment> RecentPayments { get; set; } = new();
        public List<StudentFee> PendingDues { get; set; } = new();
        public List<FeeStructure> FeeStructures { get; set; } = new();
    }

    [Area("Accountant"), Authorize(Roles = Roles.Accountant)]
    public class DashboardController : Controller
    {
        private readonly AppDbContext _db;
        public DashboardController(AppDbContext db) { _db = db; }

        public async Task<IActionResult> Index()
        {
            var fees = await _db.StudentFees.AsNoTracking().Include(f => f.Student).Include(f => f.Admission).Include(f => f.FeeStructure).Include(f => f.Payments).OrderByDescending(f => f.Id).ToListAsync();
            var payments = await _db.Payments.AsNoTracking().Include(p => p.StudentFee!).ThenInclude(f => f.Student).Include(p => p.StudentFee!).ThenInclude(f => f.Admission).Include(p => p.StudentFee!).ThenInclude(f => f.FeeStructure).OrderByDescending(p => p.PaidOn).ThenByDescending(p => p.Id).Take(10).ToListAsync();
            var vm = new AccountantDashVm
            {
                TotalBilled = fees.Sum(f => f.NetAmount),
                TotalDiscount = fees.Sum(f => f.Discount),
                TotalCollected = fees.Sum(f => f.PaidAmount),
                TotalPending = fees.Sum(f => f.Balance),
                PaidInvoices = fees.Count(f => f.Status == FeeStatus.Paid),
                PendingInvoices = fees.Count(f => f.Status != FeeStatus.Paid),
                ActiveScholarships = await _db.Scholarships.CountAsync(s => s.IsActive),
                TotalStudents = await _db.Students.CountAsync(s => s.Status == PersonStatus.Active),
                RecentPayments = payments,
                PendingDues = fees.Where(f => f.Status != FeeStatus.Paid).OrderBy(f => f.DueDate).Take(12).ToList(),
                FeeStructures = await _db.FeeStructures.AsNoTracking().Include(f => f.Course).OrderBy(f => f.Name).ToListAsync()
            };
            return View("~/Areas/Accountant/Views/Dashboard/Index.cshtml", vm);
        }
    }

    [Area("Accountant"), Authorize(Roles = Roles.Accountant)] public class ReportsController : ReportsBase { protected override string[] AllowedKeys => new[] { "fees", "outstanding" }; }
    [Area("Accountant"), Authorize(Roles = Roles.Accountant)] public class FeeStructuresController : FeeStructuresBase { }
    [Area("Accountant"), Authorize(Roles = Roles.Accountant)] public class ScholarshipsController : ScholarshipsBase { }
    [Area("Accountant"), Authorize(Roles = Roles.Accountant)] public class StudentFeesController : StudentFeesBase { }
    [Area("Accountant"), Authorize(Roles = Roles.Accountant)] public class PaymentsController : PaymentsBase { }

    [Area("Accountant"), Authorize(Roles = Roles.Accountant)]
    public class StudentsController : CrudController<Student>
    {
        protected override string Title => "Students (Fee Lookup & Challans)";
        protected override bool CanCreate => false; protected override bool CanEdit => false; protected override bool CanDelete => false;
        protected override string DefaultSort => "RollNo";
        protected override string[]? ListProps => new[] { "RollNo", "RegistrationNo", "FullName", "FatherName", "DepartmentId", "CourseId", "Status" };
        protected override List<RowAction> RowActions => new()
        {
            new("Fee Invoices", "Index", "bi-receipt", "btn-outline-primary", Controller: "StudentFees", IdParam: "StudentId"),
            new("Assign Fee", "Create", "bi-plus-circle", "btn-success", Controller: "StudentFees", IdParam: "StudentId")
        };
    }

    [Area("Accountant"), Authorize(Roles = Roles.Accountant)]
    public class NoticesController : CrudController<Notice>
    {
        protected override string Title => "Notices & Announcements";
        protected override bool CanCreate => false; protected override bool CanEdit => false; protected override bool CanDelete => false;
        protected override string[]? ListProps => new[] { "Title", "Audience", "CreatedByName", "PublishedOn", "ExpiresOn" };
        protected override Task<IQueryable<Notice>> ScopeAsync(IQueryable<Notice> q) =>
            Task.FromResult(q.Where(n => n.IsPublished && (n.Audience == Audience.Everyone || n.Audience == Audience.Staff)));
    }

    [Area("Accountant"), Authorize(Roles = Roles.Accountant)]
    public class ComplaintsController : ComplaintsBase { }
}

// ===================================================================
//  STUDENT AREA
// ===================================================================
namespace CollegeMS.StudentArea
{
    public class StudentDashVm
    {
        public Models.Student? Student { get; set; }
        public string? ApplicationNo { get; set; }
        public int? SelectedSemesterId { get; set; }
        public Semester? SelectedSemester { get; set; }
        public List<Semester> Semesters { get; set; } = new();
        public List<Subject> SemesterSubjects { get; set; } = new();
        public List<(string Subject, int Present, int Total)> Attendance { get; set; } = new();
        public decimal Outstanding { get; set; }
        public List<Result> Results { get; set; } = new();
        public Result? SelectedSemesterResult { get; set; }
        public decimal OverallCgpa { get; set; }
        public int CompletedSemestersCount { get; set; }
        public List<Notice> Notices { get; set; } = new();
        public List<Timetable> Today { get; set; } = new();
        public HashSet<int> CancelledTeacherIds { get; set; } = new();
        public List<ExamSchedule> UpcomingExams { get; set; } = new();
        public StudentPromotionHistory? LatestPromotion { get; set; }
    }

    [Area("Student"), Authorize(Roles = Roles.Student)]
    public class DashboardController : Controller
    {
        private readonly AppDbContext _db; private readonly CurrentPerson _me; private readonly NoticeAudienceService _noticeAudience;
        public DashboardController(AppDbContext db, CurrentPerson me, NoticeAudienceService noticeAudience) { _db = db; _me = me; _noticeAudience = noticeAudience; }
        public async Task<IActionResult> Index(int? semesterId = null)
        {
            var s = await _me.StudentAsync();
            var semesters = await _db.Semesters.AsNoTracking().OrderBy(x => x.Number).ToListAsync();
            var activeSemId = semesterId ?? s?.SemesterId;
            var vm = new StudentDashVm
            {
                Student = s,
                SelectedSemesterId = activeSemId,
                SelectedSemester = semesters.FirstOrDefault(x => x.Id == activeSemId),
                Semesters = semesters
            };
            if (s != null)
            {
                vm.LatestPromotion = await _db.StudentPromotionHistories.AsNoTracking()
                    .Include(h => h.ToSemester)
                    .Include(h => h.FromSemester)
                    .Where(h => h.StudentId == s.Id)
                    .OrderByDescending(h => h.ApprovedAt)
                    .FirstOrDefaultAsync();

                vm.ApplicationNo = !string.IsNullOrWhiteSpace(s.AdmissionRefNo)
                    ? s.AdmissionRefNo
                    : await _db.Admissions.AsNoTracking()
                        .Where(a => a.StudentId == s.Id || (s.RegistrationNo != null && a.RegistrationNo == s.RegistrationNo))
                        .Select(a => a.ApplicationNo)
                        .FirstOrDefaultAsync();

                var attQ = _db.Attendances.AsNoTracking().Where(a => a.StudentId == s.Id);
                if (activeSemId.HasValue)
                    attQ = attQ.Where(a => a.Subject!.SemesterId == activeSemId.Value);
                var rows = await attQ.GroupBy(a => a.Subject!.Name)
                    .Select(g => new { g.Key, P = g.Count(a => a.Status == AttendanceStatus.Present), T = g.Count() }).ToListAsync();
                vm.Attendance = rows.Select(r => (r.Key, r.P, r.T)).ToList();

                // Active fees whose FeeStructure is not soft-deleted
                var fees = await _db.StudentFees.AsNoTracking()
                    .Include(f => f.FeeStructure)
                    .Include(f => f.Payments)
                    .Where(f => f.StudentId == s.Id && f.FeeStructure != null && !f.FeeStructure.IsDeleted)
                    .ToListAsync();
                vm.Outstanding = fees.Sum(f => f.Balance);

                var todayDate = DateOnly.FromDateTime(DateTime.Today);
                var allResults = await _db.Results.AsNoTracking()
                    .Include(r => r.Examination!).ThenInclude(e => e.Semester)
                    .Where(r => r.StudentId == s.Id && r.IsPublished && r.Examination != null && r.Examination.IsPublished && r.Examination.StartDate <= todayDate)
                    .OrderBy(r => r.Examination!.Semester!.Number)
                    .ThenBy(r => r.Id)
                    .ToListAsync();
                vm.Results = allResults;
                vm.CompletedSemestersCount = allResults.Select(r => r.Examination?.SemesterId).Where(id => id != null).Distinct().Count();
                vm.OverallCgpa = allResults.LastOrDefault(r => r.Cgpa > 0)?.Cgpa
                                 ?? (allResults.Count > 0 ? Math.Round(allResults.Average(r => r.Gpa), 2) : 0m);
                vm.SelectedSemesterResult = activeSemId.HasValue
                    ? allResults.LastOrDefault(r => r.Examination?.SemesterId == activeSemId.Value)
                    : allResults.LastOrDefault();

                var subQ = _db.Subjects.AsNoTracking()
                    .Include(sub => sub.Teacher)
                    .Include(sub => sub.Semester)
                    .Where(sub => sub.CourseId == s.CourseId);
                if (activeSemId.HasValue)
                {
                    subQ = subQ.Where(sub => sub.SemesterId == activeSemId.Value);
                    var markedSubIds = await _db.Marks.AsNoTracking()
                        .Where(m => m.StudentId == s.Id && m.Subject!.SemesterId == activeSemId.Value)
                        .Select(m => m.SubjectId)
                        .Distinct()
                        .ToListAsync();
                    if (markedSubIds.Count > 0)
                        subQ = subQ.Where(sub => markedSubIds.Contains(sub.Id));
                    else if (await _db.Subjects.AsNoTracking().AnyAsync(sub => sub.CourseId == s.CourseId && sub.SemesterId == activeSemId.Value && sub.TeacherId != null))
                        subQ = subQ.Where(sub => sub.TeacherId != null);
                }
                vm.SemesterSubjects = await subQ.OrderBy(sub => sub.Code).ToListAsync();

                var todayDay = DateTime.Today.DayOfWeek;
                var targetSem = activeSemId ?? s.SemesterId;
                vm.Today = await _db.Timetables.AsNoTracking().Include(t => t.Subject).Include(t => t.Teacher).Include(t => t.Classroom)
                    .Where(t => t.Subject!.CourseId == s.CourseId && (t.SectionId == null || s.SectionId == null || t.SectionId == s.SectionId) && (targetSem == null || t.Subject!.SemesterId == null || t.Subject!.SemesterId == targetSem) && t.Day == todayDay)
                    .OrderBy(t => t.StartTime).ThenBy(t => t.Period).ToListAsync();

                var todayTeacherIds = vm.Today.Select(x => x.TeacherId).Distinct().ToList();
                vm.CancelledTeacherIds = (await _db.TeacherAbsences.AsNoTracking().Where(a => a.Date == todayDate && todayTeacherIds.Contains(a.TeacherId)).Select(a => a.TeacherId).ToListAsync()).ToHashSet();
                var currentSem = s.SemesterId;
                var enrolledSubIds = await _db.Enrollments.AsNoTracking()
                    .Where(en => en.StudentId == s.Id && (currentSem == null || en.Subject.SemesterId == currentSem))
                    .Select(en => en.SubjectId)
                    .ToListAsync();
                var examQ = _db.ExamSchedules.AsNoTracking()
                    .Include(e => e.Examination)
                    .Include(e => e.Subject)
                    .Include(e => e.Classroom)
                    .Include(e => e.Invigilator)
                    .Where(e => e.IsAnnounced && e.Examination != null && e.Date >= todayDate
                        && (currentSem == null || e.Subject!.SemesterId == currentSem));

                if (enrolledSubIds.Any())
                {
                    examQ = examQ.Where(e => enrolledSubIds.Contains(e.SubjectId));
                }
                else
                {
                    examQ = examQ.Where(e => e.Subject!.CourseId == s.CourseId);
                }

                vm.UpcomingExams = await examQ
                    .OrderBy(e => e.Date).ThenBy(e => e.StartTime)
                    .Take(6)
                    .ToListAsync();
            }
            var today = DateOnly.FromDateTime(DateTime.Today);
            var candidateNotices = await _db.Notices.AsNoTracking().Where(n => n.IsPublished && (n.Audience == Audience.Everyone || n.Audience == Audience.Students) && (n.ExpiresOn == null || n.ExpiresOn >= today)).OrderByDescending(n => n.PublishedOn).Take(30).ToListAsync();
            vm.Notices = s == null ? candidateNotices.Where(n => n.Audience == Audience.Everyone).Take(5).ToList() : (await _noticeAudience.VisibleForStudentAsync(candidateNotices, s)).Take(5).ToList();
            return View(vm);
        }
    }

    internal static class Me { public static async Task<int> Id(HttpContext c) => (await c.RequestServices.GetRequiredService<CurrentPerson>().StudentAsync())?.Id ?? -1; }

    [Area("Student"), Authorize(Roles = Roles.Student)]
    public class ProfileController : CrudController<Models.Student>
    {
        protected override string Title => "My Profile";
        protected override bool CanCreate => false; protected override bool CanEdit => false; protected override bool CanDelete => false;
        protected override async Task<IQueryable<Models.Student>> ScopeAsync(IQueryable<Models.Student> q) { var id = await Me.Id(HttpContext); return q.Where(s => s.Id == id); }
        public override async Task<IActionResult> Index(string? q, string? sort, string? dir, int page = 1, string? export = null, bool deleted = false)
        {
            var id = await Me.Id(HttpContext);
            if (id <= 0)
            {
                TempData["Error"] = "Student profile could not be loaded. Please ensure your student account is linked.";
                return RedirectToAction("Index", "Dashboard");
            }
            return RedirectToAction(nameof(Details), new { id });
        }
    }

    [Area("Student"), Authorize(Roles = Roles.Student)]
    public class AttendanceController : CrudController<Attendance>
    {
        protected override string Title => "My Attendance";
        protected override bool CanCreate => false; protected override bool CanEdit => false; protected override bool CanDelete => false;
        protected override string[]? ListProps => new[] { "Date", "SubjectId", "Status" };
        protected override string DefaultSort => "Date";
        protected override async Task<IQueryable<Attendance>> ScopeAsync(IQueryable<Attendance> q) { var id = await Me.Id(HttpContext); return q.Where(a => a.StudentId == id); }
    }

    [Area("Student"), Authorize(Roles = Roles.Student)]
    public class MarksController : CrudController<Mark>
    {
        protected override string Title => "My Results & Subject Marks";
        protected override bool CanCreate => false; protected override bool CanEdit => false; protected override bool CanDelete => false;
        protected override string[]? ListProps => new[] { "ExaminationId", "SubjectId", "PresentationMarks", "QuizMarks", "AssignmentMarks", "MidtermMarks", "FinalMarks", "ObtainedMarks", "TotalMarks" };
        protected override async Task<IQueryable<Mark>> ScopeAsync(IQueryable<Mark> q)
        {
            var id = await Me.Id(HttpContext);
            var todayDate = DateOnly.FromDateTime(DateTime.Today);
            return q.Where(m => m.StudentId == id && m.Examination != null && m.Examination.IsPublished && m.Examination.StartDate <= todayDate);
        }

        public override async Task<IActionResult> Index(string? q, string? sort, string? dir, int page = 1, string? export = null, bool deleted = false)
        {
            if (export is "xlsx" or "pdf")
                return await base.Index(q, sort, dir, page, export, false);
            return RedirectToAction("Index", "Results", new
            {
                area = "Student",
                SemesterId = Request.Query["SemesterId"].ToString(),
                SubjectId = Request.Query["SubjectId"].ToString(),
                ExaminationId = Request.Query["ExaminationId"].ToString(),
                q,
                page
            });
        }
    }

    [Area("Student"), Authorize(Roles = Roles.Student)]
    public class ResultsController : CrudController<Result>
    {
        protected override string Title => "My Results & Subject Marks (GPA & CGPA)";
        protected override bool CanCreate => false; protected override bool CanEdit => false; protected override bool CanDelete => false;
        protected override string[]? ListProps => new[] { "ExaminationId", "TotalMarks", "ObtainedMarks", "Percentage", "Gpa", "Cgpa", "Grade", "IsPass" };
        protected override List<RowAction> ToolbarActions => new()
        {
            new("Official Transcript", "Transcript", "bi-file-earmark-medical", "btn-primary")
        };
        protected override async Task<IQueryable<Result>> ScopeAsync(IQueryable<Result> q)
        {
            var id = await Me.Id(HttpContext);
            var todayDate = DateOnly.FromDateTime(DateTime.Today);
            return q.Where(a => a.StudentId == id && a.IsPublished && a.Examination != null && a.Examination.IsPublished && a.Examination.StartDate <= todayDate);
        }

        public override async Task<IActionResult> Index(string? q, string? sort, string? dir, int page = 1, string? export = null, bool deleted = false)
        {
            if (export is "xlsx" or "pdf")
                return await base.Index(q, sort, dir, page, export, false);
            var sid = await Me.Id(HttpContext);
            int? semesterId = int.TryParse(Request.Query["SemesterId"], out var semId) ? semId : null;
            int? subjectId = int.TryParse(Request.Query["SubjectId"], out var subId) ? subId : null;
            int? examinationId = int.TryParse(Request.Query["ExaminationId"], out var exId) ? exId : null;
            var vm = await Svc<ExamService>().BuildMarksOverviewAsync("Student", "Results", Title, studentId: sid, semesterId: semesterId, subjectId: subjectId, examinationId: examinationId, q: q, page: page);
            return View("~/Views/Shared/Marks/Overview.cshtml", vm);
        }

        public async Task<IActionResult> Transcript([FromQuery] int[]? sem)
        {
            var id = await Me.Id(HttpContext);
            var vm = await Svc<ExamService>().BuildTranscriptAsync(id, "Student", sem);
            return vm == null ? NotFound() : View("~/Views/Shared/Transcript.cshtml", vm);
        }
    }

    [Area("Student"), Authorize(Roles = Roles.Student)]
    public class FeesController : CrudController<StudentFee>
    {
        protected override string Title => "My Fees";
        protected override bool CanCreate => false; protected override bool CanEdit => false; protected override bool CanDelete => false;
        protected override string[]? ListProps => new[] { "InvoiceNo", "FeeStructureId", "Amount", "Discount", "DueDate", "Status" };
        protected override async Task<IQueryable<StudentFee>> ScopeAsync(IQueryable<StudentFee> q) { var id = await Me.Id(HttpContext); return q.Where(a => a.StudentId == id); }
        protected override List<RowAction> ToolbarActions => new() { new("Payment receipts", "Index", "bi-receipt", "btn-outline-primary", Controller: "Payments") };
    }

    [Area("Student"), Authorize(Roles = Roles.Student)]
    public class PaymentsController : CrudController<Payment>
    {
        protected override string Title => "My Payments";
        protected override bool CanCreate => false; protected override bool CanEdit => false; protected override bool CanDelete => false;
        protected override string[]? ListProps => new[] { "ReceiptNo", "StudentFeeId", "Amount", "PaidOn", "Method" };
        protected override List<RowAction> RowActions => new() { new("Receipt", "Receipt", "bi-file-earmark-pdf", "btn-outline-danger") };
        protected override async Task<IQueryable<Payment>> ScopeAsync(IQueryable<Payment> q) { var id = await Me.Id(HttpContext); return q.Where(a => a.StudentFee!.StudentId == id); }
        public async Task<IActionResult> Receipt(int id)
        {
            var sid = await Me.Id(HttpContext);
            var p = await Db.Payments.Include(x => x.StudentFee!).ThenInclude(f => f.Student).Include(x => x.StudentFee!).ThenInclude(f => f.FeeStructure).Include(x => x.StudentFee!).ThenInclude(f => f.Payments)
                .FirstOrDefaultAsync(x => x.Id == id && x.StudentFee!.StudentId == sid);
            if (p == null) return NotFound();
            var f = p.StudentFee!;
            return File(Reports.ReceiptPdf(p.ReceiptNo, f.Student!.FullName, f.Student.RegistrationNo ?? "", f.InvoiceNo, f.FeeStructure!.Name, p.Amount, f.Balance, p.Method.ToString(), p.PaidOn, p.ReceivedBy), "application/pdf", $"{p.ReceiptNo}.pdf");
        }
    }

    [Area("Student"), Authorize(Roles = Roles.Student)]
    public class TimetablesController : CrudController<Timetable>
    {
        protected override string Title => "My Timetable";
        protected override bool CanCreate => false; protected override bool CanEdit => false; protected override bool CanDelete => false;
        protected override string[]? ListProps => new[] { "Day", "Period", "StartTime", "EndTime", "SubjectId", "TeacherId", "ClassroomId" };
        protected override async Task<IQueryable<Timetable>> ScopeAsync(IQueryable<Timetable> q)
        {
            var s = await Svc<CurrentPerson>().StudentAsync();
            var course = s?.CourseId ?? -1; var sec = s?.SectionId; var sem = s?.SemesterId;
            return q.Where(t => t.Subject!.CourseId == course
                && (sem == null || t.Subject.SemesterId == sem)
                && (sec == null || t.SectionId == null || t.SectionId == sec));
        }
        public override async Task<IActionResult> Index(string? q, string? sort, string? dir, int page = 1, string? export = null, bool deleted = false)
        {
            var scoped = await ScopeAsync(Db.Timetables);
            var vm = await TimetableWeek.BuildAsync(scoped, Title, AreaName, ControllerName, canManage: false, showTeacher: true, showSection: false, day: Request.Query["day"].ToString());
            return View("~/Views/Shared/Timetable/Week.cshtml", vm);
        }
    }

    [Area("Student"), Authorize(Roles = Roles.Student)]
    public class ExamSchedulesController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CurrentPerson _me;
        public ExamSchedulesController(AppDbContext db, CurrentPerson me) { _db = db; _me = me; }

        public async Task<IActionResult> Index(int? examinationId = null)
        {
            var s = await _me.StudentAsync();
            if (s == null) return Forbid();

            var currentSemId = s.SemesterId;
            var enrolledSubjectIds = await _db.Enrollments.AsNoTracking()
                .Where(en => en.StudentId == s.Id && (currentSemId == null || en.Subject.SemesterId == currentSemId))
                .Select(en => en.SubjectId)
                .ToListAsync();

            var exams = await _db.Examinations.AsNoTracking()
                .OrderByDescending(e => e.StartDate)
                .ThenBy(e => e.Name)
                .ToListAsync();

            var selectedExamId = examinationId ?? exams.FirstOrDefault()?.Id;

            var query = _db.ExamSchedules.AsNoTracking()
                .Include(e => e.Examination)
                .Include(e => e.Subject!).ThenInclude(sub => sub.Course)
                .Include(e => e.Subject!).ThenInclude(sub => sub.Semester)
                .Include(e => e.Classroom)
                .Include(e => e.Invigilator)
                .Where(e => e.IsAnnounced && e.Examination != null
                    && (currentSemId == null || e.Subject!.SemesterId == currentSemId));

            if (enrolledSubjectIds.Any())
            {
                query = query.Where(e => enrolledSubjectIds.Contains(e.SubjectId));
            }
            else
            {
                query = query.Where(e => e.Subject!.CourseId == s.CourseId);
            }

            if (selectedExamId.HasValue)
            {
                query = query.Where(e => e.ExaminationId == selectedExamId.Value);
            }

            var papers = await query.OrderBy(e => e.Date).ThenBy(e => e.StartTime).ToListAsync();

            var semesters = await _db.Semesters.AsNoTracking().OrderBy(x => x.Number).ToListAsync();

            var vm = new StudentExamScheduleVm
            {
                Student = s,
                SelectedExaminationId = selectedExamId,
                SelectedSemesterId = currentSemId,
                Examinations = exams,
                Semesters = semesters,
                Papers = papers
            };

            return View("~/Views/Shared/Examinations/StudentSchedule.cshtml", vm);
        }
    }

    [Area("Student"), Authorize(Roles = Roles.Student)]
    public class NoticesController : CrudController<Notice>
    {
        protected override string Title => "Notices & Announcements";
        protected override bool CanCreate => false; protected override bool CanEdit => false; protected override bool CanDelete => false;
        protected override string[]? ListProps => new[] { "Title", "Audience", "CreatedByName", "PublishedOn" };
        protected override async Task<IQueryable<Notice>> ScopeAsync(IQueryable<Notice> q)
        {
            var student = await Svc<CurrentPerson>().StudentAsync();
            var candidate = await q.Where(n => n.IsPublished && (n.Audience == Audience.Everyone || n.Audience == Audience.Students)).ToListAsync();
            if (student == null) return q.Where(n => n.Audience == Audience.Everyone);
            var visibleIds = (await Svc<NoticeAudienceService>().VisibleForStudentAsync(candidate, student)).Select(n => n.Id).ToList();
            return q.Where(n => visibleIds.Contains(n.Id));
        }
    }

    [Area("Student"), Authorize(Roles = Roles.Student)]
    public class LibraryController : CrudController<BookIssue>
    {
        protected override string Title => "My Library Books";
        protected override bool CanCreate => false; protected override bool CanEdit => false; protected override bool CanDelete => false;
        protected override string[]? ListProps => new[] { "BookId", "IssueDate", "DueDate", "ReturnDate", "Fine" };
        protected override async Task<IQueryable<BookIssue>> ScopeAsync(IQueryable<BookIssue> q) { var id = await Me.Id(HttpContext); return q.Where(a => a.StudentId == id); }
    }

    [Area("Student"), Authorize(Roles = Roles.Student)]
    public class ComplaintsController : ComplaintsBase { }
}
