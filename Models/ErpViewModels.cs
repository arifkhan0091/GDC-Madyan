namespace CollegeMS.Models;

public class DepartmentCourseStatRow
{
    public Course Course { get; set; } = null!;
    public int SubjectCount { get; set; }
    public int ActiveStudentCount { get; set; }
    public int PendingAdmissionsCount { get; set; }
}

public class DepartmentDetailsVm
{
    public Department Department { get; set; } = null!;
    public int ActiveTeacherCount { get; set; }
    public int TotalTeacherCount { get; set; }
    public int ActiveStudentCount { get; set; }
    public int GraduatedStudentCount { get; set; }
    public int SuspendedOrStruckOffCount { get; set; }
    public int TotalStudentCount { get; set; }
    public int SubjectCount { get; set; }
    public AdmissionStatsVm AdmissionStats { get; set; } = new();
    public List<DepartmentCourseStatRow> Courses { get; set; } = new();
    public List<Teacher> Teachers { get; set; } = new();
    public List<Subject> Subjects { get; set; } = new();
}

public class StudentSubjectAttendanceRow
{
    public string SubjectCode { get; set; } = "";
    public string SubjectName { get; set; } = "";
    public int Present { get; set; }
    public int Absent { get; set; }
    public int Leave { get; set; }
    public int Total => Present + Absent + Leave;
    public double Percentage => Total == 0 ? 0 : Math.Round(100.0 * Present / Total, 1);
}

public class Student360Vm
{
    public Student Student { get; set; } = null!;
    public ApplicationUser? User { get; set; }
    public Admission? LinkedAdmission { get; set; }
    public List<Enrollment> Enrollments { get; set; } = new();
    public List<StudentSubjectAttendanceRow> AttendanceBySubject { get; set; } = new();
    public List<Result> Results { get; set; } = new();
    public List<Mark> Marks { get; set; } = new();
    public List<StudentFee> Invoices { get; set; } = new();
    public List<Payment> Payments { get; set; } = new();
    public List<StudentStatusHistory> StatusHistories { get; set; } = new();
    public string AreaName { get; set; } = "Admin";
    public bool CanEdit { get; set; } = true;
}
