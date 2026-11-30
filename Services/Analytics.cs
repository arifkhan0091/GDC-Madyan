using CollegeMS.Data;
using CollegeMS.Models;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Services;

public class AnalyticsFilter
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int? DepartmentId { get; set; }
    public int? SessionId { get; set; }
    public int? SemesterId { get; set; }
    public int? CourseId { get; set; }
    public int? StudentId { get; set; }
}

public class AnalyticsService
{
    private readonly AppDbContext _db;
    public AnalyticsService(AppDbContext db) { _db = db; }

    private IQueryable<Student> Students(AnalyticsFilter f)
    {
        var q = _db.Students.AsNoTracking().AsQueryable();
        if (f.DepartmentId != null) q = q.Where(s => s.DepartmentId == f.DepartmentId);
        if (f.SessionId != null) q = q.Where(s => s.AcademicSessionId == f.SessionId);
        if (f.CourseId != null) q = q.Where(s => s.CourseId == f.CourseId);
        return q;
    }

    public async Task<object> DashboardAsync(AnalyticsFilter f)
    {
        var students = Students(f);
        var studentIds = students.Select(s => s.Id);
        var teachers = _db.Teachers.AsNoTracking().Where(t => f.DepartmentId == null || t.DepartmentId == f.DepartmentId);

        var fees = _db.StudentFees.AsNoTracking().Where(x => x.StudentId != null && studentIds.Contains(x.StudentId.Value));
        var pays = _db.Payments.AsNoTracking().Where(p => p.StudentFee!.StudentId != null && studentIds.Contains(p.StudentFee.StudentId.Value));
        if (f.From != null) pays = pays.Where(p => p.PaidOn >= f.From);
        if (f.To != null) pays = pays.Where(p => p.PaidOn <= f.To);
        var att = _db.Attendances.AsNoTracking().Where(a => studentIds.Contains(a.StudentId));
        if (f.From != null) att = att.Where(a => a.Date >= f.From);
        if (f.To != null) att = att.Where(a => a.Date <= f.To);
        var stuInRange = students;
        if (f.From != null) stuInRange = stuInRange.Where(s => s.AdmissionDate >= f.From);
        if (f.To != null) stuInRange = stuInRange.Where(s => s.AdmissionDate <= f.To);

        var totalFees = await fees.SumAsync(x => (decimal?)(x.Amount - x.Discount)) ?? 0;
        var collected = await _db.Payments.AsNoTracking().Where(p => p.StudentFee!.StudentId != null && studentIds.Contains(p.StudentFee.StudentId.Value)).SumAsync(p => (decimal?)p.Amount) ?? 0;
        var attTotal = await att.CountAsync();
        var attPresent = await att.CountAsync(a => a.Status == AttendanceStatus.Present);

        var enrollment = (await stuInRange.GroupBy(s => new { s.AdmissionDate.Year, s.AdmissionDate.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Count = g.Count() }).OrderBy(x => x.Year).ThenBy(x => x.Month).ToListAsync())
            .Select(x => new { label = $"{x.Year}-{x.Month:00}", value = x.Count });

        List<object> deptDist;
        if (f.DepartmentId != null)
        {
            var semGroups = await students
                .GroupBy(s => new { s.SemesterId, Name = s.Semester != null ? s.Semester.Name : "Unassigned", Num = s.Semester != null ? s.Semester.Number : 99 })
                .Select(g => new { g.Key.Name, g.Key.Num, Count = g.Count() })
                .OrderBy(x => x.Num)
                .ToListAsync();

            deptDist = semGroups.Select(x => (object)new { label = x.Name, value = x.Count }).ToList();
        }
        else
        {
            deptDist = (await students.GroupBy(s => s.Department!.Name).Select(g => new { label = g.Key, value = g.Count() }).ToListAsync())
                .Select(x => (object)new { label = x.label, value = x.value }).ToList();
        }
        var gender = await students.GroupBy(s => s.Gender).Select(g => new { label = g.Key.ToString(), value = g.Count() }).ToListAsync();

        var attTrend = (await att.GroupBy(a => new { a.Date.Year, a.Date.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Count(), Present = g.Count(a => a.Status == AttendanceStatus.Present) })
            .OrderBy(x => x.Year).ThenBy(x => x.Month).ToListAsync())
            .Select(x => new { label = $"{x.Year}-{x.Month:00}", value = Math.Round(100.0 * x.Present / x.Total, 1) });

        var results = _db.Results.AsNoTracking().Where(r => studentIds.Contains(r.StudentId));
        var examPerf = await results.GroupBy(r => r.Examination!.Name)
            .Select(g => new { label = g.Key, avg = Math.Round(g.Average(r => r.Percentage), 1), pass = g.Count(r => r.IsPass), fail = g.Count(r => !r.IsPass) }).ToListAsync();

        var subjPerf = await _db.Marks.AsNoTracking().Where(m => studentIds.Contains(m.StudentId) && m.TotalMarks > 0)
            .GroupBy(m => m.Subject!.Name).Select(g => new { label = g.Key, value = Math.Round(g.Average(m => m.ObtainedMarks / m.TotalMarks * 100), 1) }).ToListAsync();

        var feeTrend = (await pays.GroupBy(p => new { p.PaidOn.Year, p.PaidOn.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Sum(p => p.Amount) }).OrderBy(x => x.Year).ThenBy(x => x.Month).ToListAsync())
            .Select(x => new { label = $"{x.Year}-{x.Month:00}", value = x.Total });

        var feeRows = await fees.Select(x => new { Dept = x.Student!.Department!.Name, Net = x.Amount - x.Discount, Paid = x.Payments.Sum(p => p.Amount) }).ToListAsync();
        var outstanding = feeRows.GroupBy(x => x.Dept).Select(g => new { label = g.Key, value = g.Sum(x => x.Net - x.Paid) }).ToList();

        List<object> teacherDist;
        if (f.DepartmentId != null)
        {
            var deptTeacherIds = await _db.Teachers.AsNoTracking()
                .Where(t => t.DepartmentId == f.DepartmentId && t.Status == PersonStatus.Active)
                .Select(t => t.Id)
                .ToListAsync();

            var assignedTeacherIds = await _db.Subjects.AsNoTracking()
                .Where(s => s.Course!.DepartmentId == f.DepartmentId && s.TeacherId != null)
                .Select(s => s.TeacherId!.Value)
                .Distinct()
                .ToListAsync();

            var allTeacherIds = deptTeacherIds.Union(assignedTeacherIds).Distinct().ToList();

            var teacherList = await _db.Teachers.AsNoTracking()
                .Where(t => allTeacherIds.Contains(t.Id))
                .Select(t => new { t.Id, t.FullName })
                .ToListAsync();

            var subjectCounts = await _db.Subjects.AsNoTracking()
                .Where(s => s.Course!.DepartmentId == f.DepartmentId && s.TeacherId != null)
                .GroupBy(s => s.TeacherId!.Value)
                .Select(g => new { TeacherId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(g => g.TeacherId, g => g.Count);

            teacherDist = teacherList
                .Select(t => new
                {
                    label = t.FullName,
                    value = subjectCounts.GetValueOrDefault(t.Id, 0)
                })
                .OrderByDescending(x => x.value)
                .ThenBy(x => x.label)
                .Select(x => (object)new { label = x.label, value = x.value })
                .ToList();
        }
        else
        {
            teacherDist = (await teachers.Where(t => t.Status == PersonStatus.Active).GroupBy(t => t.Department!.Name).Select(g => new { label = g.Key, value = g.Count() }).ToListAsync())
                .Select(x => (object)new { label = x.label, value = x.value }).ToList();
        }

        var recentAdmQ = _db.Students.AsNoTracking().Include(s => s.Course).AsQueryable();
        if (f.DepartmentId != null)
        {
            recentAdmQ = recentAdmQ.Where(s => s.DepartmentId == f.DepartmentId);
        }
        if (f.SessionId != null)
        {
            recentAdmQ = recentAdmQ.Where(s => s.AcademicSessionId == f.SessionId);
        }
        var recentAdm = await recentAdmQ.OrderByDescending(s => s.CreatedAt).Take(10)
            .Select(s => new {
                id = s.Id,
                fullName = s.FullName,
                registrationNo = s.RegistrationNo,
                rollNo = s.RollNo ?? "",
                status = s.Status.ToString(),
                course = s.Course != null ? s.Course.Name : "-",
                date = s.AdmissionDate.ToString("dd MMM yyyy")
            }).ToListAsync();
        var recentAct = await _db.AuditLogs.AsNoTracking().OrderByDescending(a => a.At).Take(8)
            .Select(a => new { a.UserName, a.Action, a.Entity, a.Details, at = a.At }).ToListAsync();

        var todayDate = DateOnly.FromDateTime(DateTime.Today);
        var todayAttQ = _db.Attendances.AsNoTracking().Where(a => a.Date == todayDate && studentIds.Contains(a.StudentId));
        var todayAttTotal = await todayAttQ.CountAsync();
        var todayAttPresent = await todayAttQ.CountAsync(a => a.Status == AttendanceStatus.Present);

        var admQ = _db.Admissions.AsNoTracking().AsQueryable();
        if (f.DepartmentId != null) admQ = admQ.Where(a => a.DepartmentId == f.DepartmentId || a.Course!.DepartmentId == f.DepartmentId);
        if (f.SessionId != null) admQ = admQ.Where(a => a.AcademicSessionId == f.SessionId);
        if (f.From != null) admQ = admQ.Where(a => a.AppliedOn >= f.From);
        if (f.To != null) admQ = admQ.Where(a => a.AppliedOn <= f.To);
        var admGrouped = await admQ.GroupBy(a => a.Status).Select(g => new { g.Key, N = g.Count() }).ToListAsync();
        int AdmCount(AdmissionStatus s) => admGrouped.FirstOrDefault(x => x.Key == s)?.N ?? 0;
        var admNew = AdmCount(AdmissionStatus.Pending);

        var upcomingExamQ = _db.Examinations.AsNoTracking().Include(e => e.Course)
            .Where(e => e.EndDate >= todayDate && (f.DepartmentId == null || e.CourseId == null || e.Course!.DepartmentId == f.DepartmentId));
        var upcomingExamsCount = await upcomingExamQ.CountAsync();
        var upcomingExams = await upcomingExamQ.OrderBy(e => e.StartDate).Take(5)
            .Select(e => new { e.Id, e.Name, type = e.Type.ToString(), course = e.Course != null ? e.Course.Name : "All Programs", start = e.StartDate.ToString("dd MMM yyyy"), end = e.EndDate.ToString("dd MMM yyyy"), e.IsPublished })
            .ToListAsync();

        var curSession = await _db.AcademicSessions.AsNoTracking().Where(s => s.IsCurrent).Select(s => s.Name).FirstOrDefaultAsync() ?? "-";
        var curSemester = await _db.Semesters.AsNoTracking().Where(s => s.IsCurrent).Select(s => s.Name).FirstOrDefaultAsync()
                          ?? await _db.Semesters.AsNoTracking().OrderBy(s => s.Number).Select(s => s.Name).FirstOrDefaultAsync() ?? "-";

        return new
        {
            cards = new
            {
                students = await students.CountAsync(),
                activeStudents = await students.CountAsync(s => s.Status == PersonStatus.Active),
                graduatedStudents = await students.CountAsync(s => s.Status == PersonStatus.Graduated),
                suspendedStudents = await students.CountAsync(s => s.Status == PersonStatus.Suspended || s.Status == PersonStatus.StruckOff),
                teachers = await teachers.CountAsync(t => t.Status == PersonStatus.Active),
                totalTeachers = await teachers.CountAsync(),
                departments = await _db.Departments.CountAsync(d => d.IsActive && (f.DepartmentId == null || d.Id == f.DepartmentId)),
                courses = await _db.Courses.CountAsync(c => c.Department!.IsActive && (f.DepartmentId == null || c.DepartmentId == f.DepartmentId)),
                subjects = await _db.Subjects.CountAsync(s => f.DepartmentId == null || s.Course!.DepartmentId == f.DepartmentId),
                currentSession = curSession,
                currentSemester = curSemester,
                feeCollected = collected,
                feePending = totalFees - collected,
                attendancePct = attTotal == 0 ? 0 : Math.Round(100.0 * attPresent / attTotal, 1),
                todayAttendancePresent = todayAttPresent,
                todayAttendanceTotal = todayAttTotal,
                todayAttendancePct = todayAttTotal == 0 ? 0 : Math.Round(100.0 * todayAttPresent / todayAttTotal, 1),
                pendingAdmissions = admNew,
                upcomingExamsCount
            },
            admissions = new
            {
                total = admGrouped.Sum(x => x.N),
                newApplications = admNew,
                underReview = AdmCount(AdmissionStatus.UnderReview),
                correctionRequested = AdmCount(AdmissionStatus.CorrectionRequested),
                approved = AdmCount(AdmissionStatus.Approved),
                rejected = AdmCount(AdmissionStatus.Rejected),
                enrolled = AdmCount(AdmissionStatus.Enrolled)
            },
            upcomingExams,
            enrollment, deptDist, gender, attTrend, examPerf, subjPerf, feeTrend, outstanding,
            teacherPerDept = teacherDist,
            teacherWorkload = teacherDist,
            isHod = f.DepartmentId != null,
            recentAdm, recentAct
        };
    }
}

/// <summary>Builds tabular reports (HTML / PDF / Excel).</summary>
public class ReportBuilder
{
    private readonly AppDbContext _db;
    public ReportBuilder(AppDbContext db) { _db = db; }
    public static readonly (string Key, string Title, string Icon)[] Catalog =
    {
        ("enrollment", "Student Enrollment Report", "bi-people"),
        ("departments", "Department-wise Statistics", "bi-building"),
        ("semesters", "Semester-wise Student Statistics", "bi-layers"),
        ("attendance", "Attendance Report", "bi-calendar-check"),
        ("exams", "Examination Performance Report", "bi-journal-check"),
        ("fees", "Fee Collection Report", "bi-cash-stack"),
        ("outstanding", "Outstanding Dues Report", "bi-exclamation-circle"),
        ("teachers", "Teacher Report", "bi-person-workspace"),
        ("performance", "Academic Performance (Subject-wise)", "bi-graph-up"),
        ("admissions", "Admission Conversion Report", "bi-person-plus"),
    };

    public async Task<ReportTable?> BuildAsync(string key, AnalyticsFilter f)
    {
        var sq = _db.Students.AsNoTracking().AsQueryable();
        if (f.DepartmentId != null) sq = sq.Where(s => s.DepartmentId == f.DepartmentId);
        if (f.SessionId != null) sq = sq.Where(s => s.AcademicSessionId == f.SessionId);
        if (f.SemesterId != null) sq = sq.Where(s => s.SemesterId == f.SemesterId);
        if (f.CourseId != null) sq = sq.Where(s => s.CourseId == f.CourseId);
        if (f.StudentId != null) sq = sq.Where(s => s.Id == f.StudentId);
        var ids = sq.Select(s => s.Id);
        var subParts = new List<string>();
        if (f.DepartmentId != null)
        {
            var dName = await _db.Departments.AsNoTracking().Where(d => d.Id == f.DepartmentId).Select(d => d.Name).FirstOrDefaultAsync();
            if (!string.IsNullOrWhiteSpace(dName)) subParts.Add($"Department: {dName}");
        }
        if (f.SessionId != null)
        {
            var sName = await _db.AcademicSessions.AsNoTracking().Where(s => s.Id == f.SessionId).Select(s => s.Name).FirstOrDefaultAsync();
            if (!string.IsNullOrWhiteSpace(sName)) subParts.Add($"Session: {sName}");
        }
        if (f.SemesterId != null)
        {
            var semName = await _db.Semesters.AsNoTracking().Where(s => s.Id == f.SemesterId).Select(s => s.Name).FirstOrDefaultAsync();
            if (!string.IsNullOrWhiteSpace(semName)) subParts.Add($"Semester: {semName}");
        }
        if (f.StudentId != null)
        {
            var stName = await _db.Students.AsNoTracking().Where(s => s.Id == f.StudentId).Select(s => (s.RollNo ?? s.RegistrationNo) + " — " + s.FullName).FirstOrDefaultAsync();
            if (!string.IsNullOrWhiteSpace(stName)) subParts.Add($"Student: {stName}");
        }
        if (f.From != null || f.To != null)
            subParts.Add($"{f.From:dd MMM yyyy} → {f.To:dd MMM yyyy}");

        var sub = subParts.Count > 0 ? string.Join(" · ", subParts) : null;
        var t = new ReportTable { Title = Catalog.FirstOrDefault(c => c.Key == key).Title ?? key, Subtitle = sub };

        switch (key)
        {
            case "enrollment":
                {
                    if (f.From != null) sq = sq.Where(s => s.AdmissionDate >= f.From);
                    if (f.To != null) sq = sq.Where(s => s.AdmissionDate <= f.To);
                    t.Columns = new() { "Roll No", "Reg No", "Name", "Father", "Gender", "Department", "Program", "Semester", "Session", "Admission Date", "Status" };
                    var list = await sq.Include(s => s.Department).Include(s => s.Course).Include(s => s.Semester).Include(s => s.AcademicSession)
                        .OrderBy(s => s.FullName.Contains("(mig)") ? 2 : (s.FullName.Contains("(SR)") || s.RollNo == null || s.RollNo == "" ? 1 : 0))
                        .ThenBy(s => s.RollNo).ThenBy(s => s.FullName).ThenBy(s => s.RegistrationNo).ToListAsync();
                    t.Rows = list.Select(s => new[]
                    {
                        s.RollNo ?? "-",
                        s.RegistrationNo ?? "",
                        s.FullName,
                        s.FatherName,
                        s.Gender.ToString(),
                        s.Department?.Name ?? "",
                        s.Course?.Name ?? "",
                        s.Semester?.Name ?? "-",
                        s.AcademicSession?.Name ?? "",
                        s.AdmissionDate.ToString("dd MMM yyyy"),
                        s.Status.ToString()
                    }).ToList();
                    t.Summary.Add(("Total students", list.Count.ToString()));
                    t.Summary.Add(("Male / Female", $"{list.Count(x => x.Gender == Gender.Male)} / {list.Count(x => x.Gender == Gender.Female)}"));
                    break;
                }
            case "departments":
                {
                    t.Columns = new() { "Department", "Code", "Status", "HOD", "Programs", "Active Teachers", "Active Students", "Total Students" };
                    var deps = await _db.Departments.AsNoTracking().Include(d => d.HodTeacher).OrderBy(d => d.Name).ToListAsync();
                    foreach (var d in deps)
                        t.Rows.Add(new[] { d.Name, d.Code, d.IsActive ? "Active" : "Inactive", d.HodTeacher?.FullName ?? "-",
                            (await _db.Courses.CountAsync(c => c.DepartmentId == d.Id)).ToString(),
                            (await _db.Teachers.CountAsync(x => x.DepartmentId == d.Id && x.Status == PersonStatus.Active)).ToString(),
                            (await _db.Students.CountAsync(x => x.DepartmentId == d.Id && x.Status == PersonStatus.Active)).ToString(),
                            (await _db.Students.CountAsync(x => x.DepartmentId == d.Id)).ToString() });
                    break;
                }
            case "semesters":
                {
                    t.Columns = new() { "Semester", "Current", "Total Students", "Active", "Graduated", "Suspended / Struck Off", "Male", "Female" };
                    var sems = await _db.Semesters.AsNoTracking().OrderBy(s => s.Number).ToListAsync();
                    var stRows = await sq.Select(s => new { s.SemesterId, s.Status, s.Gender }).ToListAsync();
                    foreach (var sem in sems)
                    {
                        var mine = stRows.Where(x => x.SemesterId == sem.Id).ToList();
                        t.Rows.Add(new[]
                        {
                            sem.Name,
                            sem.IsCurrent ? "Yes" : "No",
                            mine.Count.ToString(),
                            mine.Count(x => x.Status == PersonStatus.Active).ToString(),
                            mine.Count(x => x.Status == PersonStatus.Graduated).ToString(),
                            mine.Count(x => x.Status is PersonStatus.Suspended or PersonStatus.StruckOff).ToString(),
                            mine.Count(x => x.Gender == Gender.Male).ToString(),
                            mine.Count(x => x.Gender == Gender.Female).ToString()
                        });
                    }
                    t.Summary.Add(("Total registered students", stRows.Count.ToString()));
                    t.Summary.Add(("Active students", stRows.Count(x => x.Status == PersonStatus.Active).ToString()));
                    break;
                }
            case "attendance":
                {
                    var aq = _db.Attendances.AsNoTracking().Where(a => ids.Contains(a.StudentId));
                    if (f.From != null) aq = aq.Where(a => a.Date >= f.From);
                    if (f.To != null) aq = aq.Where(a => a.Date <= f.To);
                    t.Columns = new() { "Reg No", "Student", "Present", "Absent", "Leave", "Total", "Attendance %" };
                    var rows = await aq.GroupBy(a => new { a.Student!.RollNo, a.Student.RegistrationNo, a.Student.FullName })
                        .Select(g => new { g.Key.RollNo, g.Key.RegistrationNo, g.Key.FullName, P = g.Count(a => a.Status == AttendanceStatus.Present), A = g.Count(a => a.Status == AttendanceStatus.Absent), L = g.Count(a => a.Status == AttendanceStatus.Leave), T = g.Count() })
                        .OrderBy(x => x.FullName.Contains("(mig)") ? 2 : (x.FullName.Contains("(SR)") || x.RollNo == null || x.RollNo == "" ? 1 : 0)).ThenBy(x => x.RollNo).ThenBy(x => x.FullName).ThenBy(x => x.RegistrationNo).ToListAsync();
                    t.Rows = rows.Select(r => new[] { r.RegistrationNo ?? "", r.FullName, r.P.ToString(), r.A.ToString(), r.L.ToString(), r.T.ToString(), (100.0 * r.P / r.T).ToString("0.0") + "%" }).ToList();
                    if (rows.Count > 0) t.Summary.Add(("Overall attendance", (100.0 * rows.Sum(r => r.P) / rows.Sum(r => r.T)).ToString("0.0") + "%"));
                    break;
                }
            case "exams":
                {
                    var rq = _db.Results.AsNoTracking().Where(r => ids.Contains(r.StudentId));
                    t.Columns = new() { "Examination", "Course", "Students", "Average %", "Avg GPA", "Avg CGPA", "Highest %", "Passed", "Failed", "Pass Rate" };
                    var rows = await rq.GroupBy(r => new { r.Examination!.Name, Course = r.Examination.Course!.Name })
                        .Select(g => new { g.Key.Name, g.Key.Course, N = g.Count(), Avg = g.Average(r => r.Percentage), AvgGpa = g.Average(r => r.Gpa), AvgCgpa = g.Average(r => r.Cgpa), Max = g.Max(r => r.Percentage), P = g.Count(r => r.IsPass) }).ToListAsync();
                    t.Rows = rows.Select(r => new[] { r.Name, r.Course, r.N.ToString(), r.Avg.ToString("0.0"), r.AvgGpa.ToString("0.00"), r.AvgCgpa.ToString("0.00"), r.Max.ToString("0.0"), r.P.ToString(), (r.N - r.P).ToString(), (100.0 * r.P / r.N).ToString("0.0") + "%" }).ToList();
                    break;
                }
            case "fees":
                {
                    var pq = _db.Payments.AsNoTracking().Where(p => p.StudentFee!.StudentId != null && ids.Contains(p.StudentFee.StudentId.Value));
                    if (f.From != null) pq = pq.Where(p => p.PaidOn >= f.From);
                    if (f.To != null) pq = pq.Where(p => p.PaidOn <= f.To);
                    t.Columns = new() { "Receipt", "Date", "Student", "Invoice", "Fee", "Method", "Amount (Rs)" };
                    var list = await pq.Include(p => p.StudentFee!).ThenInclude(x => x.Student).Include(p => p.StudentFee!).ThenInclude(x => x.FeeStructure).OrderByDescending(p => p.PaidOn).ToListAsync();
                    t.Rows = list.Select(p => new[] { p.ReceiptNo, p.PaidOn.ToString("dd MMM yyyy"), p.StudentFee?.Student?.FullName ?? "", p.StudentFee?.InvoiceNo ?? "", p.StudentFee?.FeeStructure?.Name ?? "", p.Method.ToString(), p.Amount.ToString("0.##") }).ToList();
                    t.Summary.Add(("Total collected (Rs)", list.Sum(p => p.Amount).ToString("N0")));
                    break;
                }
            case "outstanding":
                {
                    t.Columns = new() { "Invoice", "Reg No", "Student", "Fee", "Due Date", "Net (Rs)", "Paid (Rs)", "Balance (Rs)" };
                    var list = await _db.StudentFees.AsNoTracking().Include(x => x.Student).Include(x => x.FeeStructure).Include(x => x.Payments)
                        .Where(x => x.StudentId != null && ids.Contains(x.StudentId.Value) && x.Status != FeeStatus.Paid).OrderBy(x => x.DueDate).ToListAsync();
                    t.Rows = list.Select(x => new[] { x.InvoiceNo, x.Student?.RegistrationNo ?? "", x.Student?.FullName ?? "", x.FeeStructure?.Name ?? "", x.DueDate.ToString("dd MMM yyyy"), x.NetAmount.ToString("0.##"), x.PaidAmount.ToString("0.##"), x.Balance.ToString("0.##") }).ToList();
                    t.Summary.Add(("Total outstanding (Rs)", list.Sum(x => x.Balance).ToString("N0")));
                    break;
                }
            case "teachers":
                {
                    t.Columns = new() { "Teacher ID", "Name", "Department", "Designation", "Qualification", "Experience", "Subjects", "Status" };
                    var tq = _db.Teachers.AsNoTracking().Include(x => x.Department).AsQueryable();
                    if (f.DepartmentId != null) tq = tq.Where(x => x.DepartmentId == f.DepartmentId);
                    var list = await tq.OrderBy(x => x.FullName).ToListAsync();
                    var subj = await _db.Subjects.AsNoTracking().Where(s => s.TeacherId != null).GroupBy(s => s.TeacherId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key!.Value, x => x.N);
                    t.Rows = list.Select(x => new[] { x.TeacherCode ?? "-", x.FullName, x.Department?.Name ?? "", x.Designation ?? "", x.Qualification ?? "", x.ExperienceYears + " yrs", subj.GetValueOrDefault(x.Id).ToString(), x.Status.ToString() }).ToList();
                    t.Summary.Add(("Active teachers", list.Count(x => x.Status == PersonStatus.Active).ToString()));
                    t.Summary.Add(("Total teachers (all statuses)", list.Count.ToString()));
                    break;
                }
            case "performance":
                {
                    t.Columns = new() { "Subject", "Students", "Avg Pres (10)", "Avg Quiz (5)", "Avg Asgn (5)", "Avg Internal (20)", "Avg Mid (20)", "Avg Final (60)", "Average %", "Highest %", "Lowest %" };
                    var rows = await _db.Marks.AsNoTracking().Where(m => ids.Contains(m.StudentId) && m.TotalMarks > 0).GroupBy(m => m.Subject!.Name)
                        .Select(g => new
                        {
                            g.Key,
                            N = g.Count(),
                            AvgPres = g.Average(m => m.PresentationMarks),
                            AvgQuiz = g.Average(m => m.QuizMarks),
                            AvgAsgn = g.Average(m => m.AssignmentMarks),
                            AvgInt = g.Average(m => m.PresentationMarks + m.QuizMarks + m.AssignmentMarks),
                            AvgMid = g.Average(m => m.MidtermMarks),
                            AvgFin = g.Average(m => m.FinalMarks),
                            Avg = g.Average(m => m.ObtainedMarks / m.TotalMarks * 100),
                            Max = g.Max(m => m.ObtainedMarks / m.TotalMarks * 100),
                            Min = g.Min(m => m.ObtainedMarks / m.TotalMarks * 100)
                        }).ToListAsync();
                    t.Rows = rows.Select(r => new[]
                    {
                        r.Key,
                        r.N.ToString(),
                        r.AvgPres.ToString("0.1"),
                        r.AvgQuiz.ToString("0.1"),
                        r.AvgAsgn.ToString("0.1"),
                        r.AvgInt.ToString("0.1"),
                        r.AvgMid.ToString("0.1"),
                        r.AvgFin.ToString("0.1"),
                        r.Avg.ToString("0.0"),
                        r.Max.ToString("0.0"),
                        r.Min.ToString("0.0")
                    }).ToList();
                    break;
                }
            case "admissions":
                {
                    var aq = _db.Admissions.AsNoTracking().Include(a => a.Department).Include(a => a.Course!).ThenInclude(c => c.Department).Include(a => a.AcademicSession).AsQueryable();
                    if (f.DepartmentId != null) aq = aq.Where(a => a.DepartmentId == f.DepartmentId || (a.Course != null && a.Course.DepartmentId == f.DepartmentId));
                    if (f.SessionId != null) aq = aq.Where(a => a.AcademicSessionId == f.SessionId);
                    if (f.CourseId != null) aq = aq.Where(a => a.CourseId == f.CourseId);
                    if (f.From != null) aq = aq.Where(a => a.AppliedOn >= f.From);
                    if (f.To != null) aq = aq.Where(a => a.AppliedOn <= f.To);
                    var list = await aq.OrderByDescending(a => a.Id).ToListAsync();
                    t.Columns = new() { "Application ID", "Applicant", "Father Name", "CNIC", "Department", "Program", "Session", "Prev %", "Applied On", "Status", "Reg No" };
                    t.Rows = list.Select(a => new[]
                    {
                        a.ApplicationNo, a.ApplicantName, a.FatherName, a.Cnic ?? "-",
                        a.Department?.Name ?? a.Course?.Department?.Name ?? "-", a.Course?.Name ?? "-",
                        a.AcademicSession?.Name ?? "-", a.PreviousPercentage.ToString("0.00") + "%",
                        a.AppliedOn.ToString("dd MMM yyyy"), AdmissionService.StatusLabel(a.Status), a.RegistrationNo ?? "-"
                    }).ToList();
                    var enrolled = list.Count(x => x.Status == AdmissionStatus.Enrolled);
                    t.Summary.Add(("Total applications", list.Count.ToString()));
                    t.Summary.Add(("New / Under Review", list.Count(x => x.Status is AdmissionStatus.Pending or AdmissionStatus.UnderReview).ToString()));
                    t.Summary.Add(("Approved (awaiting enrollment)", list.Count(x => x.Status == AdmissionStatus.Approved).ToString()));
                    t.Summary.Add(("Enrolled students", enrolled.ToString()));
                    t.Summary.Add(("Rejected", list.Count(x => x.Status == AdmissionStatus.Rejected).ToString()));
                    t.Summary.Add(("Conversion rate", list.Count == 0 ? "0.0%" : (100.0 * enrolled / list.Count).ToString("0.0") + "%"));
                    break;
                }
            default: return null;
        }
        return t;
    }
}
