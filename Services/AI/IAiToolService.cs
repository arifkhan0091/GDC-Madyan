using CollegeMS.Data;
using CollegeMS.Models;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Services.AI;

public interface IAiToolService
{
    // Student tools
    Task<object> GetStudentProfileAsync(int studentId);
    Task<object> GetStudentAcademicSummaryAsync(int studentId);
    Task<object> GetStudentSemesterResultsAsync(int studentId);
    Task<object> GetStudentAttendanceAsync(int studentId);
    Task<object> GetStudentFeeSummaryAsync(int studentId);
    Task<object> GetStudentTimetableAsync(int studentId);
    Task<object> GetStudentUpcomingExamsAsync(int studentId);

    // Teacher tools
    Task<object> GetTeacherScheduleAsync(int teacherId);
    Task<object> GetTeacherAssignedSubjectsAsync(int teacherId);
    Task<object> GetTeacherClassAttendanceSummaryAsync(int teacherId, int? subjectId);
    Task<object> GetTeacherLowAttendanceStudentsAsync(int teacherId, int? subjectId);
    Task<object> GetTeacherSubjectMarksPerformanceAsync(int teacherId, int? subjectId);

    // HOD tools
    Task<object> GetDepartmentOverviewAsync(int departmentId);
    Task<object> GetDepartmentFacultyWorkloadAsync(int departmentId);
    Task<object> GetDepartmentStudentPerformanceAsync(int departmentId);
    Task<object> GetDepartmentAttendanceOverviewAsync(int departmentId);

    // Admin tools
    Task<object> GetCollegeOverviewStatsAsync();
    Task<object> GetAdmissionAnalyticsAsync();
    Task<object> GetFinancialOverviewAsync();
    Task<object> GetCollegeAttendanceAnalyticsAsync();

    // Applicant & Public tools
    Task<object> GetPublicProgramsAndEligibilityAsync(string? query);
    Task<object> GetApplicationStatusByTrackingAsync(string trackingId, string? cnicOrPhone);
    Task<object> GetMeritListInformationAsync(string? programName);
    Task<object> GetRequiredDocumentsInfoAsync();
}

public class AiToolService : IAiToolService
{
    private readonly AppDbContext _db;

    public AiToolService(AppDbContext db)
    {
        _db = db;
    }

    #region Student Tools

    public async Task<object> GetStudentProfileAsync(int studentId)
    {
        var s = await _db.Students
            .Include(x => x.Department)
            .Include(x => x.Course)
            .Include(x => x.Semester)
            .Include(x => x.Section)
            .Include(x => x.AcademicSession)
            .FirstOrDefaultAsync(x => x.Id == studentId);

        if (s == null) return new { error = "Student record not found." };

        return new
        {
            s.FullName,
            s.FatherName,
            s.RollNo,
            s.RegistrationNo,
            Department = s.Department?.Name,
            Program = s.Course?.Name,
            DegreeLevel = s.Course?.DegreeLevel,
            CurrentSemester = s.Semester?.Name,
            Section = s.Section?.Name,
            Session = s.AcademicSession?.Name,
            Status = s.Status.ToString(),
            AdmissionDate = s.AdmissionDate.ToString("yyyy-MM-dd")
        };
    }

    public async Task<object> GetStudentAcademicSummaryAsync(int studentId)
    {
        var results = await _db.Results
            .Include(r => r.Examination)
            .Where(r => r.StudentId == studentId && r.IsPublished)
            .OrderBy(r => r.Examination!.StartDate)
            .ToListAsync();

        var enrollments = await _db.Enrollments
            .Include(e => e.Subject)
            .Where(e => e.StudentId == studentId)
            .Select(e => new { e.Subject!.Name, e.Subject.Code, e.Subject.CreditHours })
            .ToListAsync();

        var latestResult = results.LastOrDefault();

        return new
        {
            CurrentCgpa = latestResult?.Cgpa ?? 0m,
            LatestGpa = latestResult?.Gpa ?? 0m,
            LatestGrade = latestResult?.Grade ?? "N/A",
            TotalExamsPublished = results.Count,
            EnrolledSubjects = enrollments,
            SemesterHistory = results.Select(r => new
            {
                ExamName = r.Examination?.Name,
                r.TotalMarks,
                r.ObtainedMarks,
                r.Percentage,
                r.Gpa,
                r.Cgpa,
                r.Grade,
                r.IsPass
            })
        };
    }

    public async Task<object> GetStudentSemesterResultsAsync(int studentId)
    {
        var marks = await _db.Marks
            .Include(m => m.Subject)
            .Include(m => m.Examination)
            .Where(m => m.StudentId == studentId)
            .OrderBy(m => m.Examination!.StartDate)
            .ToListAsync();

        return marks.Select(m => new
        {
            Exam = m.Examination?.Name,
            Subject = m.Subject?.Name,
            SubjectCode = m.Subject?.Code,
            Presentation = m.PresentationMarks,
            Quiz = m.QuizMarks,
            Assignment = m.AssignmentMarks,
            Midterm = m.MidtermMarks,
            Final = m.FinalMarks,
            TotalMarks = m.TotalMarks,
            ObtainedMarks = m.ObtainedMarks,
            Grade = GradeHelper.Grade(m.TotalMarks > 0 ? (m.ObtainedMarks / m.TotalMarks) * 100 : 0)
        });
    }

    public async Task<object> GetStudentAttendanceAsync(int studentId)
    {
        var attendances = await _db.Attendances
            .Include(a => a.Subject)
            .Where(a => a.StudentId == studentId)
            .ToListAsync();

        var totalLectures = attendances.Count;
        var presentCount = attendances.Count(a => a.Status == AttendanceStatus.Present);
        var absentCount = attendances.Count(a => a.Status == AttendanceStatus.Absent);
        var leaveCount = attendances.Count(a => a.Status == AttendanceStatus.Leave);

        var overallPercentage = totalLectures > 0 ? Math.Round((decimal)presentCount / totalLectures * 100, 1) : 0m;

        var subjectBreakdown = attendances
            .GroupBy(a => a.Subject?.Name ?? "General")
            .Select(g =>
            {
                var subTotal = g.Count();
                var subPresent = g.Count(a => a.Status == AttendanceStatus.Present);
                var subAbsent = g.Count(a => a.Status == AttendanceStatus.Absent);
                var subPct = subTotal > 0 ? Math.Round((decimal)subPresent / subTotal * 100, 1) : 0m;
                return new
                {
                    Subject = g.Key,
                    TotalHeld = subTotal,
                    Attended = subPresent,
                    Missed = subAbsent,
                    Percentage = subPct,
                    IsShortage = subPct < 75m
                };
            }).ToList();

        return new
        {
            OverallPercentage = overallPercentage,
            TotalClassesHeld = totalLectures,
            Present = presentCount,
            Absent = absentCount,
            Leave = leaveCount,
            HasAttendanceShortage = overallPercentage < 75m,
            PolicyNote = "Government of KP Higher Education Department & BISE/University rule requires a minimum of 75% attendance to qualify for examinations.",
            Subjects = subjectBreakdown
        };
    }

    public async Task<object> GetStudentFeeSummaryAsync(int studentId)
    {
        var fees = await _db.StudentFees
            .Include(f => f.FeeStructure)
            .Include(f => f.Payments)
            .Where(f => f.StudentId == studentId)
            .OrderByDescending(f => f.DueDate)
            .ToListAsync();

        var totalBilled = fees.Sum(f => f.NetAmount);
        var totalPaid = fees.Sum(f => f.PaidAmount);
        var outstandingBalance = fees.Sum(f => f.Balance);

        return new
        {
            TotalBilled = totalBilled,
            TotalPaid = totalPaid,
            OutstandingBalance = outstandingBalance,
            HasPendingDues = outstandingBalance > 0,
            Invoices = fees.Select(f => new
            {
                f.InvoiceNo,
                FeeType = f.FeeStructure?.Name,
                DueDate = f.DueDate.ToString("yyyy-MM-dd"),
                Amount = f.Amount,
                Discount = f.Discount,
                NetAmount = f.NetAmount,
                PaidAmount = f.PaidAmount,
                Balance = f.Balance,
                Status = f.Status.ToString()
            })
        };
    }

    public async Task<object> GetStudentTimetableAsync(int studentId)
    {
        var student = await _db.Students.FirstOrDefaultAsync(s => s.Id == studentId);
        if (student == null) return new { error = "Student not found." };

        var timetableQuery = _db.Timetables
            .Include(t => t.Subject)
            .Include(t => t.Teacher)
            .Include(t => t.Classroom)
            .AsQueryable();

        if (student.SectionId.HasValue)
        {
            timetableQuery = timetableQuery.Where(t => t.SectionId == student.SectionId);
        }
        else if (student.SemesterId.HasValue)
        {
            timetableQuery = timetableQuery.Where(t => t.Subject!.SemesterId == student.SemesterId);
        }

        var timetable = await timetableQuery
            .OrderBy(t => t.Day)
            .ThenBy(t => t.Period)
            .ToListAsync();

        return timetable.Select(t => new
        {
            Day = t.Day.ToString(),
            Period = t.Period,
            Time = $"{t.StartTime:HH\\:mm} - {t.EndTime:HH\\:mm}",
            Subject = t.Subject?.Name,
            SubjectCode = t.Subject?.Code,
            Teacher = t.Teacher?.FullName,
            Classroom = t.Classroom?.Name
        });
    }

    public async Task<object> GetStudentUpcomingExamsAsync(int studentId)
    {
        var student = await _db.Students.FirstOrDefaultAsync(s => s.Id == studentId);
        if (student == null) return new { error = "Student not found." };

        var today = DateOnly.FromDateTime(DateTime.Today);

        var schedules = await _db.ExamSchedules
            .Include(es => es.Examination)
            .Include(es => es.Subject)
            .Include(es => es.Classroom)
            .Where(es => (es.Subject!.SemesterId == student.SemesterId || es.Examination!.CourseId == student.CourseId) && es.Date >= today)
            .OrderBy(es => es.Date)
            .ThenBy(es => es.StartTime)
            .Take(10)
            .ToListAsync();

        return schedules.Select(s => new
        {
            ExamName = s.Examination?.Name,
            Subject = s.Subject?.Name,
            Date = s.Date.ToString("yyyy-MM-dd"),
            Day = s.Date.DayOfWeek.ToString(),
            Time = $"{s.StartTime:HH\\:mm} - {s.EndTime:HH\\:mm}",
            Classroom = s.Classroom?.Name,
            TotalMarks = s.TotalMarks
        });
    }

    #endregion

    #region Teacher Tools

    public async Task<object> GetTeacherScheduleAsync(int teacherId)
    {
        var timetable = await _db.Timetables
            .Include(t => t.Subject)
            .Include(t => t.Section)
            .Include(t => t.Classroom)
            .Where(t => t.TeacherId == teacherId)
            .OrderBy(t => t.Day)
            .ThenBy(t => t.Period)
            .ToListAsync();

        return timetable.Select(t => new
        {
            Day = t.Day.ToString(),
            Period = t.Period,
            Time = $"{t.StartTime:HH\\:mm} - {t.EndTime:HH\\:mm}",
            Subject = t.Subject?.Name,
            Section = t.Section?.Name,
            Classroom = t.Classroom?.Name
        });
    }

    public async Task<object> GetTeacherAssignedSubjectsAsync(int teacherId)
    {
        var subjects = await _db.Subjects
            .Include(s => s.Course)
            .Include(s => s.Semester)
            .Where(s => s.TeacherId == teacherId)
            .ToListAsync();

        return subjects.Select(s => new
        {
            s.Id,
            s.Name,
            s.Code,
            s.CreditHours,
            Program = s.Course?.Name,
            Semester = s.Semester?.Name
        });
    }

    public async Task<object> GetTeacherClassAttendanceSummaryAsync(int teacherId, int? subjectId)
    {
        var query = _db.Attendances
            .Include(a => a.Subject)
            .Where(a => a.MarkedByTeacherId == teacherId || a.Subject!.TeacherId == teacherId);

        if (subjectId.HasValue)
            query = query.Where(a => a.SubjectId == subjectId.Value);

        var list = await query.ToListAsync();
        var total = list.Count;
        var present = list.Count(a => a.Status == AttendanceStatus.Present);
        var absent = list.Count(a => a.Status == AttendanceStatus.Absent);

        return new
        {
            TotalMarkedRecords = total,
            Present = present,
            Absent = absent,
            AverageAttendancePercentage = total > 0 ? Math.Round((decimal)present / total * 100, 1) : 0m
        };
    }

    public async Task<object> GetTeacherLowAttendanceStudentsAsync(int teacherId, int? subjectId)
    {
        var query = _db.Attendances
            .Include(a => a.Student)
            .Include(a => a.Subject)
            .Where(a => a.MarkedByTeacherId == teacherId || a.Subject!.TeacherId == teacherId);

        if (subjectId.HasValue)
            query = query.Where(a => a.SubjectId == subjectId.Value);

        var list = await query.ToListAsync();

        var grouped = list.GroupBy(a => a.Student)
            .Where(g => g.Key != null)
            .Select(g =>
            {
                var s = g.Key!;
                var total = g.Count();
                var p = g.Count(a => a.Status == AttendanceStatus.Present);
                var pct = total > 0 ? Math.Round((decimal)p / total * 100, 1) : 0m;
                return new
                {
                    s.FullName,
                    s.RollNo,
                    s.RegistrationNo,
                    TotalLectures = total,
                    Attended = p,
                    Percentage = pct
                };
            })
            .Where(x => x.Percentage < 75m)
            .OrderBy(x => x.Percentage)
            .Take(20)
            .ToList();

        return grouped;
    }

    public async Task<object> GetTeacherSubjectMarksPerformanceAsync(int teacherId, int? subjectId)
    {
        var query = _db.Marks
            .Include(m => m.Subject)
            .Where(m => m.Subject!.TeacherId == teacherId);

        if (subjectId.HasValue)
            query = query.Where(m => m.SubjectId == subjectId.Value);

        var marks = await query.ToListAsync();
        if (marks.Count == 0) return new { message = "No marks records found for this teacher/subject." };

        var count = marks.Count;
        var avgObtained = marks.Average(m => m.ObtainedMarks);
        var passCount = marks.Count(m => m.ObtainedMarks >= (m.TotalMarks * 0.4m));

        return new
        {
            TotalStudentsEvaluated = count,
            PassCount = passCount,
            PassPercentage = Math.Round((decimal)passCount / count * 100, 1),
            AverageMarks = Math.Round(avgObtained, 2)
        };
    }

    #endregion

    #region HOD Tools

    public async Task<object> GetDepartmentOverviewAsync(int departmentId)
    {
        var dept = await _db.Departments
            .Include(d => d.HodTeacher)
            .FirstOrDefaultAsync(d => d.Id == departmentId);

        if (dept == null) return new { error = "Department not found." };

        var totalTeachers = await _db.Teachers.CountAsync(t => t.DepartmentId == departmentId);
        var totalStudents = await _db.Students.CountAsync(s => s.DepartmentId == departmentId && s.Status == PersonStatus.Active);
        var courses = await _db.Courses.Where(c => c.DepartmentId == departmentId && c.IsActive).Select(c => c.Name).ToListAsync();

        return new
        {
            DepartmentName = dept.Name,
            dept.Code,
            HOD = dept.HodTeacher?.FullName,
            ActiveStudentsCount = totalStudents,
            FacultyMembersCount = totalTeachers,
            OfferedPrograms = courses
        };
    }

    public async Task<object> GetDepartmentFacultyWorkloadAsync(int departmentId)
    {
        var teachers = await _db.Teachers
            .Where(t => t.DepartmentId == departmentId && t.Status == PersonStatus.Active)
            .ToListAsync();

        var teacherIds = teachers.Select(t => t.Id).ToList();

        var timetables = await _db.Timetables
            .Include(t => t.Subject)
            .Where(t => teacherIds.Contains(t.TeacherId))
            .ToListAsync();

        return teachers.Select(t =>
        {
            var tClasses = timetables.Where(x => x.TeacherId == t.Id).ToList();
            var subjects = tClasses.Select(x => x.Subject?.Name).Distinct().Where(n => n != null).ToList();
            return new
            {
                t.FullName,
                t.Designation,
                WeeklyPeriodsCount = tClasses.Count,
                SubjectsTaught = subjects
            };
        });
    }

    public async Task<object> GetDepartmentStudentPerformanceAsync(int departmentId)
    {
        var results = await _db.Results
            .Include(r => r.Student)
            .Where(r => r.Student!.DepartmentId == departmentId && r.IsPublished)
            .ToListAsync();

        if (results.Count == 0) return new { message = "No published exam results found for this department." };

        var total = results.Count;
        var passed = results.Count(r => r.IsPass);
        var avgGpa = results.Average(r => r.Gpa);
        var avgCgpa = results.Average(r => r.Cgpa);

        return new
        {
            TotalResults = total,
            PassedCount = passed,
            PassPercentage = Math.Round((decimal)passed / total * 100, 1),
            AverageGPA = Math.Round(avgGpa, 2),
            AverageCGPA = Math.Round(avgCgpa, 2)
        };
    }

    public async Task<object> GetDepartmentAttendanceOverviewAsync(int departmentId)
    {
        var list = await _db.Attendances
            .Include(a => a.Student)
            .Where(a => a.Student!.DepartmentId == departmentId)
            .ToListAsync();

        var total = list.Count;
        var present = list.Count(a => a.Status == AttendanceStatus.Present);

        return new
        {
            TotalRecordedAttendances = total,
            PresentCount = present,
            AbsentCount = total - present,
            DepartmentAttendancePercentage = total > 0 ? Math.Round((decimal)present / total * 100, 1) : 0m
        };
    }

    #endregion

    #region Admin Tools

    public async Task<object> GetCollegeOverviewStatsAsync()
    {
        var totalStudents = await _db.Students.CountAsync(s => s.Status == PersonStatus.Active);
        var totalFaculty = await _db.Teachers.CountAsync(t => t.Status == PersonStatus.Active);
        var totalDepartments = await _db.Departments.CountAsync(d => d.IsActive);
        var totalCourses = await _db.Courses.CountAsync(c => c.IsActive);
        var pendingAdmissions = await _db.Admissions.CountAsync(a => a.Status == AdmissionStatus.Pending);

        return new
        {
            TotalActiveStudents = totalStudents,
            TotalFacultyMembers = totalFaculty,
            TotalDepartments = totalDepartments,
            TotalAcademicPrograms = totalCourses,
            PendingAdmissionsCount = pendingAdmissions
        };
    }

    public async Task<object> GetAdmissionAnalyticsAsync()
    {
        var admissions = await _db.Admissions.Include(a => a.Course).ToListAsync();

        var total = admissions.Count;
        var statusCounts = admissions.GroupBy(a => a.Status.ToString())
            .ToDictionary(g => g.Key, g => g.Count());

        var byProgram = admissions.GroupBy(a => a.Course?.Name ?? "Unassigned")
            .Select(g => new { Program = g.Key, Total = g.Count() })
            .OrderByDescending(x => x.Total)
            .Take(5)
            .ToList();

        return new
        {
            TotalApplications = total,
            StatusBreakdown = statusCounts,
            TopPrograms = byProgram
        };
    }

    public async Task<object> GetFinancialOverviewAsync()
    {
        var fees = await _db.StudentFees.Include(f => f.Payments).ToListAsync();

        var totalBilled = fees.Sum(f => f.NetAmount);
        var totalPaid = fees.Sum(f => f.PaidAmount);
        var balance = fees.Sum(f => f.Balance);

        return new
        {
            TotalBilledAmount = totalBilled,
            TotalCollectedAmount = totalPaid,
            TotalOutstandingAmount = balance,
            CollectionRatePercentage = totalBilled > 0 ? Math.Round(totalPaid / totalBilled * 100, 1) : 0m
        };
    }

    public async Task<object> GetCollegeAttendanceAnalyticsAsync()
    {
        var attendances = await _db.Attendances.ToListAsync();
        var total = attendances.Count;
        var present = attendances.Count(a => a.Status == AttendanceStatus.Present);

        return new
        {
            TotalRecordedAttendances = total,
            PresentCount = present,
            AbsentCount = total - present,
            CollegeWideAttendanceRate = total > 0 ? Math.Round((decimal)present / total * 100, 1) : 0m
        };
    }

    #endregion

    #region Applicant Tools

    public async Task<object> GetPublicProgramsAndEligibilityAsync(string? query)
    {
        var q = _db.Courses.Include(c => c.Department).Where(c => c.IsActive && c.IsAdmissionOpen);

        if (!string.IsNullOrWhiteSpace(query))
        {
            var qLower = query.ToLower();
            q = q.Where(c => c.Name.ToLower().Contains(qLower) || c.Code.ToLower().Contains(qLower) || c.Department!.Name.ToLower().Contains(qLower));
        }

        var list = await q.OrderBy(c => c.DegreeLevel).ThenBy(c => c.Name).ToListAsync();

        return list.Select(c => new
        {
            ProgramName = c.Name,
            c.Code,
            c.DegreeLevel,
            Duration = $"{c.DurationYears} Years ({c.TotalSemesters} Semesters)",
            CreditHours = c.TotalCreditHours,
            Department = c.Department?.Name,
            Eligibility = c.EligibilityCriteria ?? "HSSC / Intermediate or equivalent with minimum 45% marks as per University of Swat / BISE Swat criteria.",
            SpecificRequirements = c.AdmissionRequirements
        });
    }

    public async Task<object> GetApplicationStatusByTrackingAsync(string trackingId, string? cnicOrPhone)
    {
        if (string.IsNullOrWhiteSpace(trackingId))
            return new { error = "Please provide an Admission Tracking ID (e.g., ADM-2026-XXXX)." };

        var adm = await _db.Admissions
            .Include(a => a.Course)
            .Include(a => a.Department)
            .Include(a => a.Documents)
            .FirstOrDefaultAsync(a => a.TrackingId == trackingId.Trim() || a.ApplicationNo == trackingId.Trim());

        if (adm == null)
            return new { error = $"No admission application found with Tracking ID or Application No '{trackingId}'." };

        // Verification if cnic or phone supplied
        if (!string.IsNullOrWhiteSpace(cnicOrPhone))
        {
            var cleanInput = cnicOrPhone.Replace("-", "").Trim();
            var admCnic = (adm.Cnic ?? "").Replace("-", "").Trim();
            var admPhone = (adm.Phone ?? "").Replace("-", "").Trim();

            if (!admCnic.Contains(cleanInput) && !admPhone.Contains(cleanInput))
            {
                return new { error = "Verification failed: Provided CNIC or phone does not match this Tracking ID record." };
            }
        }

        return new
        {
            adm.ApplicationNo,
            adm.TrackingId,
            adm.ApplicantName,
            adm.FatherName,
            Program = adm.Course?.Name,
            Department = adm.Department?.Name,
            AppliedOn = adm.AppliedOn.ToString("yyyy-MM-dd"),
            Status = adm.Status.ToString(),
            MeritScore = adm.MeritScore,
            VerificationStatus = adm.VerificationStatus.ToString(),
            UploadedDocumentsCount = adm.Documents.Count,
            VerifiedDocumentsCount = adm.Documents.Count(d => d.IsVerified),
            CorrectionNotes = adm.CorrectionNotes,
            RejectionReason = adm.RejectionReason
        };
    }

    public async Task<object> GetMeritListInformationAsync(string? programName)
    {
        var query = _db.MeritListRounds
            .Include(r => r.Course)
            .Where(r => r.Status == MeritRoundStatus.Published);

        if (!string.IsNullOrWhiteSpace(programName))
        {
            var pLower = programName.ToLower();
            query = query.Where(r => r.Course!.Name.ToLower().Contains(pLower) || r.Course.Code.ToLower().Contains(pLower));
        }

        var rounds = await query
            .OrderByDescending(r => r.PublishedAt)
            .Take(5)
            .ToListAsync();

        return rounds.Select(r => new
        {
            Program = r.Course?.Name,
            RoundNumber = r.RoundNumber,
            PublishedDate = r.PublishedAt?.ToString("yyyy-MM-dd"),
            FeePaymentDeadline = r.FeeSubmissionDeadline?.ToString("yyyy-MM-dd"),
            OfferExpiryDate = r.OfferExpiryDate?.ToString("yyyy-MM-dd"),
            CutoffPercentage = r.CutoffPercentage,
            Status = r.Status.ToString()
        });
    }

    public Task<object> GetRequiredDocumentsInfoAsync()
    {
        object docs = new
        {
            MandatoryDocuments = new[]
            {
                "Original & Attested Copies of SSC / Matric Result Card and Certificate",
                "Original & Attested Copies of HSSC / Intermediate DMC (for BS candidates)",
                "Applicant CNIC or Form-B copy",
                "Father's / Guardian's CNIC copy",
                "Original Domicile Certificate (Swat / Malakand Division)",
                "Character Certificate from the institution last attended",
                "Recent Passport-size photographs with blue/white background (4 copies)"
            },
            SubmissionGuidelines = "Scan documents in clear PDF or JPG format before uploading. Original documents must be presented at the time of interview and document verification."
        };

        return Task.FromResult(docs);
    }

    #endregion
}
