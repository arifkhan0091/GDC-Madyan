using CollegeMS.Data;
using CollegeMS.Models;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Services;

public class StudentPromotionEligibilityVm
{
    public int StudentId { get; set; }
    public string StudentUniqueId { get; set; } = "";
    public string RollNo { get; set; } = "";
    public string RegistrationNo { get; set; } = "";
    public string FullName { get; set; } = "";
    public string FatherName { get; set; } = "";
    public string CourseName { get; set; } = "";
    public string CurrentSemesterName { get; set; } = "";
    public PersonStatus Status { get; set; }
    public StudentPromotionEligibility Eligibility { get; set; }
    public bool IsSelected { get; set; }
    public decimal? Gpa { get; set; }
    public decimal? Cgpa { get; set; }
    public int TotalSubjects { get; set; }
    public int PassedSubjects { get; set; }
    public int FailedSubjects { get; set; }
    public bool ResultsFinalized { get; set; }
    public string Remarks { get; set; } = "";
}

public class PromotionStatsVm
{
    public int PendingRequests { get; set; }
    public int ApprovedRequests { get; set; }
    public int RejectedRequests { get; set; }
    public int TotalStudentsPromoted { get; set; }
    public Dictionary<string, int> DepartmentPromotions { get; set; } = new();
}

public class PromotionService
{
    private readonly AppDbContext _db;
    private readonly AuditService _audit;
    private readonly SiteService _site;

    public PromotionService(AppDbContext db, AuditService audit, SiteService site)
    {
        _db = db;
        _audit = audit;
        _site = site;
    }

    public async Task<List<StudentPromotionEligibilityVm>> GetEligibleStudentsAsync(int departmentId, int academicSessionId, int currentSemesterId, int? courseId = null)
    {
        var q = _db.Students.AsNoTracking()
            .Include(s => s.Course)
            .Include(s => s.Semester)
            .Where(s => s.DepartmentId == departmentId
                     && s.AcademicSessionId == academicSessionId
                     && s.SemesterId == currentSemesterId
                     && !s.IsDeleted);

        if (courseId.HasValue && courseId.Value > 0)
            q = q.Where(s => s.CourseId == courseId.Value);

        var students = await q.OrderBy(s => s.RollNo).ThenBy(s => s.RegistrationNo).ThenBy(s => s.FullName).ToListAsync();
        if (students.Count == 0) return new List<StudentPromotionEligibilityVm>();

        var studentIds = students.Select(s => s.Id).ToList();

        // 1. Check examinations for this session & semester
        var examIds = await _db.Examinations.AsNoTracking()
            .Where(e => e.SemesterId == currentSemesterId && (e.AcademicSessionId == null || e.AcademicSessionId == academicSessionId) && e.IsPublished)
            .Select(e => e.Id)
            .ToListAsync();

        var results = examIds.Count > 0
            ? await _db.Results.AsNoTracking().Where(r => examIds.Contains(r.ExaminationId) && studentIds.Contains(r.StudentId)).ToListAsync()
            : new List<Result>();

        var marks = examIds.Count > 0
            ? await _db.Marks.AsNoTracking().Where(m => examIds.Contains(m.ExaminationId) && studentIds.Contains(m.StudentId)).ToListAsync()
            : new List<Mark>();

        decimal passPercent = 50m;
        if (decimal.TryParse(_site.Get("PassPercentage", "50"), out var parsedPass)) passPercent = parsedPass;
        int maxFailedAllowed = 2;

        var list = new List<StudentPromotionEligibilityVm>();

        foreach (var s in students)
        {
            var vm = new StudentPromotionEligibilityVm
            {
                StudentId = s.Id,
                StudentUniqueId = s.StudentUniqueId ?? "",
                RollNo = s.RollNo ?? "—",
                RegistrationNo = s.RegistrationNo ?? "—",
                FullName = s.FullName,
                FatherName = s.FatherName,
                CourseName = s.Course?.Name ?? "General",
                CurrentSemesterName = s.Semester?.Name ?? $"Semester {currentSemesterId}",
                Status = s.Status
            };

            if (s.Status != PersonStatus.Active)
            {
                vm.Eligibility = StudentPromotionEligibility.Excluded;
                vm.Remarks = $"Status is {s.Status} (only Active students can be promoted).";
                vm.IsSelected = false;
                list.Add(vm);
                continue;
            }

            var stuResults = results.Where(r => r.StudentId == s.Id).ToList();
            var stuMarks = marks.Where(m => m.StudentId == s.Id).ToList();

            if (stuResults.Count > 0)
            {
                var latestResult = stuResults.OrderByDescending(r => r.Id).First();
                vm.Gpa = latestResult.Gpa;
                vm.Cgpa = latestResult.Cgpa;
                vm.ResultsFinalized = latestResult.IsPublished;
            }

            if (stuMarks.Count > 0)
            {
                vm.TotalSubjects = stuMarks.Count;
                vm.PassedSubjects = stuMarks.Count(m => (m.TotalMarks > 0 ? (m.ObtainedMarks / m.TotalMarks * 100m) : 0m) >= passPercent);
                vm.FailedSubjects = vm.TotalSubjects - vm.PassedSubjects;
                vm.ResultsFinalized = true;
            }
            else if (stuResults.Count > 0)
            {
                vm.TotalSubjects = 1;
                vm.PassedSubjects = stuResults.Count(r => r.IsPass);
                vm.FailedSubjects = stuResults.Count(r => !r.IsPass);
            }

            // Institutional promotion rules
            if (!vm.ResultsFinalized && examIds.Count > 0)
            {
                vm.Eligibility = StudentPromotionEligibility.OnHold;
                vm.Remarks = "Examination results are incomplete or not yet finalized.";
                vm.IsSelected = false;
            }
            else if (vm.FailedSubjects > maxFailedAllowed)
            {
                vm.Eligibility = StudentPromotionEligibility.Excluded;
                vm.Remarks = $"Failed in {vm.FailedSubjects} subjects. Exceeds institutional promotion limit (max {maxFailedAllowed}).";
                vm.IsSelected = false;
            }
            else
            {
                vm.Eligibility = StudentPromotionEligibility.Eligible;
                vm.Remarks = vm.FailedSubjects > 0
                    ? $"Eligible with {vm.FailedSubjects} failed course(s) on probation."
                    : (vm.ResultsFinalized ? "Results finalized and passed all subjects." : "Enrolled and eligible for advancement.");
                vm.IsSelected = true;
            }

            list.Add(vm);
        }

        return list;
    }

    public async Task<(bool Succeeded, string? Error, int RequestId)> SubmitRequestAsync(
        int departmentId,
        int? courseId,
        int academicSessionId,
        int currentSemesterId,
        int targetSemesterId,
        List<int> selectedStudentIds,
        string hodUserId,
        string hodUserName,
        string? notes)
    {
        if (selectedStudentIds.Count == 0)
            return (false, "Please select at least one student for promotion.", 0);

        if (currentSemesterId == targetSemesterId)
            return (false, "Target semester must be different from the current semester.", 0);

        var dept = await _db.Departments.FindAsync(departmentId);
        if (dept == null) return (false, "Department not found.", 0);

        var curSem = await _db.Semesters.FindAsync(currentSemesterId);
        var tgtSem = await _db.Semesters.FindAsync(targetSemesterId);
        if (curSem == null || tgtSem == null) return (false, "Invalid semester selection.", 0);

        // Check if a pending request already exists for this department, session, and semester
        var hasPending = await _db.SemesterPromotionRequests
            .AnyAsync(r => r.DepartmentId == departmentId
                        && r.AcademicSessionId == academicSessionId
                        && r.CurrentSemesterId == currentSemesterId
                        && r.TargetSemesterId == targetSemesterId
                        && r.Status == PromotionRequestStatus.Pending);

        if (hasPending)
            return (false, "A promotion request for this department and semester transition is already pending Admin review.", 0);

        var studentsData = await GetEligibleStudentsAsync(departmentId, academicSessionId, currentSemesterId, courseId);
        var selectedLookup = selectedStudentIds.ToHashSet();

        var req = new SemesterPromotionRequest
        {
            DepartmentId = departmentId,
            CourseId = courseId,
            AcademicSessionId = academicSessionId,
            CurrentSemesterId = currentSemesterId,
            TargetSemesterId = targetSemesterId,
            RequestedByUserId = hodUserId,
            RequestedByName = hodUserName,
            RequestedAt = DateTime.UtcNow,
            Status = PromotionRequestStatus.Pending,
            Notes = notes?.Trim(),
            TotalStudents = studentsData.Count,
            EligibleCount = studentsData.Count(s => s.Eligibility == StudentPromotionEligibility.Eligible),
            OnHoldCount = studentsData.Count(s => s.Eligibility == StudentPromotionEligibility.OnHold),
            ExcludedCount = studentsData.Count(s => s.Eligibility == StudentPromotionEligibility.Excluded),
            PromotedCount = 0
        };

        foreach (var sd in studentsData)
        {
            req.Students.Add(new SemesterPromotionStudent
            {
                StudentId = sd.StudentId,
                FromSemesterId = currentSemesterId,
                ToSemesterId = targetSemesterId,
                Eligibility = sd.Eligibility,
                IsSelectedForPromotion = selectedLookup.Contains(sd.StudentId) && sd.Eligibility != StudentPromotionEligibility.Excluded,
                Gpa = sd.Gpa,
                Cgpa = sd.Cgpa,
                TotalSubjects = sd.TotalSubjects,
                PassedSubjects = sd.PassedSubjects,
                FailedSubjects = sd.FailedSubjects,
                ResultsFinalized = sd.ResultsFinalized,
                Remarks = sd.Remarks
            });
        }

        _db.SemesterPromotionRequests.Add(req);
        await _db.SaveChangesAsync();

        // Notify Admin users
        var adminUserIds = await _db.UserRoles
            .Join(_db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.Name })
            .Where(x => x.Name == Roles.Admin)
            .Select(x => x.UserId)
            .ToListAsync();

        foreach (var adminId in adminUserIds)
        {
            _db.Notifications.Add(new Notification
            {
                UserId = adminId,
                Category = "Academic",
                Title = $"Semester Promotion Request: {dept.Name}",
                Message = $"HOD {hodUserName} submitted a promotion request for {curSem.Name} -> {tgtSem.Name} ({selectedStudentIds.Count} students selected).",
                Url = $"/Admin/PromotionRequests/Details/{req.Id}"
            });
        }
        await _db.SaveChangesAsync();

        await _audit.LogAsync("SemesterPromotionRequested", "Academic", $"HOD {hodUserName} submitted promotion request #{req.Id} for {dept.Name} ({curSem.Name} -> {tgtSem.Name})", hodUserName);
        return (true, null, req.Id);
    }

    public async Task<(bool Succeeded, string? Error, int PromotedCount)> ApprovePromotionRequestAsync(int requestId, string adminUserId, string adminUserName)
    {
        var req = await _db.SemesterPromotionRequests
            .Include(r => r.Department)
            .Include(r => r.CurrentSemester)
            .Include(r => r.TargetSemester)
            .Include(r => r.AcademicSession)
            .Include(r => r.Students)
                .ThenInclude(ps => ps.Student)
            .FirstOrDefaultAsync(r => r.Id == requestId);

        if (req == null) return (false, "Promotion request not found.", 0);
        if (req.Status != PromotionRequestStatus.Pending)
            return (false, $"This promotion request is already {req.Status}.", 0);

        var toPromote = req.Students
            .Where(s => s.IsSelectedForPromotion && s.Eligibility != StudentPromotionEligibility.Excluded)
            .ToList();

        if (toPromote.Count == 0)
            return (false, "No eligible students are selected for promotion in this request.", 0);

        using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            int promotedCount = 0;
            var nowUtc = DateTime.UtcNow;

            foreach (var ps in toPromote)
            {
                if (ps.Student == null) continue;

                // Check student is not already promoted to or past target semester
                if (ps.Student.SemesterId == req.TargetSemesterId) continue;

                var prevSemesterId = ps.Student.SemesterId ?? req.CurrentSemesterId;

                // 1. Update student's current semester
                ps.Student.SemesterId = req.TargetSemesterId;
                ps.Student.UpdatedAt = nowUtc;
                ps.IsPromoted = true;
                ps.PromotedAt = nowUtc;

                // 2. Add permanent promotion history
                _db.StudentPromotionHistories.Add(new StudentPromotionHistory
                {
                    StudentId = ps.StudentId,
                    FromSemesterId = prevSemesterId,
                    ToSemesterId = req.TargetSemesterId,
                    AcademicSessionId = req.AcademicSessionId,
                    DepartmentId = req.DepartmentId,
                    PromotionRequestId = req.Id,
                    RequestedByUserId = req.RequestedByUserId,
                    RequestedByName = req.RequestedByName,
                    RequestedAt = req.RequestedAt,
                    ApprovedByUserId = adminUserId,
                    ApprovedByName = adminUserName,
                    ApprovedAt = nowUtc,
                    Status = "Promoted",
                    Remarks = ps.Remarks
                });

                // 3. Auto-enroll into target semester subjects if available
                var targetSubjects = await _db.Subjects
                    .Where(sub => sub.CourseId == ps.Student.CourseId && (sub.SemesterId == null || sub.SemesterId == req.TargetSemesterId))
                    .ToListAsync();

                foreach (var sub in targetSubjects)
                {
                    var exists = await _db.Enrollments.AnyAsync(e => e.StudentId == ps.StudentId && e.SubjectId == sub.Id);
                    if (!exists)
                    {
                        _db.Enrollments.Add(new Enrollment
                        {
                            StudentId = ps.StudentId,
                            SubjectId = sub.Id,
                            AcademicSessionId = req.AcademicSessionId,
                            EnrolledOn = DateOnly.FromDateTime(DateTime.Today)
                        });
                    }
                }

                // 4. In-portal notification to student
                if (!string.IsNullOrEmpty(ps.Student.UserId))
                {
                    _db.Notifications.Add(new Notification
                    {
                        UserId = ps.Student.UserId,
                        Category = "Academic",
                        Title = "Semester Promotion Confirmed",
                        Message = $"Congratulations! You have been officially promoted to {req.TargetSemester?.Name ?? "the next semester"}.",
                        Url = "/Student/Dashboard"
                    });
                }

                promotedCount++;
            }

            req.Status = PromotionRequestStatus.Approved;
            req.ReviewedByUserId = adminUserId;
            req.ReviewedByName = adminUserName;
            req.ReviewedAt = nowUtc;
            req.PromotedCount = promotedCount;
            req.UpdatedAt = nowUtc;

            // Notify HOD
            if (!string.IsNullOrEmpty(req.RequestedByUserId))
            {
                _db.Notifications.Add(new Notification
                {
                    UserId = req.RequestedByUserId,
                    Category = "Academic",
                    Title = "Promotion Request Approved",
                    Message = $"Your semester promotion request for {req.Department?.Name} ({req.CurrentSemester?.Name} -> {req.TargetSemester?.Name}) has been approved. {promotedCount} student(s) promoted.",
                    Url = $"/HOD/SemesterPromotion/History"
                });
            }

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            await _audit.LogAsync("SemesterPromotionApproved", "Academic", $"Admin {adminUserName} approved promotion request #{req.Id} ({promotedCount} students promoted)", adminUserName);
            return (true, null, promotedCount);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            return (false, $"Error executing semester promotion: {ex.Message}", 0);
        }
    }

    public async Task<(bool Succeeded, string? Error)> RejectPromotionRequestAsync(int requestId, string rejectionReason, string adminUserId, string adminUserName)
    {
        if (string.IsNullOrWhiteSpace(rejectionReason))
            return (false, "Please provide a mandatory reason for rejecting this promotion request.");

        var req = await _db.SemesterPromotionRequests
            .Include(r => r.Department)
            .Include(r => r.CurrentSemester)
            .Include(r => r.TargetSemester)
            .FirstOrDefaultAsync(r => r.Id == requestId);

        if (req == null) return (false, "Promotion request not found.");
        if (req.Status != PromotionRequestStatus.Pending)
            return (false, $"This request is already {req.Status}.");

        req.Status = PromotionRequestStatus.Rejected;
        req.RejectionReason = rejectionReason.Trim();
        req.ReviewedByUserId = adminUserId;
        req.ReviewedByName = adminUserName;
        req.ReviewedAt = DateTime.UtcNow;
        req.UpdatedAt = DateTime.UtcNow;

        if (!string.IsNullOrEmpty(req.RequestedByUserId))
        {
            _db.Notifications.Add(new Notification
            {
                UserId = req.RequestedByUserId,
                Category = "Academic",
                Title = "Promotion Request Rejected",
                Message = $"Your promotion request for {req.Department?.Name} was rejected by Admin. Reason: {rejectionReason.Trim()}",
                Url = $"/HOD/SemesterPromotion/History"
            });
        }

        await _db.SaveChangesAsync();
        await _audit.LogAsync("SemesterPromotionRejected", "Academic", $"Admin {adminUserName} rejected promotion request #{req.Id}: {rejectionReason.Trim()}", adminUserName);
        return (true, null);
    }

    public async Task<PromotionStatsVm> GetStatsAsync()
    {
        var vm = new PromotionStatsVm
        {
            PendingRequests = await _db.SemesterPromotionRequests.CountAsync(r => r.Status == PromotionRequestStatus.Pending),
            ApprovedRequests = await _db.SemesterPromotionRequests.CountAsync(r => r.Status == PromotionRequestStatus.Approved),
            RejectedRequests = await _db.SemesterPromotionRequests.CountAsync(r => r.Status == PromotionRequestStatus.Rejected),
            TotalStudentsPromoted = await _db.StudentPromotionHistories.CountAsync()
        };

        var deptCounts = await _db.StudentPromotionHistories
            .Include(h => h.Department)
            .GroupBy(h => h.Department != null ? h.Department.Name : "Other")
            .Select(g => new { Dept = g.Key, Count = g.Count() })
            .ToListAsync();

        foreach (var dc in deptCounts)
            vm.DepartmentPromotions[dc.Dept] = dc.Count;

        return vm;
    }
}
