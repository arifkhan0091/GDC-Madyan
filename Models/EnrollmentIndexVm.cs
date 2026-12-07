using CollegeMS.Models;

namespace CollegeMS.ViewModels;

public class EnrollmentItemVm
{
    public int Id { get; set; }
    public int SubjectId { get; set; }
    public string SubjectCode { get; set; } = "";
    public string SubjectName { get; set; } = "";
    public int? SemesterNumber { get; set; }
    public string SemesterName { get; set; } = "General";
    public string SessionName { get; set; } = "-";
    public DateOnly EnrolledOn { get; set; }
}

public class StudentEnrollmentGroupVm
{
    public int StudentId { get; set; }
    public string FullName { get; set; } = "";
    public string? FatherName { get; set; }
    public string? RollNo { get; set; }
    public string? RegistrationNo { get; set; }
    public PersonStatus Status { get; set; }
    public string DepartmentName { get; set; } = "-";
    public string CourseName { get; set; } = "-";
    public string SemesterName { get; set; } = "-";
    public string SessionName { get; set; } = "-";
    public List<EnrollmentItemVm> Subjects { get; set; } = new();
}

public class EnrollmentGroupedIndexVm
{
    public string? Q { get; set; }
    public int? DepartmentId { get; set; }
    public int? CourseId { get; set; }
    public int? SemesterId { get; set; }
    public int? AcademicSessionId { get; set; }
    public int? SubjectId { get; set; }
    public int? StudentId { get; set; }

    public int Page { get; set; } = 1;
    public int Pages { get; set; } = 1;
    public int LoadedPages { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int TotalStudents { get; set; }
    public int TotalEnrollments { get; set; }
    public int OrphanCount { get; set; }
    public int RecycleBinCount { get; set; }

    public List<StudentEnrollmentGroupVm> Groups { get; set; } = new();
    public List<Department> Departments { get; set; } = new();
    public List<Course> Courses { get; set; } = new();
    public List<Semester> Semesters { get; set; } = new();
    public List<AcademicSession> Sessions { get; set; } = new();
    public List<Subject> Subjects { get; set; } = new();
}
