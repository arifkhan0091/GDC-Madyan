using System.Linq.Expressions;
using CollegeMS.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Data;

public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Department> Departments => Set<Department>();
    public DbSet<AcademicSession> AcademicSessions => Set<AcademicSession>();
    public DbSet<Semester> Semesters => Set<Semester>();
    public DbSet<Section> Sections => Set<Section>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<Classroom> Classrooms => Set<Classroom>();
    public DbSet<Teacher> Teachers => Set<Teacher>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Admission> Admissions => Set<Admission>();
    public DbSet<AdmissionDocument> AdmissionDocuments => Set<AdmissionDocument>();
    public DbSet<AdmissionStatusHistory> AdmissionStatusHistories => Set<AdmissionStatusHistory>();
    public DbSet<AdmissionSessionCycle> AdmissionSessionCycles => Set<AdmissionSessionCycle>();
    public DbSet<AdmissionApplicantProfile> AdmissionApplicantProfiles => Set<AdmissionApplicantProfile>();
    public DbSet<AdmissionCategory> AdmissionCategories => Set<AdmissionCategory>();
    public DbSet<AdmissionSessionProgram> AdmissionSessionPrograms => Set<AdmissionSessionProgram>();
    public DbSet<SeatQuota> SeatQuotas => Set<SeatQuota>();
    public DbSet<MeritCriterion> MeritCriteria => Set<MeritCriterion>();
    public DbSet<MeritListRound> MeritListRounds => Set<MeritListRound>();
    public DbSet<MeritListEntry> MeritListEntries => Set<MeritListEntry>();
    public DbSet<MeritListHistory> MeritListHistories => Set<MeritListHistory>();
    public DbSet<AdmissionOffer> AdmissionOffers => Set<AdmissionOffer>();
    public DbSet<AdmissionNotificationLog> NotificationLogs => Set<AdmissionNotificationLog>();
    public DbSet<AdmissionAuditLog> AdmissionAuditLogs => Set<AdmissionAuditLog>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<Attendance> Attendances => Set<Attendance>();
    public DbSet<Examination> Examinations => Set<Examination>();
    public DbSet<ExamSchedule> ExamSchedules => Set<ExamSchedule>();
    public DbSet<Mark> Marks => Set<Mark>();
    public DbSet<Result> Results => Set<Result>();
    public DbSet<FeeStructure> FeeStructures => Set<FeeStructure>();
    public DbSet<StudentFee> StudentFees => Set<StudentFee>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Scholarship> Scholarships => Set<Scholarship>();
    public DbSet<Timetable> Timetables => Set<Timetable>();
    public DbSet<BookCategory> BookCategories => Set<BookCategory>();
    public DbSet<Book> Books => Set<Book>();
    public DbSet<BookIssue> BookIssues => Set<BookIssue>();
    public DbSet<Notice> Notices => Set<Notice>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<ContactMessage> ContactMessages => Set<ContactMessage>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<WebsiteSetting> WebsiteSettings => Set<WebsiteSetting>();
    public DbSet<WebsitePage> WebsitePages => Set<WebsitePage>();
    public DbSet<WebsiteSection> WebsiteSections => Set<WebsiteSection>();
    public DbSet<WebsiteMenu> WebsiteMenus => Set<WebsiteMenu>();
    public DbSet<MediaFile> MediaFiles => Set<MediaFile>();
    public DbSet<Complaint> Complaints => Set<Complaint>();
    public DbSet<TeacherAbsence> TeacherAbsences => Set<TeacherAbsence>();
    public DbSet<SemesterPromotionRequest> SemesterPromotionRequests => Set<SemesterPromotionRequest>();
    public DbSet<SemesterPromotionStudent> SemesterPromotionStudents => Set<SemesterPromotionStudent>();
    public DbSet<StudentPromotionHistory> StudentPromotionHistories => Set<StudentPromotionHistory>();
    public DbSet<StudentStatusHistory> StudentStatusHistories => Set<StudentStatusHistory>();
    public DbSet<AiConversation> AiConversations => Set<AiConversation>();
    public DbSet<AiMessage> AiMessages => Set<AiMessage>();
    public DbSet<AiUsageLog> AiUsageLogs => Set<AiUsageLog>();
    public DbSet<AiKnowledgeDocument> AiKnowledgeDocuments => Set<AiKnowledgeDocument>();
    public DbSet<AiKnowledgeChunk> AiKnowledgeChunks => Set<AiKnowledgeChunk>();
    public DbSet<AiUserPreference> AiUserPreferences => Set<AiUserPreference>();

    protected override void ConfigureConventions(ModelConfigurationBuilder cb)
    {
        cb.Properties<Enum>().HaveConversion<string>().HaveMaxLength(40);
        cb.Properties<decimal>().HavePrecision(14, 2);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        // Soft-delete global filter for every BaseEntity
        foreach (var et in b.Model.GetEntityTypes().Where(t => typeof(BaseEntity).IsAssignableFrom(t.ClrType)))
        {
            var p = Expression.Parameter(et.ClrType, "e");
            var body = Expression.Equal(Expression.Property(p, nameof(BaseEntity.IsDeleted)), Expression.Constant(false));
            b.Entity(et.ClrType).HasQueryFilter(Expression.Lambda(body, p));
        }

        const string notDeleted = "\"IsDeleted\" = false";
        b.Entity<Department>().HasIndex(x => x.Code).IsUnique().HasFilter(notDeleted);
        b.Entity<Department>().HasOne(d => d.HodTeacher).WithMany().HasForeignKey(d => d.HodTeacherId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<Course>().HasIndex(x => x.Code).IsUnique().HasFilter(notDeleted);
        b.Entity<Subject>().HasIndex(x => x.Code).IsUnique().HasFilter(notDeleted);
        b.Entity<AcademicSession>().HasIndex(x => x.Name).IsUnique().HasFilter(notDeleted);
        b.Entity<Student>().HasIndex(x => x.RegistrationNo).IsUnique().HasFilter(notDeleted);
        b.Entity<Student>().HasIndex(x => x.StudentUniqueId).IsUnique().HasFilter("\"StudentUniqueId\" IS NOT NULL AND \"StudentUniqueId\" <> '' AND \"IsDeleted\" = false");
        b.Entity<Student>().HasIndex(x => x.AdmissionTrackingId);
        b.Entity<Student>().HasIndex(x => x.AdmissionRefNo);
        b.Entity<Student>().HasIndex(x => x.FullName);
        b.Entity<Student>().HasIndex(x => x.Cnic);
        b.Entity<Student>().HasOne(s => s.User).WithOne().HasForeignKey<Student>(s => s.UserId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<Admission>().ToTable(t =>
        {
            t.HasCheckConstraint("CK_Admissions_PreviousPercentage", "\"PreviousPercentage\" >= 0 AND \"PreviousPercentage\" <= 100");
            t.HasCheckConstraint("CK_Admissions_Marks", "\"TotalMarks\" IS NULL OR (\"TotalMarks\" > 0 AND (\"ObtainedMarks\" IS NULL OR (\"ObtainedMarks\" >= 0 AND \"ObtainedMarks\" <= \"TotalMarks\")))");
        });
        b.Entity<Admission>().HasIndex(x => x.ApplicationNo).IsUnique().HasFilter(notDeleted);
        b.Entity<Admission>().HasIndex(x => x.TrackingId);
        b.Entity<Admission>().HasIndex(x => x.StudentId);
        b.Entity<Admission>().HasIndex(x => new { x.NormalizedCnic, x.CourseId, x.AdmissionSessionCycleId })
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false AND \"NormalizedCnic\" IS NOT NULL AND \"NormalizedCnic\" <> '' AND \"CourseId\" IS NOT NULL AND \"AdmissionSessionCycleId\" IS NOT NULL AND \"Status\" <> 'Rejected' AND \"Status\" <> 'AdmissionCancelled'")
            .HasDatabaseName("IX_Admissions_ActiveDuplicate_Cnic_Course_Cycle");
        b.Entity<Admission>().HasIndex(x => x.Status);
        b.Entity<Admission>().HasIndex(x => x.AppliedOn);
        b.Entity<Admission>().HasIndex(x => x.NormalizedCnic);
        b.Entity<Admission>().HasIndex(x => x.Email);
        b.Entity<Admission>().HasOne(a => a.Department).WithMany().HasForeignKey(a => a.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Admission>().HasOne(a => a.Course).WithMany().HasForeignKey(a => a.CourseId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<Admission>().HasOne(a => a.Semester).WithMany().HasForeignKey(a => a.SemesterId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Admission>().HasOne(a => a.Section).WithMany().HasForeignKey(a => a.SectionId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Admission>().HasOne(a => a.ApplicantProfile).WithMany(p => p.Applications).HasForeignKey(a => a.ApplicantProfileId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<Admission>().HasOne(a => a.AdmissionSessionCycle).WithMany().HasForeignKey(a => a.AdmissionSessionCycleId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<Admission>().HasOne(a => a.AdmissionCategory).WithMany().HasForeignKey(a => a.AdmissionCategoryId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<Admission>().HasOne(a => a.ReviewedByUser).WithMany().HasForeignKey(a => a.ReviewedByUserId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<Admission>().HasOne(a => a.ApprovedByUser).WithMany().HasForeignKey(a => a.ApprovedByUserId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<AdmissionDocument>().HasOne(d => d.Admission).WithMany(a => a.Documents).HasForeignKey(d => d.AdmissionId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<AdmissionDocument>().HasIndex(d => d.AdmissionId);
        b.Entity<AdmissionStatusHistory>().HasOne(h => h.Admission).WithMany(a => a.StatusHistory).HasForeignKey(h => h.AdmissionId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<AdmissionStatusHistory>().HasOne(h => h.ChangedByUser).WithMany().HasForeignKey(h => h.ChangedByUserId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<AdmissionStatusHistory>().HasIndex(h => new { h.AdmissionId, h.ChangedAt });

        // Admission Management Module entities
        b.Entity<AdmissionSessionCycle>().HasIndex(x => x.Code).IsUnique().HasFilter(notDeleted);
        b.Entity<AdmissionApplicantProfile>().HasIndex(x => x.TrackingId).IsUnique().HasFilter(notDeleted);
        b.Entity<AdmissionApplicantProfile>().HasIndex(x => x.NormalizedCnic);
        b.Entity<AdmissionCategory>().HasIndex(x => x.Code).IsUnique().HasFilter(notDeleted);
        b.Entity<AdmissionSessionProgram>().HasIndex(x => new { x.AdmissionSessionCycleId, x.CourseId }).IsUnique().HasFilter(notDeleted);
        b.Entity<SeatQuota>().HasIndex(x => new { x.AdmissionSessionCycleId, x.CourseId, x.AdmissionCategoryId }).IsUnique().HasFilter(notDeleted);
        b.Entity<MeritCriterion>().HasIndex(x => new { x.AdmissionSessionCycleId, x.CourseId }).IsUnique().HasFilter(notDeleted);
        b.Entity<MeritListRound>().HasIndex(x => new { x.AdmissionSessionCycleId, x.CourseId, x.RoundNumber, x.Version }).IsUnique().HasFilter(notDeleted);
        b.Entity<MeritListEntry>().HasIndex(x => new { x.MeritListRoundId, x.AdmissionId }).IsUnique().HasFilter(notDeleted);
        b.Entity<MeritListEntry>().HasIndex(x => x.ApplicationNo);
        b.Entity<AdmissionOffer>().HasIndex(x => x.OfferCode).IsUnique().HasFilter(notDeleted);
        b.Entity<AdmissionOffer>().HasIndex(x => new { x.AdmissionId, x.MeritListRoundId }).IsUnique().HasFilter(notDeleted);
        b.Entity<AdmissionNotificationLog>().HasIndex(x => new { x.DeliveryStatus, x.Channel });
        b.Entity<AdmissionNotificationLog>().HasIndex(x => x.TrackingId);
        b.Entity<AdmissionAuditLog>().HasIndex(x => x.At);
        b.Entity<AdmissionAuditLog>().HasIndex(x => x.ApplicationNo);
        b.Entity<AdmissionAuditLog>().HasIndex(x => x.TrackingId);
        b.Entity<StudentFee>().HasOne(f => f.Admission).WithMany().HasForeignKey(f => f.AdmissionId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<StudentFee>().HasOne(f => f.AdmissionOffer).WithMany().HasForeignKey(f => f.AdmissionOfferId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<Teacher>().HasIndex(x => x.Email).IsUnique().HasFilter(notDeleted);
        b.Entity<Teacher>().HasIndex(x => x.TeacherCode).IsUnique().HasFilter("\"IsDeleted\" = false AND \"TeacherCode\" IS NOT NULL AND \"TeacherCode\" <> ''");
        b.Entity<Teacher>().HasOne(s => s.User).WithOne().HasForeignKey<Teacher>(s => s.UserId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<Enrollment>().HasIndex(x => new { x.StudentId, x.SubjectId, x.AcademicSessionId }).IsUnique().HasFilter(notDeleted);
        b.Entity<Attendance>().HasIndex(x => new { x.StudentId, x.SubjectId, x.Date }).IsUnique().HasFilter(notDeleted);
        b.Entity<Attendance>().HasIndex(x => x.Date);
        b.Entity<Mark>().HasIndex(x => new { x.ExaminationId, x.SubjectId, x.StudentId }).IsUnique().HasFilter(notDeleted);
        b.Entity<Mark>().ToTable(t =>
        {
            t.HasCheckConstraint("CK_Marks_ComponentRanges",
                "\"PresentationMarks\" >= 0 AND \"PresentationMarks\" <= 10 AND \"QuizMarks\" >= 0 AND \"QuizMarks\" <= 5 AND \"AssignmentMarks\" >= 0 AND \"AssignmentMarks\" <= 5 AND \"MidtermMarks\" >= 0 AND \"MidtermMarks\" <= 20 AND \"FinalMarks\" >= 0 AND \"FinalMarks\" <= 60 AND \"ObtainedMarks\" >= 0 AND \"TotalMarks\" > 0");
        });
        b.Entity<Result>().HasIndex(x => new { x.ExaminationId, x.StudentId }).IsUnique().HasFilter(notDeleted);
        b.Entity<ExamSchedule>().HasIndex(x => new { x.ExaminationId, x.SubjectId }).IsUnique().HasFilter(notDeleted);
        b.Entity<ExamSchedule>().HasOne(x => x.Invigilator).WithMany().HasForeignKey(x => x.InvigilatorTeacherId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<StudentFee>().HasIndex(x => x.InvoiceNo).IsUnique();
        b.Entity<Payment>().HasIndex(x => x.ReceiptNo).IsUnique();
        b.Entity<Book>().HasIndex(x => x.Isbn);
        b.Entity<BookCategory>().HasIndex(x => x.Name).IsUnique().HasFilter(notDeleted);
        b.Entity<Classroom>().HasIndex(x => x.Name).IsUnique().HasFilter(notDeleted);
        b.Entity<WebsiteSetting>().HasIndex(x => x.Key).IsUnique().HasFilter(notDeleted);
        b.Entity<WebsitePage>().HasIndex(x => x.Slug).IsUnique().HasFilter(notDeleted);
        b.Entity<WebsiteMenu>().HasOne(m => m.Parent).WithMany().HasForeignKey(m => m.ParentId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<Notice>().HasOne(n => n.Department).WithMany().HasForeignKey(n => n.DepartmentId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<Notice>().HasOne(n => n.Semester).WithMany().HasForeignKey(n => n.SemesterId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<Notification>().HasIndex(x => x.UserId);
        b.Entity<AuditLog>().HasIndex(x => x.At);

        b.Entity<AiConversation>().HasIndex(x => x.UserId);
        b.Entity<AiConversation>().HasIndex(x => x.TrackingId);
        b.Entity<AiMessage>().HasIndex(x => x.ConversationId);
        b.Entity<AiUsageLog>().HasIndex(x => x.CreatedAt);
        b.Entity<AiKnowledgeDocument>().HasIndex(x => x.Category);
        b.Entity<AiKnowledgeChunk>().HasIndex(x => x.DocumentId);
        b.Entity<AiUserPreference>().HasIndex(x => x.UserId).IsUnique();

        // Avoid cascade-delete cycles: restrict everything by default, soft-delete is used instead
        foreach (var fk in b.Model.GetEntityTypes().SelectMany(t => t.GetForeignKeys()).Where(f => f.DeleteBehavior == DeleteBehavior.Cascade && !f.DeclaringEntityType.ClrType.Namespace!.StartsWith("Microsoft")))
            fk.DeleteBehavior = DeleteBehavior.Restrict;
    }

    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        foreach (var e in ChangeTracker.Entries<BaseEntity>())
        {
            if (e.State == EntityState.Modified) e.Entity.UpdatedAt = DateTime.UtcNow;
            else if (e.State == EntityState.Added) e.Entity.CreatedAt = DateTime.UtcNow;
        }
        return base.SaveChangesAsync(ct);
    }
}
