using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CollegeMS.Models;

// ---------- Admission Module Enums ----------
public enum ApplicationVerificationStatus
{
    Pending,
    [Display(Name = "Under Verification")] UnderVerification,
    Verified,
    Incomplete,
    Rejected
}

public enum AdmissionSessionStatus
{
    Draft,
    Open,
    Closed,
    Completed
}

public enum MeritEntryStatus
{
    Applied,
    [Display(Name = "Under Verification")] UnderVerification,
    Verified,
    Selected,
    Waiting,
    [Display(Name = "Not Selected")] NotSelected,
    [Display(Name = "Offer Accepted")] OfferAccepted,
    [Display(Name = "Fee Pending")] FeePending,
    Enrolled,
    Rejected,
    [Display(Name = "Admission Cancelled")] AdmissionCancelled
}

public enum MeritRoundStatus
{
    Draft,
    Approved,
    Published,
    Unpublished,
    Cancelled
}

public enum AdmissionOfferStatus
{
    Pending,
    Accepted,
    FeePaid,
    Expired,
    Cancelled,
    Enrolled
}

public enum AdmissionFeeHeadType
{
    [Display(Name = "Application Fee")] ApplicationFee,
    [Display(Name = "Admission Fee")] AdmissionFee,
    [Display(Name = "Registration Fee")] RegistrationFee,
    [Display(Name = "Tuition Fee")] TuitionFee,
    [Display(Name = "Security Fee")] SecurityFee,
    [Display(Name = "Other Charges")] Other
}

public enum NotificationChannel
{
    Email,
    WhatsApp
}

public enum NotificationDeliveryStatus
{
    Pending,
    Sent,
    Failed,
    Disabled
}

public enum TieBreakerRule
{
    [Display(Name = "Higher Intermediate %")] InterPercentageDesc,
    [Display(Name = "Higher Matric %")] MatricPercentageDesc,
    [Display(Name = "Older Applicant (Earlier DOB)")] DateOfBirthAsc,
    [Display(Name = "Earlier Application Submission")] AppliedEarlierAsc
}

// ---------- Admission Sessions & Applicant Profiles ----------
public class AdmissionSessionCycle : BaseEntity, IHasLabel
{
    [Required, StringLength(80), Display(Name = "Admission Session Name (e.g. Fall 2027)")]
    public string Name { get; set; } = "";

    [Required, StringLength(30), Display(Name = "Session Code (e.g. FALL-2027)")]
    public string Code { get; set; } = "";

    [Display(Name = "Linked Academic Session")]
    public int? AcademicSessionId { get; set; }
    public AcademicSession? AcademicSession { get; set; }

    [Display(Name = "Application Opening Date")]
    public DateOnly ApplicationStartDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [Display(Name = "Application Closing Date")]
    public DateOnly ApplicationEndDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddMonths(1));

    [Display(Name = "Admission Deadline")]
    public DateOnly AdmissionDeadline { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddMonths(2));

    [Display(Name = "Fee Submission Deadline")]
    public DateOnly FeeSubmissionDeadline { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddMonths(2));

    [Display(Name = "Applications Open")]
    public bool IsApplicationsOpen { get; set; } = true;

    public AdmissionSessionStatus Status { get; set; } = AdmissionSessionStatus.Open;

    [StringLength(500)]
    public string? Description { get; set; }

    public List<AdmissionSessionProgram> ProgramConfigs { get; set; } = new();
    public List<SeatQuota> SeatQuotas { get; set; } = new();

    public string Label => $"{Name} ({Status})";
}

public class AdmissionApplicantProfile : BaseEntity, IHasLabel
{
    [Required, StringLength(40)]
    public string TrackingId { get; set; } = "";

    [Required, StringLength(120)]
    public string ApplicantName { get; set; } = "";

    [Required, StringLength(120)]
    public string FatherName { get; set; } = "";

    public Gender Gender { get; set; }
    public DateOnly DateOfBirth { get; set; } = new DateOnly(2008, 1, 1);

    [StringLength(30)] public string? Cnic { get; set; }
    [StringLength(20)] public string? NormalizedCnic { get; set; }
    [Required, StringLength(30)] public string Phone { get; set; } = "";
    [StringLength(30)] public string? GuardianPhone { get; set; }
    [EmailAddress, StringLength(120)] public string? Email { get; set; }
    [StringLength(80)] public string? District { get; set; }
    [StringLength(80)] public string? Domicile { get; set; }
    [StringLength(80)] public string? City { get; set; }
    [StringLength(500)] public string? Address { get; set; }

    public List<Admission> Applications { get; set; } = new();
    public string Label => $"{TrackingId} — {ApplicantName}";
}

// ---------- Categories, Session-Programs & Seat Management ----------
public class AdmissionCategory : BaseEntity, IHasLabel
{
    [Required, StringLength(80)]
    public string Name { get; set; } = "";

    [Required, StringLength(30)]
    public string Code { get; set; } = "";

    [StringLength(300)]
    public string? Description { get; set; }

    [Range(0, 100), Display(Name = "Default Seat %")]
    public decimal DefaultSeatPercentage { get; set; }

    public bool RequiresDistrictMatch { get; set; }
    public bool RequiresQuotaDocument { get; set; }
    public bool IsActive { get; set; } = true;
    public int DisplayOrder { get; set; } = 1;

    public string Label => Name;
}

public class AdmissionSessionProgram : BaseEntity
{
    public int AdmissionSessionCycleId { get; set; }
    public AdmissionSessionCycle? AdmissionSessionCycle { get; set; }

    public int CourseId { get; set; }
    public Course? Course { get; set; }

    [Range(0, 5000), Display(Name = "Total Seats")]
    public int TotalSeats { get; set; } = 30;

    public bool IsEnabled { get; set; } = true;

    [StringLength(300)]
    public string? Notes { get; set; }
}

public class SeatQuota : BaseEntity
{
    public int AdmissionSessionCycleId { get; set; }
    public AdmissionSessionCycle? AdmissionSessionCycle { get; set; }

    public int CourseId { get; set; }
    public Course? Course { get; set; }

    public int AdmissionCategoryId { get; set; }
    public AdmissionCategory? AdmissionCategory { get; set; }

    [Range(0, 5000)]
    public int AllocatedSeats { get; set; } = 0;

    public bool IsVisible { get; set; } = true;

    /// <summary>Optional comma-separated round numbers (e.g. "3,4") where this category is hidden while keeping records intact.</summary>
    [StringLength(40)]
    public string? HiddenInRoundsCsv { get; set; }
}

// ---------- Merit Criteria & Merit Lists ----------
public class MeritCriterion : BaseEntity
{
    public int AdmissionSessionCycleId { get; set; }
    public AdmissionSessionCycle? AdmissionSessionCycle { get; set; }

    /// <summary>Null = session-wide default; Non-null = program-specific override.</summary>
    public int? CourseId { get; set; }
    public Course? Course { get; set; }

    [Range(0, 100), Display(Name = "Matric Weightage (%)")]
    public decimal MatricWeightagePercent { get; set; } = 40m;

    [Range(0, 100), Display(Name = "Intermediate Weightage (%)")]
    public decimal InterWeightagePercent { get; set; } = 60m;

    [Range(0, 100), Display(Name = "Entry Test Weightage (%)")]
    public decimal EntryTestWeightagePercent { get; set; } = 0m;

    [Range(0, 100), Display(Name = "Minimum Matric % Required")]
    public decimal MinMatricPercentage { get; set; } = 45m;

    [Range(0, 100), Display(Name = "Minimum Intermediate % Required")]
    public decimal MinInterPercentage { get; set; } = 45m;

    [StringLength(300), Display(Name = "Eligible Districts (comma-separated, blank = Any)")]
    public string? EligibleDistricts { get; set; }

    public bool RequireQuotaDocument { get; set; } = true;
    public bool RequireVerifiedStatus { get; set; } = true;

    public TieBreakerRule TieBreaker1 { get; set; } = TieBreakerRule.InterPercentageDesc;
    public TieBreakerRule TieBreaker2 { get; set; } = TieBreakerRule.MatricPercentageDesc;
    public TieBreakerRule TieBreaker3 { get; set; } = TieBreakerRule.DateOfBirthAsc;

    [StringLength(300), Display(Name = "Required Documents")]
    public string RequiredDocumentsCsv { get; set; } = "Photo,CNIC/Form-B,Result Card/DMC,Domicile";

    [Range(1, 60)]
    public int DefaultOfferValidityDays { get; set; } = 7;

    [StringLength(500)]
    public string? FormulaDescription { get; set; }
}

public class MeritListRound : BaseEntity, IHasLabel
{
    public int AdmissionSessionCycleId { get; set; }
    public AdmissionSessionCycle? AdmissionSessionCycle { get; set; }

    public int CourseId { get; set; }
    public Course? Course { get; set; }

    /// <summary>1=First, 2=Second, 3=Third, 4=Fourth, 5=Waiting List.</summary>
    [Range(1, 5)]
    public int RoundNumber { get; set; } = 1;

    [Required, StringLength(80)]
    public string RoundTitle { get; set; } = "First Merit List";

    public int Version { get; set; } = 1;
    public bool IsLatestForRound { get; set; } = true;
    public MeritRoundStatus Status { get; set; } = MeritRoundStatus.Draft;

    public int TotalProgramSeats { get; set; }
    public int PreviouslyEnrolledCount { get; set; }
    public int AvailableSeatsThisRound { get; set; }
    public int SelectedCount { get; set; }
    public int WaitingCount { get; set; }

    public decimal CutoffPercentage { get; set; }
    public DateOnly? FeeSubmissionDeadline { get; set; }
    public DateOnly? OfferExpiryDate { get; set; }

    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    [StringLength(120)] public string? GeneratedByName { get; set; }
    public DateTime? ApprovedAt { get; set; }
    [StringLength(120)] public string? ApprovedByName { get; set; }
    public DateTime? PublishedAt { get; set; }
    [StringLength(120)] public string? PublishedByName { get; set; }
    [StringLength(500)] public string? Notes { get; set; }

    public List<MeritListEntry> Entries { get; set; } = new();
    public List<MeritListHistory> Histories { get; set; } = new();

    public string Label => $"{Course?.Code ?? "Program"} — {RoundTitle} (v{Version})";
}

public class MeritListEntry : BaseEntity
{
    public int MeritListRoundId { get; set; }
    public MeritListRound? MeritListRound { get; set; }

    public int AdmissionId { get; set; }
    public Admission? Admission { get; set; }

    [Required, StringLength(40)]
    public string ApplicationNo { get; set; } = "";

    public int? AdmissionCategoryId { get; set; }
    public AdmissionCategory? AdmissionCategory { get; set; }

    public int Rank { get; set; }
    public decimal MeritPercentage { get; set; }
    public decimal MatricScorePart { get; set; }
    public decimal InterScorePart { get; set; }
    public MeritEntryStatus SelectionStatus { get; set; } = MeritEntryStatus.Selected;

    public bool IsManuallyEdited { get; set; }
    [StringLength(300)] public string? Remarks { get; set; }
}

public class MeritListHistory : BaseEntity
{
    public int MeritListRoundId { get; set; }
    public MeritListRound? MeritListRound { get; set; }

    public int Version { get; set; } = 1;
    [Required, StringLength(60)] public string Action { get; set; } = "";
    [StringLength(1000)] public string? SummarySnapshot { get; set; }
    [StringLength(100)] public string? PerformedByUserId { get; set; }
    [Required, StringLength(120)] public string PerformedByName { get; set; } = "";
    public DateTime PerformedAt { get; set; } = DateTime.UtcNow;
    [StringLength(500)] public string? Notes { get; set; }
}

// ---------- Offers, Notifications & Audit ----------
public class AdmissionOffer : BaseEntity, IHasLabel
{
    public int AdmissionId { get; set; }
    public Admission? Admission { get; set; }

    public int MeritListRoundId { get; set; }
    public MeritListRound? MeritListRound { get; set; }

    public int MeritListEntryId { get; set; }
    public MeritListEntry? MeritListEntry { get; set; }

    public int CourseId { get; set; }
    public Course? Course { get; set; }

    public int? AdmissionCategoryId { get; set; }
    public AdmissionCategory? AdmissionCategory { get; set; }

    [Required, StringLength(40)]
    public string OfferCode { get; set; } = "";

    public DateOnly OfferDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly ExpiryDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(7));
    public AdmissionOfferStatus Status { get; set; } = AdmissionOfferStatus.Pending;

    public DateTime? AcceptedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    [StringLength(300)] public string? CancelReason { get; set; }

    public string Label => $"{OfferCode} ({Status})";
}

public class AdmissionNotificationLog : BaseEntity
{
    public int? AdmissionId { get; set; }
    public Admission? Admission { get; set; }

    public int? MeritListRoundId { get; set; }
    public MeritListRound? MeritListRound { get; set; }

    [StringLength(40)] public string? TrackingId { get; set; }
    [StringLength(40)] public string? ApplicationNo { get; set; }

    [Required, StringLength(60)] public string NotificationType { get; set; } = "";
    public NotificationChannel Channel { get; set; } = NotificationChannel.Email;
    [Required, StringLength(180)] public string Recipient { get; set; } = "";
    [StringLength(200)] public string? Subject { get; set; }
    [Required, StringLength(4000)] public string Message { get; set; } = "";

    public NotificationDeliveryStatus DeliveryStatus { get; set; } = NotificationDeliveryStatus.Pending;
    [StringLength(600)] public string? FailureReason { get; set; }
    public int RetryCount { get; set; }
    public DateTime? SentAt { get; set; }
    public DateTime? LastTriedAt { get; set; }
}

public class AdmissionAuditLog
{
    [Key] public int Id { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
    [Required, StringLength(80)] public string EntityType { get; set; } = "";
    public int? EntityId { get; set; }
    [StringLength(40)] public string? ApplicationNo { get; set; }
    [StringLength(40)] public string? TrackingId { get; set; }
    [Required, StringLength(80)] public string Action { get; set; } = "";
    [StringLength(1000)] public string? PreviousValue { get; set; }
    [StringLength(1000)] public string? UpdatedValue { get; set; }
    [StringLength(100)] public string? PerformedByUserId { get; set; }
    [Required, StringLength(120)] public string PerformedByName { get; set; } = "";
    [StringLength(600)] public string? Details { get; set; }
}
