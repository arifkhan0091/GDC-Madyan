using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace CollegeMS.Models;

public class PublicAdmissionInputVm
{
    [Required(ErrorMessage = "Applicant full name is required."), StringLength(120)]
    [Display(Name = "Applicant Full Name")]
    public string ApplicantName { get; set; } = "";

    [Required(ErrorMessage = "Father / Guardian name is required."), StringLength(120)]
    [Display(Name = "Father Name")]
    public string FatherName { get; set; } = "";

    [Required]
    public Gender Gender { get; set; } = Gender.Male;

    [Required(ErrorMessage = "Date of birth is required.")]
    [Display(Name = "Date of Birth")]
    public DateOnly DateOfBirth { get; set; } = new DateOnly(2008, 1, 1);

    [Required(ErrorMessage = "CNIC / Form-B number is required."), StringLength(30)]
    [Display(Name = "CNIC / Form-B Number")]
    public string Cnic { get; set; } = "";

    [Required(ErrorMessage = "Phone number is required."), StringLength(30)]
    [Display(Name = "Mobile / Contact Phone")]
    public string Phone { get; set; } = "";

    [StringLength(30)]
    [Display(Name = "Guardian Phone")]
    public string? GuardianPhone { get; set; }

    [Required(ErrorMessage = "Email address is required."), EmailAddress(ErrorMessage = "Enter a valid email address."), StringLength(120)]
    [Display(Name = "Email Address")]
    public string Email { get; set; } = "";

    [StringLength(80)]
    public string? City { get; set; }

    [StringLength(80)]
    public string? Domicile { get; set; }

    [Required(ErrorMessage = "Postal address is required."), StringLength(500)]
    [Display(Name = "Complete Postal Address")]
    public string Address { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = "Please select the department you are applying for.")]
    [Display(Name = "Department Applying For")]
    public int DepartmentId { get; set; }

    [Display(Name = "Program (Optional)")]
    public int? CourseId { get; set; }

    [Display(Name = "Selected Programs (Multi-Select)")]
    public List<int> SelectedCourseIds { get; set; } = new();

    [Display(Name = "Admission Session Cycle")]
    public int? AdmissionSessionCycleId { get; set; }

    [Display(Name = "Admission Category / Quota")]
    public int? AdmissionCategoryId { get; set; }

    [StringLength(80)]
    [Display(Name = "District")]
    public string? District { get; set; }

    [Display(Name = "Admission Session")]
    public int? AcademicSessionId { get; set; }

    [Range(1, 10000), Display(Name = "Matric Total Marks")]
    public decimal? MatricTotalMarks { get; set; } = 1100;

    [Range(0, 10000), Display(Name = "Matric Obtained Marks")]
    public decimal? MatricObtainedMarks { get; set; }

    [Range(0, 100), Display(Name = "Matric %")]
    public decimal? MatricPercentage { get; set; }

    [Range(1990, 2100), Display(Name = "Matric Passing Year")]
    public int? MatricPassingYear { get; set; } = DateTime.Today.Year - 2;

    [Range(1, 10000), Display(Name = "Intermediate Total Marks")]
    public decimal? InterTotalMarks { get; set; } = 1100;

    [Range(0, 10000), Display(Name = "Intermediate Obtained Marks")]
    public decimal? InterObtainedMarks { get; set; }

    [Range(0, 100), Display(Name = "Intermediate %")]
    public decimal? InterPercentage { get; set; }

    [Range(1990, 2100), Display(Name = "Intermediate Passing Year")]
    public int? InterPassingYear { get; set; } = DateTime.Today.Year;

    [Required(ErrorMessage = "Previous qualification is required (e.g. Matric / F.Sc / FA)."), StringLength(80)]
    [Display(Name = "Previous Qualification")]
    public string PreviousQualification { get; set; } = "";

    [Required(ErrorMessage = "Previous school / college name is required."), StringLength(160)]
    [Display(Name = "Previous Institution")]
    public string PreviousInstitution { get; set; } = "";

    [Required(ErrorMessage = "Board / University is required."), StringLength(120)]
    [Display(Name = "Board / University")]
    public string BoardOrUniversity { get; set; } = "";

    [Required(ErrorMessage = "Passing year is required."), Range(1990, 2100, ErrorMessage = "Enter a valid passing year.")]
    [Display(Name = "Passing Year")]
    public int? PassingYear { get; set; } = DateTime.Today.Year;

    [StringLength(40)]
    [Display(Name = "Previous Exam Roll No")]
    public string? PreviousRollNo { get; set; }

    [Range(1, 10000, ErrorMessage = "Total marks must be greater than zero.")]
    [Display(Name = "Total Marks")]
    public decimal? TotalMarks { get; set; }

    [Range(0, 10000, ErrorMessage = "Obtained marks cannot be negative.")]
    [Display(Name = "Obtained Marks")]
    public decimal? ObtainedMarks { get; set; }

    [Range(0, 100, ErrorMessage = "Percentage must be between 0 and 100.")]
    [Display(Name = "Previous Percentage (%)")]
    public decimal PreviousPercentage { get; set; }

    [StringLength(500)]
    [Display(Name = "Applicant Notes (Optional)")]
    public string? Remarks { get; set; }

    [Display(Name = "Applicant Photograph (JPG / PNG / WEBP)")]
    public IFormFile? PhotoFile { get; set; }

    [Display(Name = "CNIC / Form-B Scan (PDF / JPG / PNG)")]
    public IFormFile? CnicDocumentFile { get; set; }

    [Display(Name = "Result Card / DMC (PDF / JPG / PNG)")]
    public IFormFile? ResultCardFile { get; set; }

    [Display(Name = "Domicile / Character Certificate (PDF / JPG / PNG)")]
    public IFormFile? DomicileFile { get; set; }

    [Display(Name = "Other Supporting Document (Optional)")]
    public IFormFile? OtherDocumentFile { get; set; }
}

public class CorrectionResubmitVm
{
    [Required, StringLength(30)]
    public string ApplicationNo { get; set; } = "";

    [Required, StringLength(64)]
    public string Token { get; set; } = "";

    [Required, StringLength(120)]
    public string ApplicantName { get; set; } = "";

    [Required, StringLength(120)]
    public string FatherName { get; set; } = "";

    public Gender Gender { get; set; } = Gender.Male;

    public DateOnly DateOfBirth { get; set; } = new DateOnly(2005, 1, 1);

    [StringLength(30)]
    public string? Cnic { get; set; }

    [Required, StringLength(30)]
    public string Phone { get; set; } = "";

    [StringLength(30)]
    public string? GuardianPhone { get; set; }

    [EmailAddress, StringLength(120)]
    public string? Email { get; set; }

    [StringLength(80)]
    public string? City { get; set; }

    [StringLength(80)]
    public string? Domicile { get; set; }

    [StringLength(500)]
    public string? Address { get; set; }

    [StringLength(80)]
    public string? PreviousQualification { get; set; }

    [StringLength(160)]
    public string? PreviousInstitution { get; set; }

    [StringLength(120)]
    public string? BoardOrUniversity { get; set; }

    [Range(1990, 2100)]
    public int? PassingYear { get; set; }

    [StringLength(40)]
    public string? PreviousRollNo { get; set; }

    [Range(1, 10000)]
    public decimal? TotalMarks { get; set; }

    [Range(0, 10000)]
    public decimal? ObtainedMarks { get; set; }

    [Range(0, 100)]
    public decimal PreviousPercentage { get; set; }

    [StringLength(500)]
    public string? ApplicantNote { get; set; }

    public IFormFile? PhotoFile { get; set; }
    public IFormFile? CnicDocumentFile { get; set; }
    public IFormFile? ResultCardFile { get; set; }
    public IFormFile? DomicileFile { get; set; }
    public IFormFile? OtherDocumentFile { get; set; }
}

public class PublicAdmissionTrackVm
{
    public string? ApplicationNo { get; set; }
    public string? VerificationValue { get; set; }
    public string? Token { get; set; }
    public bool Searched { get; set; }
    public string? ErrorMessage { get; set; }
    public Admission? Application { get; set; }
    public List<Admission> SiblingApplications { get; set; } = new();
    public List<MeritListEntry> MeritEntries { get; set; } = new();
    public List<AdmissionOffer> Offers { get; set; } = new();
    public List<StudentFee> Invoices { get; set; } = new();
    public List<FeeStructure> ApplicableFeeStructures { get; set; } = new();
    public CorrectionResubmitVm? Correction { get; set; }
}

public class AdmissionStatsVm
{
    public int Total { get; set; }
    public int NewApplications { get; set; }
    public int UnderReview { get; set; }
    public int CorrectionRequested { get; set; }
    public int Approved { get; set; }
    public int Rejected { get; set; }
    public int Enrolled { get; set; }
    public int TotalApprovedIncludingEnrolled => Approved + Enrolled;
    public int OnlineCount { get; set; }
    public int WalkInCount { get; set; }
}

public class AdminAdmissionFilterVm
{
    public string? Q { get; set; }
    public AdmissionStatus? Status { get; set; }
    public ApplicationVerificationStatus? VerificationStatus { get; set; }
    public int? AdmissionCategoryId { get; set; }
    public int? AdmissionSessionCycleId { get; set; }
    public int? DepartmentId { get; set; }
    public int? CourseId { get; set; }
    public int? SessionId { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int Page { get; set; } = 1;
    public string? Category { get; set; } // null=All, "online", "walkin"
    public bool RecycleBin { get; set; }
}

public class AdminAdmissionIndexVm
{
    public AdmissionStatsVm Stats { get; set; } = new();
    public AdminAdmissionFilterVm Filter { get; set; } = new();
    public List<Admission> Items { get; set; } = new();
    public int TotalFiltered { get; set; }
    public int RecycleBinCount { get; set; }
    public int Page { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
    public List<Department> Departments { get; set; } = new();
    public List<Course> Courses { get; set; } = new();
    public List<AcademicSession> Sessions { get; set; } = new();
    public bool IsHodReadOnly { get; set; }
    public string AreaName => IsHodReadOnly ? "HOD" : "Admin";
}

public class AdminEnrollInputVm
{
    public int AdmissionId { get; set; }
    [Display(Name = "Academic Program")]
    public int? CourseId { get; set; }
    [Required(ErrorMessage = "Please select a starting semester.")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select a starting semester.")]
    public int SemesterId { get; set; }
    public int? SectionId { get; set; }
    [Required(ErrorMessage = "Please select an academic session.")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select an academic session.")]
    public int AcademicSessionId { get; set; }
    [StringLength(30)]
    public string? RollNo { get; set; }
    public bool AutoEnrollSubjects { get; set; } = true;
    public List<int> FeeStructureIds { get; set; } = new();
    [StringLength(100)]
    public string? CustomPassword { get; set; }
    [StringLength(1000)]
    public string? AdminNotes { get; set; }
    public bool ApproveAndEnroll { get; set; }
}

public class EnrolledCredentialsFlashVm
{
    public string ApplicationNo { get; set; } = "";
    public string RegistrationNo { get; set; } = "";
    public string UserName { get; set; } = "";
    public string TemporaryPassword { get; set; } = "";
    public string FullName { get; set; } = "";
    public string DepartmentName { get; set; } = "";
    public string CourseName { get; set; } = "";
    public string SemesterName { get; set; } = "";
    public int EnrolledSubjectsCount { get; set; }
    public int GeneratedInvoicesCount { get; set; }
}

public class StudentIntegrationSummaryVm
{
    public Student Student { get; set; } = null!;
    public ApplicationUser? User { get; set; }
    public int EnrollmentCount { get; set; }
    public int FeeInvoiceCount { get; set; }
    public decimal FeeBalance { get; set; }
    public int AttendanceCount { get; set; }
    public int ResultCount { get; set; }
}

public class AdminAdmissionDetailsVm
{
    public Admission Application { get; set; } = null!;
    public List<Course> DepartmentCourses { get; set; } = new();
    public List<Semester> Semesters { get; set; } = new();
    public List<Section> DepartmentSections { get; set; } = new();
    public List<AcademicSession> Sessions { get; set; } = new();
    public List<FeeStructure> ApplicableFeeStructures { get; set; } = new();
    public int MatchingSubjectCount { get; set; }
    public StudentIntegrationSummaryVm? StudentSummary { get; set; }
    public AdminEnrollInputVm EnrollForm { get; set; } = new();
    public List<Admission> SiblingApplications { get; set; } = new();
    public Admission? EnrolledSiblingApplication { get; set; }
    public bool IsAlreadyEnrolledElsewhere => EnrolledSiblingApplication != null;
    public bool IsHodReadOnly { get; set; }
    public bool BankDetailsEnabled { get; set; }
    public EnrolledCredentialsFlashVm? JustEnrolledCredentials { get; set; }
    public string AreaName => IsHodReadOnly ? "HOD" : "Admin";
}

public class ProgramAdmissionToggleVm
{
    public int CourseId { get; set; }
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public string DegreeLevel { get; set; } = "";
    public bool IsAdmissionOpen { get; set; }
    public bool IsEnabledInCycle { get; set; }
    public bool EffectiveOpen => IsAdmissionOpen && IsEnabledInCycle;
}

public class DepartmentAdmissionControlVm
{
    public int DepartmentId { get; set; }
    public string DepartmentName { get; set; } = "";
    public string DepartmentCode { get; set; } = "";
    public bool IsAdmissionOpen { get; set; }
    public List<ProgramAdmissionToggleVm> Programs { get; set; } = new();
    public int OpenProgramCount => Programs.Count(p => p.EffectiveOpen);
}

public record AdmissionServiceResult(
    bool Ok,
    string? Error = null,
    Admission? Admission = null,
    EnrolledCredentialsFlashVm? Credentials = null,
    List<Admission>? AllSubmittedAdmissions = null);
