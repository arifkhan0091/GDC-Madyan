using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CollegeMS.Migrations
{
    /// <inheritdoc />
    public partial class AddComprehensiveAdmissionModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StudentFees_Students_StudentId",
                table: "StudentFees");

            migrationBuilder.DropIndex(
                name: "IX_Admissions_ActiveDuplicate_Cnic_Dept_Session",
                table: "Admissions");

            migrationBuilder.AddColumn<string>(
                name: "AdmissionTrackingId",
                table: "Students",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StudentUniqueId",
                table: "Students",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "StudentId",
                table: "StudentFees",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddColumn<int>(
                name: "AdmissionId",
                table: "StudentFees",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AdmissionOfferId",
                table: "StudentFees",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AdmissionSessionCycleId",
                table: "StudentFees",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsAdmissionInvoice",
                table: "StudentFees",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "EvidenceFilePath",
                table: "Payments",
                type: "character varying(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsRefunded",
                table: "Payments",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsVerified",
                table: "Payments",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "RefundAmount",
                table: "Payments",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "RefundReason",
                table: "Payments",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RefundedAt",
                table: "Payments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "VerifiedAt",
                table: "Payments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerifiedByName",
                table: "Payments",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AdmissionFeeHeadType",
                table: "FeeStructures",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AdmissionSessionCycleId",
                table: "FeeStructures",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AdmissionRequirements",
                table: "Courses",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DegreeLevel",
                table: "Courses",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "EligibilityCriteria",
                table: "Courses",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsAdmissionOpen",
                table: "Courses",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "Courses",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "TotalCreditHours",
                table: "Courses",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TotalSemesters",
                table: "Courses",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AlterColumn<string>(
                name: "PasswordResetToken",
                table: "AspNetUsers",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldNullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AdmissionCategoryId",
                table: "Admissions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AdmissionSessionCycleId",
                table: "Admissions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ApplicantProfileId",
                table: "Admissions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CurrentMeritRound",
                table: "Admissions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "District",
                table: "Admissions",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DuplicateFlagNotes",
                table: "Admissions",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "InterObtainedMarks",
                table: "Admissions",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "InterPassingYear",
                table: "Admissions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "InterPercentage",
                table: "Admissions",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "InterTotalMarks",
                table: "Admissions",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsIncomplete",
                table: "Admissions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "MatricObtainedMarks",
                table: "Admissions",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MatricPassingYear",
                table: "Admissions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MatricPercentage",
                table: "Admissions",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MatricTotalMarks",
                table: "Admissions",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MeritLifecycleStatus",
                table: "Admissions",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "MeritScore",
                table: "Admissions",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TrackingId",
                table: "Admissions",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerificationStatus",
                table: "Admissions",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "AdmissionApplicantProfiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TrackingId = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ApplicantName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    FatherName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Gender = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    DateOfBirth = table.Column<DateOnly>(type: "date", nullable: false),
                    Cnic = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    NormalizedCnic = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    GuardianPhone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    Email = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    District = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Domicile = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    City = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdmissionApplicantProfiles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AdmissionAuditLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    At = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EntityType = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    EntityId = table.Column<int>(type: "integer", nullable: true),
                    ApplicationNo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    TrackingId = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    Action = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    PreviousValue = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    UpdatedValue = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    PerformedByUserId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    PerformedByName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Details = table.Column<string>(type: "character varying(600)", maxLength: 600, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdmissionAuditLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AdmissionCategories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Description = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    DefaultSeatPercentage = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    RequiresDistrictMatch = table.Column<bool>(type: "boolean", nullable: false),
                    RequiresQuotaDocument = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdmissionCategories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AdmissionSessionCycles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    AcademicSessionId = table.Column<int>(type: "integer", nullable: true),
                    ApplicationStartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ApplicationEndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    AdmissionDeadline = table.Column<DateOnly>(type: "date", nullable: false),
                    FeeSubmissionDeadline = table.Column<DateOnly>(type: "date", nullable: false),
                    IsApplicationsOpen = table.Column<bool>(type: "boolean", nullable: false),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdmissionSessionCycles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdmissionSessionCycles_AcademicSessions_AcademicSessionId",
                        column: x => x.AcademicSessionId,
                        principalTable: "AcademicSessions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "AdmissionSessionPrograms",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AdmissionSessionCycleId = table.Column<int>(type: "integer", nullable: false),
                    CourseId = table.Column<int>(type: "integer", nullable: false),
                    TotalSeats = table.Column<int>(type: "integer", nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    Notes = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdmissionSessionPrograms", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdmissionSessionPrograms_AdmissionSessionCycles_AdmissionSe~",
                        column: x => x.AdmissionSessionCycleId,
                        principalTable: "AdmissionSessionCycles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdmissionSessionPrograms_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MeritCriteria",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AdmissionSessionCycleId = table.Column<int>(type: "integer", nullable: false),
                    CourseId = table.Column<int>(type: "integer", nullable: true),
                    MatricWeightagePercent = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    InterWeightagePercent = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    EntryTestWeightagePercent = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    MinMatricPercentage = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    MinInterPercentage = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    EligibleDistricts = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    RequireQuotaDocument = table.Column<bool>(type: "boolean", nullable: false),
                    RequireVerifiedStatus = table.Column<bool>(type: "boolean", nullable: false),
                    TieBreaker1 = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    TieBreaker2 = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    TieBreaker3 = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    RequiredDocumentsCsv = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    DefaultOfferValidityDays = table.Column<int>(type: "integer", nullable: false),
                    FormulaDescription = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MeritCriteria", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MeritCriteria_AdmissionSessionCycles_AdmissionSessionCycleId",
                        column: x => x.AdmissionSessionCycleId,
                        principalTable: "AdmissionSessionCycles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MeritCriteria_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MeritListRounds",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AdmissionSessionCycleId = table.Column<int>(type: "integer", nullable: false),
                    CourseId = table.Column<int>(type: "integer", nullable: false),
                    RoundNumber = table.Column<int>(type: "integer", nullable: false),
                    RoundTitle = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    IsLatestForRound = table.Column<bool>(type: "boolean", nullable: false),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    TotalProgramSeats = table.Column<int>(type: "integer", nullable: false),
                    PreviouslyEnrolledCount = table.Column<int>(type: "integer", nullable: false),
                    AvailableSeatsThisRound = table.Column<int>(type: "integer", nullable: false),
                    SelectedCount = table.Column<int>(type: "integer", nullable: false),
                    WaitingCount = table.Column<int>(type: "integer", nullable: false),
                    CutoffPercentage = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    FeeSubmissionDeadline = table.Column<DateOnly>(type: "date", nullable: true),
                    OfferExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    GeneratedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GeneratedByName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ApprovedByName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    PublishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PublishedByName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MeritListRounds", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MeritListRounds_AdmissionSessionCycles_AdmissionSessionCycl~",
                        column: x => x.AdmissionSessionCycleId,
                        principalTable: "AdmissionSessionCycles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MeritListRounds_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SeatQuotas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AdmissionSessionCycleId = table.Column<int>(type: "integer", nullable: false),
                    CourseId = table.Column<int>(type: "integer", nullable: false),
                    AdmissionCategoryId = table.Column<int>(type: "integer", nullable: false),
                    AllocatedSeats = table.Column<int>(type: "integer", nullable: false),
                    IsVisible = table.Column<bool>(type: "boolean", nullable: false),
                    HiddenInRoundsCsv = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SeatQuotas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SeatQuotas_AdmissionCategories_AdmissionCategoryId",
                        column: x => x.AdmissionCategoryId,
                        principalTable: "AdmissionCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SeatQuotas_AdmissionSessionCycles_AdmissionSessionCycleId",
                        column: x => x.AdmissionSessionCycleId,
                        principalTable: "AdmissionSessionCycles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SeatQuotas_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MeritListEntries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    MeritListRoundId = table.Column<int>(type: "integer", nullable: false),
                    AdmissionId = table.Column<int>(type: "integer", nullable: false),
                    ApplicationNo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    AdmissionCategoryId = table.Column<int>(type: "integer", nullable: true),
                    Rank = table.Column<int>(type: "integer", nullable: false),
                    MeritPercentage = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    MatricScorePart = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    InterScorePart = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    SelectionStatus = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    IsManuallyEdited = table.Column<bool>(type: "boolean", nullable: false),
                    Remarks = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MeritListEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MeritListEntries_AdmissionCategories_AdmissionCategoryId",
                        column: x => x.AdmissionCategoryId,
                        principalTable: "AdmissionCategories",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MeritListEntries_Admissions_AdmissionId",
                        column: x => x.AdmissionId,
                        principalTable: "Admissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MeritListEntries_MeritListRounds_MeritListRoundId",
                        column: x => x.MeritListRoundId,
                        principalTable: "MeritListRounds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MeritListHistories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    MeritListRoundId = table.Column<int>(type: "integer", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    Action = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    SummarySnapshot = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    PerformedByUserId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    PerformedByName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    PerformedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MeritListHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MeritListHistories_MeritListRounds_MeritListRoundId",
                        column: x => x.MeritListRoundId,
                        principalTable: "MeritListRounds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "NotificationLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AdmissionId = table.Column<int>(type: "integer", nullable: true),
                    MeritListRoundId = table.Column<int>(type: "integer", nullable: true),
                    TrackingId = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    ApplicationNo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    NotificationType = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Channel = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Recipient = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    Subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Message = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    DeliveryStatus = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    FailureReason = table.Column<string>(type: "character varying(600)", maxLength: 600, nullable: true),
                    RetryCount = table.Column<int>(type: "integer", nullable: false),
                    SentAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastTriedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NotificationLogs_Admissions_AdmissionId",
                        column: x => x.AdmissionId,
                        principalTable: "Admissions",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_NotificationLogs_MeritListRounds_MeritListRoundId",
                        column: x => x.MeritListRoundId,
                        principalTable: "MeritListRounds",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "AdmissionOffers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AdmissionId = table.Column<int>(type: "integer", nullable: false),
                    MeritListRoundId = table.Column<int>(type: "integer", nullable: false),
                    MeritListEntryId = table.Column<int>(type: "integer", nullable: false),
                    CourseId = table.Column<int>(type: "integer", nullable: false),
                    AdmissionCategoryId = table.Column<int>(type: "integer", nullable: true),
                    OfferCode = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    OfferDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    AcceptedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CancelReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdmissionOffers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdmissionOffers_AdmissionCategories_AdmissionCategoryId",
                        column: x => x.AdmissionCategoryId,
                        principalTable: "AdmissionCategories",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_AdmissionOffers_Admissions_AdmissionId",
                        column: x => x.AdmissionId,
                        principalTable: "Admissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdmissionOffers_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdmissionOffers_MeritListEntries_MeritListEntryId",
                        column: x => x.MeritListEntryId,
                        principalTable: "MeritListEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdmissionOffers_MeritListRounds_MeritListRoundId",
                        column: x => x.MeritListRoundId,
                        principalTable: "MeritListRounds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Timetables_AcademicSessionId",
                table: "Timetables",
                column: "AcademicSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_Students_AdmissionTrackingId",
                table: "Students",
                column: "AdmissionTrackingId");

            migrationBuilder.CreateIndex(
                name: "IX_Students_StudentUniqueId",
                table: "Students",
                column: "StudentUniqueId",
                unique: true,
                filter: "\"StudentUniqueId\" IS NOT NULL AND \"StudentUniqueId\" <> '' AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_StudentFees_AdmissionId",
                table: "StudentFees",
                column: "AdmissionId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentFees_AdmissionOfferId",
                table: "StudentFees",
                column: "AdmissionOfferId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentFees_AdmissionSessionCycleId",
                table: "StudentFees",
                column: "AdmissionSessionCycleId");

            migrationBuilder.CreateIndex(
                name: "IX_FeeStructures_AdmissionSessionCycleId",
                table: "FeeStructures",
                column: "AdmissionSessionCycleId");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_ActiveDuplicate_Cnic_Course_Cycle",
                table: "Admissions",
                columns: new[] { "NormalizedCnic", "CourseId", "AdmissionSessionCycleId" },
                unique: true,
                filter: "\"IsDeleted\" = false AND \"NormalizedCnic\" IS NOT NULL AND \"NormalizedCnic\" <> '' AND \"CourseId\" IS NOT NULL AND \"AdmissionSessionCycleId\" IS NOT NULL AND \"Status\" <> 'Rejected' AND \"Status\" <> 'AdmissionCancelled'");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_AdmissionCategoryId",
                table: "Admissions",
                column: "AdmissionCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_AdmissionSessionCycleId",
                table: "Admissions",
                column: "AdmissionSessionCycleId");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_ApplicantProfileId",
                table: "Admissions",
                column: "ApplicantProfileId");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_TrackingId",
                table: "Admissions",
                column: "TrackingId");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionApplicantProfiles_NormalizedCnic",
                table: "AdmissionApplicantProfiles",
                column: "NormalizedCnic");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionApplicantProfiles_TrackingId",
                table: "AdmissionApplicantProfiles",
                column: "TrackingId",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionAuditLogs_ApplicationNo",
                table: "AdmissionAuditLogs",
                column: "ApplicationNo");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionAuditLogs_At",
                table: "AdmissionAuditLogs",
                column: "At");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionAuditLogs_TrackingId",
                table: "AdmissionAuditLogs",
                column: "TrackingId");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionCategories_Code",
                table: "AdmissionCategories",
                column: "Code",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionOffers_AdmissionCategoryId",
                table: "AdmissionOffers",
                column: "AdmissionCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionOffers_AdmissionId_MeritListRoundId",
                table: "AdmissionOffers",
                columns: new[] { "AdmissionId", "MeritListRoundId" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionOffers_CourseId",
                table: "AdmissionOffers",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionOffers_MeritListEntryId",
                table: "AdmissionOffers",
                column: "MeritListEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionOffers_MeritListRoundId",
                table: "AdmissionOffers",
                column: "MeritListRoundId");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionOffers_OfferCode",
                table: "AdmissionOffers",
                column: "OfferCode",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionSessionCycles_AcademicSessionId",
                table: "AdmissionSessionCycles",
                column: "AcademicSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionSessionCycles_Code",
                table: "AdmissionSessionCycles",
                column: "Code",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionSessionPrograms_AdmissionSessionCycleId_CourseId",
                table: "AdmissionSessionPrograms",
                columns: new[] { "AdmissionSessionCycleId", "CourseId" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionSessionPrograms_CourseId",
                table: "AdmissionSessionPrograms",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_MeritCriteria_AdmissionSessionCycleId_CourseId",
                table: "MeritCriteria",
                columns: new[] { "AdmissionSessionCycleId", "CourseId" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_MeritCriteria_CourseId",
                table: "MeritCriteria",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_MeritListEntries_AdmissionCategoryId",
                table: "MeritListEntries",
                column: "AdmissionCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_MeritListEntries_AdmissionId",
                table: "MeritListEntries",
                column: "AdmissionId");

            migrationBuilder.CreateIndex(
                name: "IX_MeritListEntries_ApplicationNo",
                table: "MeritListEntries",
                column: "ApplicationNo");

            migrationBuilder.CreateIndex(
                name: "IX_MeritListEntries_MeritListRoundId_AdmissionId",
                table: "MeritListEntries",
                columns: new[] { "MeritListRoundId", "AdmissionId" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_MeritListHistories_MeritListRoundId",
                table: "MeritListHistories",
                column: "MeritListRoundId");

            migrationBuilder.CreateIndex(
                name: "IX_MeritListRounds_AdmissionSessionCycleId_CourseId_RoundNumbe~",
                table: "MeritListRounds",
                columns: new[] { "AdmissionSessionCycleId", "CourseId", "RoundNumber", "Version" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_MeritListRounds_CourseId",
                table: "MeritListRounds",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationLogs_AdmissionId",
                table: "NotificationLogs",
                column: "AdmissionId");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationLogs_DeliveryStatus_Channel",
                table: "NotificationLogs",
                columns: new[] { "DeliveryStatus", "Channel" });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationLogs_MeritListRoundId",
                table: "NotificationLogs",
                column: "MeritListRoundId");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationLogs_TrackingId",
                table: "NotificationLogs",
                column: "TrackingId");

            migrationBuilder.CreateIndex(
                name: "IX_SeatQuotas_AdmissionCategoryId",
                table: "SeatQuotas",
                column: "AdmissionCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_SeatQuotas_AdmissionSessionCycleId_CourseId_AdmissionCatego~",
                table: "SeatQuotas",
                columns: new[] { "AdmissionSessionCycleId", "CourseId", "AdmissionCategoryId" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_SeatQuotas_CourseId",
                table: "SeatQuotas",
                column: "CourseId");

            migrationBuilder.AddForeignKey(
                name: "FK_Admissions_AdmissionApplicantProfiles_ApplicantProfileId",
                table: "Admissions",
                column: "ApplicantProfileId",
                principalTable: "AdmissionApplicantProfiles",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Admissions_AdmissionCategories_AdmissionCategoryId",
                table: "Admissions",
                column: "AdmissionCategoryId",
                principalTable: "AdmissionCategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Admissions_AdmissionSessionCycles_AdmissionSessionCycleId",
                table: "Admissions",
                column: "AdmissionSessionCycleId",
                principalTable: "AdmissionSessionCycles",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_FeeStructures_AdmissionSessionCycles_AdmissionSessionCycleId",
                table: "FeeStructures",
                column: "AdmissionSessionCycleId",
                principalTable: "AdmissionSessionCycles",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_StudentFees_AdmissionOffers_AdmissionOfferId",
                table: "StudentFees",
                column: "AdmissionOfferId",
                principalTable: "AdmissionOffers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_StudentFees_AdmissionSessionCycles_AdmissionSessionCycleId",
                table: "StudentFees",
                column: "AdmissionSessionCycleId",
                principalTable: "AdmissionSessionCycles",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_StudentFees_Admissions_AdmissionId",
                table: "StudentFees",
                column: "AdmissionId",
                principalTable: "Admissions",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_StudentFees_Students_StudentId",
                table: "StudentFees",
                column: "StudentId",
                principalTable: "Students",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Timetables_AcademicSessions_AcademicSessionId",
                table: "Timetables",
                column: "AcademicSessionId",
                principalTable: "AcademicSessions",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Admissions_AdmissionApplicantProfiles_ApplicantProfileId",
                table: "Admissions");

            migrationBuilder.DropForeignKey(
                name: "FK_Admissions_AdmissionCategories_AdmissionCategoryId",
                table: "Admissions");

            migrationBuilder.DropForeignKey(
                name: "FK_Admissions_AdmissionSessionCycles_AdmissionSessionCycleId",
                table: "Admissions");

            migrationBuilder.DropForeignKey(
                name: "FK_FeeStructures_AdmissionSessionCycles_AdmissionSessionCycleId",
                table: "FeeStructures");

            migrationBuilder.DropForeignKey(
                name: "FK_StudentFees_AdmissionOffers_AdmissionOfferId",
                table: "StudentFees");

            migrationBuilder.DropForeignKey(
                name: "FK_StudentFees_AdmissionSessionCycles_AdmissionSessionCycleId",
                table: "StudentFees");

            migrationBuilder.DropForeignKey(
                name: "FK_StudentFees_Admissions_AdmissionId",
                table: "StudentFees");

            migrationBuilder.DropForeignKey(
                name: "FK_StudentFees_Students_StudentId",
                table: "StudentFees");

            migrationBuilder.DropForeignKey(
                name: "FK_Timetables_AcademicSessions_AcademicSessionId",
                table: "Timetables");

            migrationBuilder.DropTable(
                name: "AdmissionApplicantProfiles");

            migrationBuilder.DropTable(
                name: "AdmissionAuditLogs");

            migrationBuilder.DropTable(
                name: "AdmissionOffers");

            migrationBuilder.DropTable(
                name: "AdmissionSessionPrograms");

            migrationBuilder.DropTable(
                name: "MeritCriteria");

            migrationBuilder.DropTable(
                name: "MeritListHistories");

            migrationBuilder.DropTable(
                name: "NotificationLogs");

            migrationBuilder.DropTable(
                name: "SeatQuotas");

            migrationBuilder.DropTable(
                name: "MeritListEntries");

            migrationBuilder.DropTable(
                name: "AdmissionCategories");

            migrationBuilder.DropTable(
                name: "MeritListRounds");

            migrationBuilder.DropTable(
                name: "AdmissionSessionCycles");

            migrationBuilder.DropIndex(
                name: "IX_Timetables_AcademicSessionId",
                table: "Timetables");

            migrationBuilder.DropIndex(
                name: "IX_Students_AdmissionTrackingId",
                table: "Students");

            migrationBuilder.DropIndex(
                name: "IX_Students_StudentUniqueId",
                table: "Students");

            migrationBuilder.DropIndex(
                name: "IX_StudentFees_AdmissionId",
                table: "StudentFees");

            migrationBuilder.DropIndex(
                name: "IX_StudentFees_AdmissionOfferId",
                table: "StudentFees");

            migrationBuilder.DropIndex(
                name: "IX_StudentFees_AdmissionSessionCycleId",
                table: "StudentFees");

            migrationBuilder.DropIndex(
                name: "IX_FeeStructures_AdmissionSessionCycleId",
                table: "FeeStructures");

            migrationBuilder.DropIndex(
                name: "IX_Admissions_ActiveDuplicate_Cnic_Course_Cycle",
                table: "Admissions");

            migrationBuilder.DropIndex(
                name: "IX_Admissions_AdmissionCategoryId",
                table: "Admissions");

            migrationBuilder.DropIndex(
                name: "IX_Admissions_AdmissionSessionCycleId",
                table: "Admissions");

            migrationBuilder.DropIndex(
                name: "IX_Admissions_ApplicantProfileId",
                table: "Admissions");

            migrationBuilder.DropIndex(
                name: "IX_Admissions_TrackingId",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "AcademicSessionId",
                table: "Timetables");

            migrationBuilder.DropColumn(
                name: "AdditionalDepartmentIds",
                table: "Teachers");

            migrationBuilder.DropColumn(
                name: "AdmissionTrackingId",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "StudentUniqueId",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "AdmissionId",
                table: "StudentFees");

            migrationBuilder.DropColumn(
                name: "AdmissionOfferId",
                table: "StudentFees");

            migrationBuilder.DropColumn(
                name: "AdmissionSessionCycleId",
                table: "StudentFees");

            migrationBuilder.DropColumn(
                name: "IsAdmissionInvoice",
                table: "StudentFees");

            migrationBuilder.DropColumn(
                name: "EvidenceFilePath",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "IsRefunded",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "IsVerified",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "RefundAmount",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "RefundReason",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "RefundedAt",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "VerifiedAt",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "VerifiedByName",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "AdmissionFeeHeadType",
                table: "FeeStructures");

            migrationBuilder.DropColumn(
                name: "AdmissionSessionCycleId",
                table: "FeeStructures");

            migrationBuilder.DropColumn(
                name: "AdmissionRequirements",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "DegreeLevel",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "EligibilityCriteria",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "IsAdmissionOpen",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "TotalCreditHours",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "TotalSemesters",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "AdmissionCategoryId",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "AdmissionSessionCycleId",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "ApplicantProfileId",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "CurrentMeritRound",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "District",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "DuplicateFlagNotes",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "InterObtainedMarks",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "InterPassingYear",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "InterPercentage",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "InterTotalMarks",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "IsIncomplete",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "MatricObtainedMarks",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "MatricPassingYear",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "MatricPercentage",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "MatricTotalMarks",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "MeritLifecycleStatus",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "MeritScore",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "TrackingId",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "VerificationStatus",
                table: "Admissions");

            migrationBuilder.AlterColumn<int>(
                name: "StudentId",
                table: "StudentFees",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "PasswordResetToken",
                table: "AspNetUsers",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(128)",
                oldMaxLength: 128,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_ActiveDuplicate_Cnic_Dept_Session",
                table: "Admissions",
                columns: new[] { "NormalizedCnic", "DepartmentId", "AcademicSessionId" },
                unique: true,
                filter: "\"IsDeleted\" = false AND \"NormalizedCnic\" IS NOT NULL AND \"NormalizedCnic\" <> '' AND \"DepartmentId\" IS NOT NULL AND \"Status\" <> 'Rejected'");

            migrationBuilder.AddForeignKey(
                name: "FK_StudentFees_Students_StudentId",
                table: "StudentFees",
                column: "StudentId",
                principalTable: "Students",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
