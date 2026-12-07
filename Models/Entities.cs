using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Identity;

namespace CollegeMS.Models;

public static class Roles
{
    public const string Admin = "Admin";
    public const string HOD = "HOD";
    public const string Teacher = "Teacher";
    public const string Student = "Student";
    public const string Accountant = "Accountant";
    public static readonly string[] All = { Admin, HOD, Teacher, Student, Accountant };
    public static readonly string[] SignUpRoles = { Student, Teacher, HOD, Accountant };
    public const string Staff = Admin;
}

public interface IHasLabel { string Label { get; } }

public abstract class BaseEntity
{
    [Key, ScaffoldColumn(false)] public int Id { get; set; }
    [ScaffoldColumn(false)] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    [ScaffoldColumn(false)] public DateTime? UpdatedAt { get; set; }
    [ScaffoldColumn(false)] public bool IsDeleted { get; set; }
    [ScaffoldColumn(false)] public DateTime? DeletedAt { get; set; }
}

public class ApplicationUser : IdentityUser
{
    [StringLength(120)] public string FullName { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public bool IsApproved { get; set; } = true;
    [StringLength(50)] public string? RequestedRole { get; set; }
    public DateTime? ApprovedAt { get; set; }
    [StringLength(100)] public string? ApprovedByUserId { get; set; }
    [StringLength(255)] public string? RejectionReason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }
    // Forgot-password self-service
    [StringLength(128)] public string? PasswordResetToken { get; set; }
    public DateTime? PasswordResetTokenExpiry { get; set; }
}

// ---------- Enums ----------
public enum Gender { Male, Female, Other }
public enum PersonStatus
{
    Active,
    [Display(Name = "Struck Off (10+ Days Absent)")] StruckOff,
    Inactive,
    Graduated,
    Suspended,
    OnLeave,
    Resigned
}
public enum AdmissionStatus
{
    [Display(Name = "New")] Pending,
    [Display(Name = "Under Review")] UnderReview,
    [Display(Name = "Correction Requested")] CorrectionRequested,
    [Display(Name = "Approved")] Approved,
    [Display(Name = "Rejected")] Rejected,
    [Display(Name = "Enrolled")] Enrolled,
    [Display(Name = "Selected")] Selected,
    [Display(Name = "Waiting")] Waiting,
    [Display(Name = "Not Selected")] NotSelected,
    [Display(Name = "Offer Accepted")] OfferAccepted,
    [Display(Name = "Fee Pending")] FeePending,
    [Display(Name = "Admission Cancelled")] AdmissionCancelled
}
public enum AdmissionDocumentType
{
    [Display(Name = "Applicant Photograph")] Photo,
    [Display(Name = "CNIC / Form-B")] CnicOrFormB,
    [Display(Name = "Result Card / DMC")] ResultCardDmc,
    [Display(Name = "Domicile Certificate")] Domicile,
    [Display(Name = "Character Certificate")] CharacterCertificate,
    [Display(Name = "Other Document")] Other
}
public enum AttendanceStatus { Present, Absent, Leave }
public enum FeeFrequency { OneTime, Monthly, Semester, Annual }
public enum FeeStatus { Unpaid, Partial, Paid }
public enum PaymentMethod { Cash, BankTransfer, Cheque, Online }
public enum ExamType { Midterm, Final, Quiz, Annual, Supplementary }
public enum Audience
{
    [Display(Name = "All (Students, Teachers, HOD & Staff)")] Everyone,
    [Display(Name = "Students Only")] Students,
    [Display(Name = "Teachers Only")] Teachers,
    [Display(Name = "HOD (Heads of Department) Only")] HOD,
    [Display(Name = "Teachers & HOD")] TeachersAndHOD,
    [Display(Name = "Admin & Accountant (Staff)")] Staff
}
public enum SectionType { Hero, Slider, Text, Message, Stats, Cards, Departments, News, Events, Gallery, CallToAction }
public enum PageType { Content, Departments, Programs, Faculty, Gallery, News, Contact, Admission }
public enum MenuLocation { Header, Footer }

// ---------- Academic structure ----------
public class Department : BaseEntity, IHasLabel
{
    [Required, StringLength(120)] public string Name { get; set; } = "";
    [Required, StringLength(20)] public string Code { get; set; } = "";
    [DataType(DataType.MultilineText)] public string? Description { get; set; }
    [Display(Name = "Head of Department")] public int? HodTeacherId { get; set; }
    public Teacher? HodTeacher { get; set; }
    [Display(Name = "Image"), DataType(DataType.Upload)] public string? ImageUrl { get; set; }
    [Display(Name = "Active Department")] public bool IsActive { get; set; } = true;
    [ScaffoldColumn(false), Display(Name = "Admissions Open")] public bool IsAdmissionOpen { get; set; } = true;
    public string Label => Name;
}

public class AcademicSession : BaseEntity, IHasLabel
{
    [Required, StringLength(60), Display(Name = "Session Name")] public string Name { get; set; } = "";
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    [Display(Name = "Current Session")] public bool IsCurrent { get; set; }
    [Display(Name = "Active / Enabled")] public bool IsActive { get; set; } = true;
    public string Label => Name;
}

public class Semester : BaseEntity, IHasLabel
{
    [Required, StringLength(60)] public string Name { get; set; } = "";
    [Range(1, 12)] public int Number { get; set; } = 1;
    public int? AcademicSessionId { get; set; }
    public AcademicSession? AcademicSession { get; set; }
    [Display(Name = "Current Semester")] public bool IsCurrent { get; set; }
    public string Label => Name;
}

public class Section : BaseEntity, IHasLabel
{
    [Required, StringLength(40)] public string Name { get; set; } = "";
    public int DepartmentId { get; set; }
    public Department? Department { get; set; }
    public int? SemesterId { get; set; }
    public Semester? Semester { get; set; }
    [Range(1, 500)] public int Capacity { get; set; } = 50;
    public string Label => Department?.Code != null ? $"{Name} ({Department.Code})" : Name;
}

public class Course : BaseEntity, IHasLabel
{
    [Required, StringLength(120), Display(Name = "Program / Course Name (e.g. BS Urdu, BSCS, F.Sc)")] public string Name { get; set; } = "";
    [Required, StringLength(20), Display(Name = "Program Code (e.g. BSURD, BSCS)")] public string Code { get; set; } = "";
    [Display(Name = "Department")] public int DepartmentId { get; set; }
    public Department? Department { get; set; }
    [NotMapped, StringLength(120), Display(Name = "Or Create New Department (e.g. Urdu, Pashto - leave blank if selected above)")] public string? NewDepartmentName { get; set; }
    [Range(1, 8), Display(Name = "Duration (Years)")] public int DurationYears { get; set; } = 4;
    [StringLength(40), Display(Name = "Degree Level")] public string DegreeLevel { get; set; } = "BS";
    [Range(1, 16), Display(Name = "Total Semesters")] public int TotalSemesters { get; set; } = 8;
    [Range(0, 300), Display(Name = "Credit Hours")] public int TotalCreditHours { get; set; } = 130;
    [StringLength(1000), DataType(DataType.MultilineText), Display(Name = "Eligibility Criteria")] public string? EligibilityCriteria { get; set; }
    [StringLength(1000), DataType(DataType.MultilineText), Display(Name = "Program-Specific Admission Requirements")] public string? AdmissionRequirements { get; set; }
    [ScaffoldColumn(false), Display(Name = "Admissions Available")] public bool IsAdmissionOpen { get; set; } = true;
    [Display(Name = "Archived")] public bool IsArchived { get; set; } = false;
    [Display(Name = "Status (Enabled)")] public bool IsActive { get; set; } = true;
    [ScaffoldColumn(false), Display(Name = "Show on Homepage")] public bool ShowOnHomepage { get; set; } = true;
    [ScaffoldColumn(false), Range(1, 999), Display(Name = "Homepage Order (1 = First)")] public int HomepageOrder { get; set; } = 1;
    [DataType(DataType.MultilineText)] public string? Description { get; set; }
    public string Label => $"{Name}";
}

public class Subject : BaseEntity, IHasLabel
{
    [Required, StringLength(120)] public string Name { get; set; } = "";
    [Required, StringLength(20)] public string Code { get; set; } = "";
    [Range(0, 12), Display(Name = "Credit Hours")] public int CreditHours { get; set; } = 3;
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public int? SemesterId { get; set; }
    public Semester? Semester { get; set; }
    [Display(Name = "Assigned Teacher")] public int? TeacherId { get; set; }
    public Teacher? Teacher { get; set; }
    [DataType(DataType.MultilineText)] public string? Description { get; set; }
    public string Label => $"{Code} - {Name}";
}

public class Classroom : BaseEntity, IHasLabel
{
    [Required, StringLength(60)] public string Name { get; set; } = "";
    [StringLength(60)] public string? Building { get; set; }
    [Range(1, 1000)] public int Capacity { get; set; } = 40;
    public string Label => Name;
}

// ---------- People ----------
public class Teacher : BaseEntity, IHasLabel
{
    [ScaffoldColumn(false)] public string? UserId { get; set; }
    public ApplicationUser? User { get; set; }
    [StringLength(30), Display(Name = "Teacher ID (auto if empty)")] public string? TeacherCode { get; set; }
    [Required, StringLength(120), Display(Name = "Full Name")] public string FullName { get; set; } = "";
    [Required, EmailAddress, StringLength(120)] public string Email { get; set; } = "";
    [StringLength(30)] public string? Phone { get; set; }
    public Gender Gender { get; set; }
    [StringLength(30)] public string? Cnic { get; set; }
    [StringLength(200)] public string? Qualification { get; set; }
    [Range(0, 60), Display(Name = "Experience (Years)")] public int ExperienceYears { get; set; }
    [StringLength(80)] public string? Designation { get; set; }
    public int DepartmentId { get; set; }
    public Department? Department { get; set; }
    [ScaffoldColumn(false), StringLength(200)] public string? AdditionalDepartmentIds { get; set; }
    public DateOnly JoinDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public PersonStatus Status { get; set; } = PersonStatus.Active;
    [DataType(DataType.MultilineText)] public string? Address { get; set; }
    [Display(Name = "Photo"), DataType(DataType.Upload)] public string? Photo { get; set; }
    [Display(Name = "Show in Public Gallery")] public bool ShowInGallery { get; set; } = true;
    [NotMapped, DataType(DataType.Password), StringLength(100), Display(Name = "Portal Login Password (Optional)")] public string? InitialPassword { get; set; }
    public string Label => FullName;
}

public class Student : BaseEntity, IHasLabel
{
    [ScaffoldColumn(false)] public string? UserId { get; set; }
    public ApplicationUser? User { get; set; }
    [StringLength(30), Display(Name = "Roll No")] public string? RollNo { get; set; }
    [StringLength(30), Display(Name = "Registration No (auto if empty)")] public string? RegistrationNo { get; set; }
    [StringLength(40), Display(Name = "Student Unique ID")] public string? StudentUniqueId { get; set; }
    [StringLength(40), Display(Name = "Admission Tracking ID")] public string? AdmissionTrackingId { get; set; }
    [StringLength(30), Display(Name = "Admission Ref")] public string? AdmissionRefNo { get; set; }
    [Required, StringLength(120), Display(Name = "Full Name")] public string FullName { get; set; } = "";
    [Required, StringLength(120), Display(Name = "Father Name")] public string FatherName { get; set; } = "";
    public Gender Gender { get; set; }
    [Display(Name = "Date of Birth")] public DateOnly DateOfBirth { get; set; } = new DateOnly(2005, 1, 1);
    [StringLength(30)] public string? Cnic { get; set; }
    [StringLength(30)] public string? Phone { get; set; }
    [EmailAddress, StringLength(120)] public string? Email { get; set; }
    [DataType(DataType.MultilineText)] public string? Address { get; set; }
    public int DepartmentId { get; set; }
    public Department? Department { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public int? SemesterId { get; set; }
    public Semester? Semester { get; set; }
    [ScaffoldColumn(false)] public int? SectionId { get; set; }
    public Section? Section { get; set; }
    [Display(Name = "Academic Session")] public int? AcademicSessionId { get; set; }
    public AcademicSession? AcademicSession { get; set; }
    [NotMapped, StringLength(60), Display(Name = "Or Create New Academic Session (e.g. 2023-2027)")] public string? NewSessionName { get; set; }
    public DateOnly AdmissionDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public PersonStatus Status { get; set; } = PersonStatus.Active;
    [Display(Name = "Photograph"), DataType(DataType.Upload)] public string? Photo { get; set; }
    [Display(Name = "Documents"), DataType(DataType.Upload)] public string? DocumentPath { get; set; }
    // Portal credential tracking
    [ScaffoldColumn(false)] public DateTime? FirstPortalLoginAt { get; set; }
    [ScaffoldColumn(false)] public DateTime? PasswordChangedByStudentAt { get; set; }
    [ScaffoldColumn(false)] public bool IsLegacyStudent { get; set; } = false;
    public string Label => $"{(string.IsNullOrEmpty(RollNo) ? "" : $"Roll: {RollNo} | ")}{RegistrationNo} — {FullName} (s/o {FatherName})";
}

public class Admission : BaseEntity, IHasLabel
{
    [StringLength(40), Display(Name = "Tracking ID"), ScaffoldColumn(false)] public string? TrackingId { get; set; }
    [StringLength(30), Display(Name = "Application ID"), ScaffoldColumn(false)] public string ApplicationNo { get; set; } = "";
    [ScaffoldColumn(false)] public int? ApplicantProfileId { get; set; }
    public AdmissionApplicantProfile? ApplicantProfile { get; set; }
    [ScaffoldColumn(false)] public int? AdmissionSessionCycleId { get; set; }
    public AdmissionSessionCycle? AdmissionSessionCycle { get; set; }
    [Display(Name = "Admission Category")] public int? AdmissionCategoryId { get; set; }
    public AdmissionCategory? AdmissionCategory { get; set; }
    [Required, StringLength(120), Display(Name = "Applicant Name")] public string ApplicantName { get; set; } = "";
    [Required, StringLength(120), Display(Name = "Father Name")] public string FatherName { get; set; } = "";
    public Gender Gender { get; set; }
    [Display(Name = "Date of Birth")] public DateOnly DateOfBirth { get; set; } = new DateOnly(2008, 1, 1);
    [Required, StringLength(30)] public string Phone { get; set; } = "";
    [StringLength(30), Display(Name = "Guardian Phone")] public string? GuardianPhone { get; set; }
    [EmailAddress, StringLength(120)] public string? Email { get; set; }
    [StringLength(30)] public string? Cnic { get; set; }
    [StringLength(20), ScaffoldColumn(false)] public string? NormalizedCnic { get; set; }
    [StringLength(80)] public string? City { get; set; }
    [StringLength(80)] public string? District { get; set; }
    [StringLength(80)] public string? Domicile { get; set; }
    [DataType(DataType.MultilineText)] public string? Address { get; set; }

    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    public int? CourseId { get; set; }
    public Course? Course { get; set; }
    public int? AcademicSessionId { get; set; }
    public AcademicSession? AcademicSession { get; set; }
    public int? SemesterId { get; set; }
    public Semester? Semester { get; set; }
    [ScaffoldColumn(false)] public int? SectionId { get; set; }
    public Section? Section { get; set; }

    [StringLength(80), Display(Name = "Previous Qualification")] public string? PreviousQualification { get; set; }
    [StringLength(160), Display(Name = "Previous Institution")] public string? PreviousInstitution { get; set; }
    [StringLength(120), Display(Name = "Board / University")] public string? BoardOrUniversity { get; set; }
    [Range(1980, 2100), Display(Name = "Passing Year")] public int? PassingYear { get; set; }
    [StringLength(40), Display(Name = "Previous Roll No")] public string? PreviousRollNo { get; set; }
    [Range(1, 10000), Display(Name = "Total Marks")] public decimal? TotalMarks { get; set; }
    [Range(0, 10000), Display(Name = "Obtained Marks")] public decimal? ObtainedMarks { get; set; }
    [Range(0, 100), Display(Name = "Previous Percentage")] public decimal PreviousPercentage { get; set; }

    [Range(0, 2000), Display(Name = "Matric Obtained Marks")] public decimal? MatricObtainedMarks { get; set; }
    [Range(1, 2000), Display(Name = "Matric Total Marks")] public decimal? MatricTotalMarks { get; set; }
    [Range(0, 100)] public decimal? MatricPercentage { get; set; }
    [Range(1980, 2100)] public int? MatricPassingYear { get; set; }

    [Range(0, 2000), Display(Name = "Intermediate Obtained Marks")] public decimal? InterObtainedMarks { get; set; }
    [Range(1, 2000), Display(Name = "Intermediate Total Marks")] public decimal? InterTotalMarks { get; set; }
    [Range(0, 100)] public decimal? InterPercentage { get; set; }
    [Range(1980, 2100)] public int? InterPassingYear { get; set; }

    [ScaffoldColumn(false)] public decimal? MeritScore { get; set; }
    [ScaffoldColumn(false)] public int? CurrentMeritRound { get; set; }
    [ScaffoldColumn(false)] public MeritEntryStatus MeritLifecycleStatus { get; set; } = MeritEntryStatus.Applied;
    [ScaffoldColumn(false)] public ApplicationVerificationStatus VerificationStatus { get; set; } = ApplicationVerificationStatus.Pending;
    [ScaffoldColumn(false)] public bool IsIncomplete { get; set; }
    [StringLength(500), ScaffoldColumn(false)] public string? DuplicateFlagNotes { get; set; }

    [ScaffoldColumn(false)] public AdmissionStatus Status { get; set; } = AdmissionStatus.Pending;
    [ScaffoldColumn(false)] public string? RegistrationNo { get; set; }
    [ScaffoldColumn(false)] public int? StudentId { get; set; }
    public Student? Student { get; set; }
    [DataType(DataType.MultilineText)] public string? Remarks { get; set; }
    [ScaffoldColumn(false)] public DateOnly AppliedOn { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [StringLength(100)] public string? ReviewedByUserId { get; set; }
    public ApplicationUser? ReviewedByUser { get; set; }
    [StringLength(120)] public string? ReviewedByName { get; set; }
    public DateTime? ReviewedAt { get; set; }

    [StringLength(100)] public string? ApprovedByUserId { get; set; }
    public ApplicationUser? ApprovedByUser { get; set; }
    [StringLength(120)] public string? ApprovedByName { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? EnrolledAt { get; set; }

    [StringLength(1000)] public string? RejectionReason { get; set; }
    [StringLength(1000)] public string? CorrectionNotes { get; set; }
    public DateTime? CorrectionSubmittedAt { get; set; }
    [StringLength(1000)] public string? AdminNotes { get; set; }
    [StringLength(64)] public string? TrackingToken { get; set; }
    [StringLength(120), ScaffoldColumn(false)] public string? InitialPortalPassword { get; set; }
    [ScaffoldColumn(false)] public bool IsWalkIn { get; set; }
    [ScaffoldColumn(false)] public DateTime? CredentialsIssuedAt { get; set; }
    [ScaffoldColumn(false)] public DateTime? FirstPortalLoginAt { get; set; }
    [StringLength(64), ScaffoldColumn(false)] public string? CredentialShareToken { get; set; }
    [ScaffoldColumn(false)] public DateTime? CredentialShareExpiresAt { get; set; }

    public List<AdmissionDocument> Documents { get; set; } = new();
    public List<AdmissionStatusHistory> StatusHistory { get; set; } = new();

    public string Label => string.IsNullOrEmpty(ApplicationNo) ? ApplicantName : $"{ApplicationNo} — {ApplicantName}";
}

public class AdmissionDocument : BaseEntity
{
    public int AdmissionId { get; set; }
    public Admission? Admission { get; set; }
    public AdmissionDocumentType DocumentType { get; set; } = AdmissionDocumentType.Other;
    [Required, StringLength(255)] public string OriginalFileName { get; set; } = "";
    [Required, StringLength(255)] public string StoredFileName { get; set; } = "";
    [Required, StringLength(400)] public string RelativeStoragePath { get; set; } = "";
    [StringLength(100)] public string ContentType { get; set; } = "application/octet-stream";
    public long FileSize { get; set; }
    public bool IsVerified { get; set; }
    [StringLength(120)] public string? VerifiedByName { get; set; }
    public DateTime? VerifiedAt { get; set; }
    [StringLength(300)] public string? ReviewNote { get; set; }
}

public class AdmissionStatusHistory : BaseEntity
{
    public int AdmissionId { get; set; }
    public Admission? Admission { get; set; }
    public AdmissionStatus? FromStatus { get; set; }
    public AdmissionStatus ToStatus { get; set; }
    [Required, StringLength(60)] public string Action { get; set; } = "";
    [StringLength(1000)] public string? Notes { get; set; }
    [StringLength(100)] public string? ChangedByUserId { get; set; }
    public ApplicationUser? ChangedByUser { get; set; }
    [Required, StringLength(120)] public string ChangedByName { get; set; } = "";
    [Required, StringLength(40)] public string ChangedByRole { get; set; } = "";
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}

public class Enrollment : BaseEntity, IHasLabel
{
    public int StudentId { get; set; }
    public Student? Student { get; set; }
    public int SubjectId { get; set; }
    public Subject? Subject { get; set; }
    public int? AcademicSessionId { get; set; }
    public AcademicSession? AcademicSession { get; set; }
    public DateOnly EnrolledOn { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public string Label => $"{Student?.FullName} / {Subject?.Name}";
}

// ---------- Attendance & exams ----------
public class Attendance : BaseEntity
{
    public int StudentId { get; set; }
    public Student? Student { get; set; }
    public int SubjectId { get; set; }
    public Subject? Subject { get; set; }
    public DateOnly Date { get; set; }
    public AttendanceStatus Status { get; set; } = AttendanceStatus.Present;
    public int? MarkedByTeacherId { get; set; }
    public Teacher? MarkedByTeacher { get; set; }
}

public class Examination : BaseEntity, IHasLabel
{
    [Required, StringLength(120)] public string Name { get; set; } = "";
    public ExamType Type { get; set; } = ExamType.Midterm;
    public int? AcademicSessionId { get; set; }
    public AcademicSession? AcademicSession { get; set; }
    [Display(Name = "Department (leave blank for All Departments)")] public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    [ScaffoldColumn(false)] public int? CourseId { get; set; }
    public Course? Course { get; set; }
    public int? SemesterId { get; set; }
    public Semester? Semester { get; set; }
    public DateOnly StartDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly EndDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    [ScaffoldColumn(false)] public bool IsPublished { get; set; }
    public string Label => Department == null ? (Course == null ? Name : $"{Name} ({Course.Code})") : $"{Name} ({Department.Name})";
}

public class ExamSchedule : BaseEntity
{
    public int ExaminationId { get; set; }
    public Examination? Examination { get; set; }
    public int SubjectId { get; set; }
    public Subject? Subject { get; set; }
    public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public TimeOnly StartTime { get; set; } = new TimeOnly(9, 0);
    public TimeOnly EndTime { get; set; } = new TimeOnly(12, 0);
    public int? ClassroomId { get; set; }
    public Classroom? Classroom { get; set; }
    [Display(Name = "Invigilator")] public int? InvigilatorTeacherId { get; set; }
    public Teacher? Invigilator { get; set; }
    [Range(1, 1000)] public decimal TotalMarks { get; set; } = 100;
    public bool IsAnnounced { get; set; } = false;
    public DateTime? AnnouncedAt { get; set; }
    [StringLength(120)] public string? AnnouncedByName { get; set; }
    [StringLength(40)] public string? AnnouncedByRole { get; set; }
    [StringLength(100)] public string? CreatedByUserId { get; set; }
    [StringLength(120)] public string? CreatedByName { get; set; }
    [StringLength(40)] public string? CreatedByRole { get; set; }
}

public class Mark : BaseEntity
{
    public int ExaminationId { get; set; }
    public Examination? Examination { get; set; }
    public int SubjectId { get; set; }
    public Subject? Subject { get; set; }
    public int StudentId { get; set; }
    public Student? Student { get; set; }
    [Range(0, 10), Display(Name = "Presentation (10)")] public decimal PresentationMarks { get; set; }
    [Range(0, 5), Display(Name = "Quiz (5)")] public decimal QuizMarks { get; set; }
    [Range(0, 5), Display(Name = "Assignment (5)")] public decimal AssignmentMarks { get; set; }
    [NotMapped, Display(Name = "Internal (20)")] public decimal InternalMarks => PresentationMarks + QuizMarks + AssignmentMarks;
    [Range(0, 20), Display(Name = "Mid Term (20)")] public decimal MidtermMarks { get; set; }
    [Range(0, 60), Display(Name = "Final Term (60)")] public decimal FinalMarks { get; set; }
    [Display(Name = "Total (100)")] public decimal TotalMarks { get; set; } = 100;
    [Display(Name = "Obtained (100)")] public decimal ObtainedMarks { get; set; }
}

public class Result : BaseEntity
{
    public int ExaminationId { get; set; }
    public Examination? Examination { get; set; }
    public int StudentId { get; set; }
    public Student? Student { get; set; }
    public decimal TotalMarks { get; set; }
    public decimal ObtainedMarks { get; set; }
    public decimal Percentage { get; set; }
    [Display(Name = "GPA (4.00)")] public decimal Gpa { get; set; }
    [Display(Name = "CGPA (4.00)")] public decimal Cgpa { get; set; }
    [StringLength(5)] public string Grade { get; set; } = "";
    public bool IsPass { get; set; }
    public bool IsPublished { get; set; }
}

// ---------- Fees ----------
public class FeeStructure : BaseEntity, IHasLabel
{
    [Required, StringLength(120)] public string Name { get; set; } = "";
    [Range(0, 10000000)] public decimal Amount { get; set; }
    public FeeFrequency Frequency { get; set; } = FeeFrequency.Semester;
    public AdmissionFeeHeadType? AdmissionFeeHeadType { get; set; }
    public int? AdmissionSessionCycleId { get; set; }
    public AdmissionSessionCycle? AdmissionSessionCycle { get; set; }
    public int? CourseId { get; set; }
    public Course? Course { get; set; }
    public int? AcademicSessionId { get; set; }
    public AcademicSession? AcademicSession { get; set; }
    [DataType(DataType.MultilineText)] public string? Description { get; set; }
    public string Label => $"{Name} - Rs {Amount:N0}";
}

public class StudentFee : BaseEntity, IHasLabel
{
    [ScaffoldColumn(false)] public string InvoiceNo { get; set; } = "";
    public int? StudentId { get; set; }
    public Student? Student { get; set; }
    public int? AdmissionId { get; set; }
    public Admission? Admission { get; set; }
    public int? AdmissionOfferId { get; set; }
    public AdmissionOffer? AdmissionOffer { get; set; }
    public int? AdmissionSessionCycleId { get; set; }
    public AdmissionSessionCycle? AdmissionSessionCycle { get; set; }
    public bool IsAdmissionInvoice { get; set; }
    public int FeeStructureId { get; set; }
    public FeeStructure? FeeStructure { get; set; }
    [Range(0, 10000000)] public decimal Amount { get; set; }
    [Range(0, 10000000)] public decimal Discount { get; set; }
    public DateOnly DueDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(30));
    [ScaffoldColumn(false)] public FeeStatus Status { get; set; } = FeeStatus.Unpaid;
    [StringLength(250)] public string? Remarks { get; set; }
    public List<Payment> Payments { get; set; } = new();
    [NotMapped] public decimal NetAmount => Amount - Discount;
    [NotMapped] public decimal PaidAmount => Payments.Where(p => !p.IsDeleted && !p.IsRefunded).Sum(p => p.Amount);
    [NotMapped] public decimal Balance => NetAmount - PaidAmount;
    public string Label => Student != null
        ? $"{(string.IsNullOrEmpty(Student.RollNo) ? "" : $"Roll: {Student.RollNo} | ")}{Student.RegistrationNo} | {Student.FullName} — {FeeStructure?.Name} ({InvoiceNo}) [Due: Rs {Balance:N0}]"
        : $"{Admission?.ApplicationNo} | {Admission?.ApplicantName} — {FeeStructure?.Name} ({InvoiceNo}) [Due: Rs {Balance:N0}]";
}

public class Payment : BaseEntity
{
    public int StudentFeeId { get; set; }
    public StudentFee? StudentFee { get; set; }
    [Range(1, 10000000)] public decimal Amount { get; set; }
    public DateOnly PaidOn { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public PaymentMethod Method { get; set; }
    [ScaffoldColumn(false)] public string ReceiptNo { get; set; } = "";
    [StringLength(120)] public string? ReceivedBy { get; set; }
    [StringLength(250)] public string? Remarks { get; set; }
    public bool IsVerified { get; set; } = true;
    [StringLength(120)] public string? VerifiedByName { get; set; }
    public DateTime? VerifiedAt { get; set; }
    [StringLength(400)] public string? EvidenceFilePath { get; set; }
    public bool IsRefunded { get; set; }
    [Range(0, 10000000)] public decimal RefundAmount { get; set; }
    public DateTime? RefundedAt { get; set; }
    [StringLength(250)] public string? RefundReason { get; set; }
}

public class Scholarship : BaseEntity
{
    public int StudentId { get; set; }
    public Student? Student { get; set; }
    [Required, StringLength(120)] public string Name { get; set; } = "";
    [Range(0, 100), Display(Name = "Discount %")] public decimal Percentage { get; set; }
    [Range(0, 10000000), Display(Name = "Fixed Discount (Rs)")] public decimal FixedAmount { get; set; }
    public bool IsActive { get; set; } = true;
}

// ---------- Timetable ----------
/// <summary>A teacher marked absent for a given day: all of that teacher's classes on that date are cancelled (not counted as lectures held).</summary>
public class TeacherAbsence : BaseEntity
{
    public int TeacherId { get; set; }
    public Teacher? Teacher { get; set; }
    public DateOnly Date { get; set; }
    [StringLength(250)] public string? Note { get; set; }
}

public class Timetable : BaseEntity
{
    public int SubjectId { get; set; }
    public Subject? Subject { get; set; }
    public int TeacherId { get; set; }
    public Teacher? Teacher { get; set; }
    [Display(Name = "Academic Session")] public int? AcademicSessionId { get; set; }
    public AcademicSession? AcademicSession { get; set; }
    [ScaffoldColumn(false)] public int? SectionId { get; set; }
    public Section? Section { get; set; }
    public int? ClassroomId { get; set; }
    public Classroom? Classroom { get; set; }
    public DayOfWeek Day { get; set; } = DayOfWeek.Monday;
    [Range(1, 12)] public int Period { get; set; } = 1;
    public TimeOnly StartTime { get; set; } = new TimeOnly(8, 30);
    public TimeOnly EndTime { get; set; } = new TimeOnly(9, 15);
}

// ---------- Library ----------
public class BookCategory : BaseEntity, IHasLabel
{
    [Required, StringLength(80)] public string Name { get; set; } = "";
    public string Label => Name;
}

public class Book : BaseEntity, IHasLabel
{
    [Required, StringLength(200)] public string Title { get; set; } = "";
    [Required, StringLength(120)] public string Author { get; set; } = "";
    [StringLength(30)] public string? Isbn { get; set; }
    public int BookCategoryId { get; set; }
    public BookCategory? BookCategory { get; set; }
    [Range(0, 10000)] public int TotalCopies { get; set; } = 1;
    [Range(0, 10000)] public int AvailableCopies { get; set; } = 1;
    [StringLength(60)] public string? Shelf { get; set; }
    public string Label => $"{Title} - {Author}";
}

public class BookIssue : BaseEntity
{
    public int BookId { get; set; }
    public Book? Book { get; set; }
    public int StudentId { get; set; }
    public Student? Student { get; set; }
    public DateOnly IssueDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly DueDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(14));
    public DateOnly? ReturnDate { get; set; }
    public decimal Fine { get; set; }
}

// ---------- Communication ----------
public class Notice : BaseEntity, IHasLabel
{
    [Required, StringLength(200)] public string Title { get; set; } = "";
    [Required, DataType(DataType.MultilineText), Display(Name = "Notice Message / Details")] public string Body { get; set; } = "";
    [Display(Name = "Target Audience (Who is this Notice for?)")] public Audience Audience { get; set; } = Audience.Everyone;
    [Display(Name = "Target Department (All if blank)")] public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    [Display(Name = "Target Semester (All Semesters if blank)")] public int? SemesterId { get; set; }
    public Semester? Semester { get; set; }
    public DateOnly PublishedOn { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly? ExpiresOn { get; set; }
    public bool IsPublished { get; set; } = true;
    [Display(Name = "Attachment / Image"), DataType(DataType.Upload)] public string? ImageUrl { get; set; }
    [ScaffoldColumn(false), StringLength(60)] public string? CreatedByUserId { get; set; }
    [ScaffoldColumn(false), StringLength(120), Display(Name = "Posted By")] public string? CreatedByName { get; set; }
    public string Label => Title;
}

public class Event : BaseEntity, IHasLabel
{
    [Required, StringLength(200)] public string Title { get; set; } = "";
    [DataType(DataType.MultilineText)] public string? Description { get; set; }
    public DateOnly StartDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly? EndDate { get; set; }
    [StringLength(120)] public string? Venue { get; set; }
    public bool IsPublished { get; set; } = true;
    [Display(Name = "Image"), DataType(DataType.Upload)] public string? ImageUrl { get; set; }
    public string Label => Title;
}

public class Notification : BaseEntity
{
    public string? UserId { get; set; }
    [StringLength(60)] public string? Role { get; set; }
    [StringLength(50)] public string? Category { get; set; }
    [Required, StringLength(200)] public string Title { get; set; } = "";
    [StringLength(1000)] public string? Message { get; set; }
    [StringLength(300)] public string? Url { get; set; }
    public bool IsRead { get; set; }
}

public class ContactMessage : BaseEntity, IHasLabel
{
    [Required, StringLength(120)] public string Name { get; set; } = "";
    [Required, EmailAddress, StringLength(160)] public string Email { get; set; } = "";
    [StringLength(40)] public string? Phone { get; set; }
    [StringLength(180)] public string? Subject { get; set; }
    [Required, StringLength(4000)] public string Message { get; set; } = "";
    public bool IsRead { get; set; }
    [StringLength(4000)] public string? AdminReply { get; set; }
    [StringLength(180)] public string? ReplySubject { get; set; }
    [StringLength(120)] public string? RepliedByName { get; set; }
    public DateTime? RepliedAt { get; set; }
    public bool EmailSent { get; set; }
    [StringLength(400)] public string? EmailStatusNote { get; set; }
    public string Label => $"{Name} ({Email})";
}

public class AuditLog
{
    [Key] public int Id { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
    [StringLength(120)] public string UserName { get; set; } = "";
    [StringLength(60)] public string Action { get; set; } = "";
    [StringLength(80)] public string Entity { get; set; } = "";
    [StringLength(1000)] public string? Details { get; set; }
    [StringLength(60)] public string? IpAddress { get; set; }
}

// ---------- Website CMS ----------
public class WebsiteSetting : BaseEntity
{
    [Required, StringLength(80)] public string Key { get; set; } = "";
    public string? Value { get; set; }
    [StringLength(40)] public string Group { get; set; } = "General";
}

public class WebsitePage : BaseEntity, IHasLabel
{
    [Required, StringLength(150)] public string Title { get; set; } = "";
    [Required, StringLength(150), RegularExpression("^[a-z0-9-]+$", ErrorMessage = "Slug: lowercase letters, digits and hyphens only.")] public string Slug { get; set; } = "";
    public PageType PageType { get; set; } = PageType.Content;
    [DataType(DataType.MultilineText), Display(Name = "Content (HTML allowed)")] public string? Content { get; set; }
    [StringLength(300)] public string? MetaDescription { get; set; }
    [Display(Name = "Banner Image"), DataType(DataType.Upload)] public string? ImageUrl { get; set; }
    public int SortOrder { get; set; }
    public bool IsPublished { get; set; } = true;
    public string Label => Title;
}

public class WebsiteSection : BaseEntity, IHasLabel
{
    public SectionType Type { get; set; } = SectionType.Text;
    [Required, StringLength(150)] public string Title { get; set; } = "";
    [StringLength(300)] public string? Subtitle { get; set; }
    [DataType(DataType.MultilineText), Display(Name = "Body (HTML allowed)")] public string? Body { get; set; }
    [Display(Name = "Image"), DataType(DataType.Upload)] public string? ImageUrl { get; set; }
    [StringLength(60)] public string? ButtonText { get; set; }
    [StringLength(300)] public string? ButtonUrl { get; set; }
    [DataType(DataType.MultilineText), Display(Name = "Items (one per line; Stats: Label|Value, Cards: Title|Text|Icon, Slider: ImageUrl|Caption)")] public string? Items { get; set; }
    [Display(Name = "Show on page (empty = Homepage)")] public int? WebsitePageId { get; set; }
    public WebsitePage? WebsitePage { get; set; }
    public int SortOrder { get; set; }
    public bool IsEnabled { get; set; } = true;
    public string Label => Title;
}

public class WebsiteMenu : BaseEntity, IHasLabel
{
    [Required, StringLength(80)] public string Title { get; set; } = "";
    [Required, StringLength(300)] public string Url { get; set; } = "/";
    public MenuLocation Location { get; set; } = MenuLocation.Header;
    [Display(Name = "Parent Menu (for dropdown)")] public int? ParentId { get; set; }
    public WebsiteMenu? Parent { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public bool OpenInNewTab { get; set; }
    public string Label => Title;
}

public class MediaFile : BaseEntity
{
    [Required, StringLength(200)] public string FileName { get; set; } = "";
    [Required, StringLength(300)] public string Path { get; set; } = "";
    [StringLength(100)] public string? ContentType { get; set; }
    public long Size { get; set; }
    [StringLength(4000)] public string? Caption { get; set; }
    public bool ShowInGallery { get; set; } = true;
}

// ---------- Complaint Box ----------
public enum ComplaintStatus { Open, InProgress, Resolved, Closed }
public enum ComplaintAuthority { Administration, HOD, Teacher, Accountant }

public class Complaint : BaseEntity, IHasLabel
{
    [Required, StringLength(50)] public string TicketNo { get; set; } = "";
    [Required, StringLength(150)] public string Subject { get; set; } = "";
    [Required, StringLength(60)] public string Category { get; set; } = "General";
    public ComplaintAuthority TargetAuthority { get; set; } = ComplaintAuthority.Administration;
    [Required, StringLength(2000)] public string Description { get; set; } = "";
    public ComplaintStatus Status { get; set; } = ComplaintStatus.Open;

    // Submitter info
    [Required, StringLength(100)] public string SubmitterUserId { get; set; } = "";
    [Required, StringLength(150)] public string SubmitterName { get; set; } = "";
    [Required, StringLength(50)] public string SubmitterRole { get; set; } = "";
    public int? SubmitterDepartmentId { get; set; }

    // Target scope info
    public int? TargetDepartmentId { get; set; }
    public Department? TargetDepartment { get; set; }
    public int? TargetTeacherId { get; set; }
    public Teacher? TargetTeacher { get; set; }

    // Resolution / Reply
    [StringLength(2000)] public string? Response { get; set; }
    [StringLength(150)] public string? RespondedByName { get; set; }
    [StringLength(100)] public string? RespondedByUserId { get; set; }
    public DateTime? RespondedAt { get; set; }

    public string Label => $"{TicketNo} - {Subject} ({Status})";
}

// ---------- Academic Progression & Semester Promotion ----------
public enum PromotionRequestStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2
}

public enum StudentPromotionEligibility
{
    Eligible = 0,
    OnHold = 1,
    Excluded = 2
}

public class SemesterPromotionRequest : BaseEntity, IHasLabel
{
    public int DepartmentId { get; set; }
    public Department? Department { get; set; }

    public int? CourseId { get; set; }
    public Course? Course { get; set; }

    public int AcademicSessionId { get; set; }
    public AcademicSession? AcademicSession { get; set; }

    public int CurrentSemesterId { get; set; }
    public Semester? CurrentSemester { get; set; }

    public int TargetSemesterId { get; set; }
    public Semester? TargetSemester { get; set; }

    [Required, StringLength(100)] public string RequestedByUserId { get; set; } = "";
    [Required, StringLength(150)] public string RequestedByName { get; set; } = "";
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;

    public PromotionRequestStatus Status { get; set; } = PromotionRequestStatus.Pending;

    [StringLength(100)] public string? ReviewedByUserId { get; set; }
    [StringLength(150)] public string? ReviewedByName { get; set; }
    public DateTime? ReviewedAt { get; set; }

    [StringLength(1000)] public string? RejectionReason { get; set; }
    [StringLength(1000)] public string? Notes { get; set; }

    public int TotalStudents { get; set; }
    public int EligibleCount { get; set; }
    public int OnHoldCount { get; set; }
    public int ExcludedCount { get; set; }
    public int PromotedCount { get; set; }

    public List<SemesterPromotionStudent> Students { get; set; } = new();

    public string Label => $"Promotion: {Department?.Name} ({CurrentSemester?.Name} -> {TargetSemester?.Name}) - {Status}";
}

public class SemesterPromotionStudent : BaseEntity
{
    public int PromotionRequestId { get; set; }
    public SemesterPromotionRequest? PromotionRequest { get; set; }

    public int StudentId { get; set; }
    public Student? Student { get; set; }

    public int FromSemesterId { get; set; }
    public Semester? FromSemester { get; set; }

    public int ToSemesterId { get; set; }
    public Semester? ToSemester { get; set; }

    public StudentPromotionEligibility Eligibility { get; set; } = StudentPromotionEligibility.Eligible;
    public bool IsSelectedForPromotion { get; set; } = true;

    public decimal? Gpa { get; set; }
    public decimal? Cgpa { get; set; }
    public int TotalSubjects { get; set; }
    public int PassedSubjects { get; set; }
    public int FailedSubjects { get; set; }
    public bool ResultsFinalized { get; set; }
    [StringLength(500)] public string? Remarks { get; set; }

    public bool IsPromoted { get; set; }
    public DateTime? PromotedAt { get; set; }
}

public class StudentPromotionHistory : BaseEntity, IHasLabel
{
    public int StudentId { get; set; }
    public Student? Student { get; set; }

    public int FromSemesterId { get; set; }
    public Semester? FromSemester { get; set; }

    public int ToSemesterId { get; set; }
    public Semester? ToSemester { get; set; }

    public int AcademicSessionId { get; set; }
    public AcademicSession? AcademicSession { get; set; }

    public int DepartmentId { get; set; }
    public Department? Department { get; set; }

    public int? PromotionRequestId { get; set; }
    public SemesterPromotionRequest? PromotionRequest { get; set; }

    [Required, StringLength(100)] public string RequestedByUserId { get; set; } = "";
    [Required, StringLength(150)] public string RequestedByName { get; set; } = "";
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;

    [Required, StringLength(100)] public string ApprovedByUserId { get; set; } = "";
    [Required, StringLength(150)] public string ApprovedByName { get; set; } = "";
    public DateTime ApprovedAt { get; set; } = DateTime.UtcNow;

    [StringLength(50)] public string Status { get; set; } = "Promoted";
    [StringLength(500)] public string? Remarks { get; set; }

    public string Label => $"{Student?.FullName} ({FromSemester?.Name} -> {ToSemester?.Name})";
}

public class StudentStatusHistory : BaseEntity, IHasLabel
{
    public int StudentId { get; set; }
    public Student? Student { get; set; }

    public PersonStatus? FromStatus { get; set; }
    public PersonStatus ToStatus { get; set; }

    [Required, StringLength(1000)] public string Reason { get; set; } = "";

    [Required, StringLength(100)] public string ChangedByUserId { get; set; } = "";
    [Required, StringLength(150)] public string ChangedByName { get; set; } = "";
    [Required, StringLength(50)] public string ChangedByRole { get; set; } = "";
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;

    [StringLength(50)] public string EmailDeliveryStatus { get; set; } = "Pending";
    [StringLength(500)] public string? EmailDeliveryNote { get; set; }

    public string Label => $"{Student?.FullName}: {FromStatus} -> {ToStatus}";
}
