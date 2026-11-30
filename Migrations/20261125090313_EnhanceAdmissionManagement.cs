using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CollegeMS.Migrations
{
    /// <inheritdoc />
    public partial class EnhanceAdmissionManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Admissions_StudentId",
                table: "Admissions");

            migrationBuilder.AddColumn<string>(
                name: "AdminNotes",
                table: "Admissions",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ApplicationNo",
                table: "Admissions",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "ApprovedAt",
                table: "Admissions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ApprovedByName",
                table: "Admissions",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ApprovedByUserId",
                table: "Admissions",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BoardOrUniversity",
                table: "Admissions",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "City",
                table: "Admissions",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CorrectionNotes",
                table: "Admissions",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CorrectionSubmittedAt",
                table: "Admissions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DepartmentId",
                table: "Admissions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Domicile",
                table: "Admissions",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "EnrolledAt",
                table: "Admissions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GuardianPhone",
                table: "Admissions",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NormalizedCnic",
                table: "Admissions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ObtainedMarks",
                table: "Admissions",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PassingYear",
                table: "Admissions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PreviousInstitution",
                table: "Admissions",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PreviousQualification",
                table: "Admissions",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PreviousRollNo",
                table: "Admissions",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RejectionReason",
                table: "Admissions",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReviewedAt",
                table: "Admissions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewedByName",
                table: "Admissions",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewedByUserId",
                table: "Admissions",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SectionId",
                table: "Admissions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SemesterId",
                table: "Admissions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalMarks",
                table: "Admissions",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TrackingToken",
                table: "Admissions",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AdmissionDocuments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AdmissionId = table.Column<int>(type: "integer", nullable: false),
                    DocumentType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    OriginalFileName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    StoredFileName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    RelativeStoragePath = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    ContentType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    FileSize = table.Column<long>(type: "bigint", nullable: false),
                    IsVerified = table.Column<bool>(type: "boolean", nullable: false),
                    VerifiedByName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    VerifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReviewNote = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdmissionDocuments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdmissionDocuments_Admissions_AdmissionId",
                        column: x => x.AdmissionId,
                        principalTable: "Admissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AdmissionStatusHistories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AdmissionId = table.Column<int>(type: "integer", nullable: false),
                    FromStatus = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    ToStatus = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Action = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ChangedByUserId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ChangedByName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    ChangedByRole = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdmissionStatusHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdmissionStatusHistories_Admissions_AdmissionId",
                        column: x => x.AdmissionId,
                        principalTable: "Admissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdmissionStatusHistories_AspNetUsers_ChangedByUserId",
                        column: x => x.ChangedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.Sql(@"
                UPDATE ""Admissions""
                SET ""ApplicationNo"" = 'ADM-' || EXTRACT(YEAR FROM ""AppliedOn"")::int || '-' || LPAD(""Id""::text, 5, '0'),
                    ""DepartmentId"" = COALESCE(""DepartmentId"", (SELECT ""DepartmentId"" FROM ""Courses"" WHERE ""Courses"".""Id"" = ""Admissions"".""CourseId"")),
                    ""NormalizedCnic"" = NULLIF(REGEXP_REPLACE(COALESCE(""Cnic"", ''), '[^0-9]', '', 'g'), ''),
                    ""TrackingToken"" = COALESCE(""TrackingToken"", md5(random()::text || clock_timestamp()::text || ""Id""::text))
                WHERE ""ApplicationNo"" IS NULL OR ""ApplicationNo"" = '';

                UPDATE ""WebsitePages"" SET ""IsPublished"" = true WHERE ""Slug"" = 'admissions' AND ""PageType"" = 'Admission';
                UPDATE ""WebsiteMenus"" SET ""IsActive"" = true WHERE ""Url"" = '/p/admissions';
            ");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_ActiveDuplicate_Cnic_Course_Session",
                table: "Admissions",
                columns: new[] { "NormalizedCnic", "CourseId", "AcademicSessionId" },
                unique: true,
                filter: "\"IsDeleted\" = false AND \"NormalizedCnic\" IS NOT NULL AND \"NormalizedCnic\" <> '' AND \"Status\" <> 'Rejected'");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_ApplicationNo",
                table: "Admissions",
                column: "ApplicationNo",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_AppliedOn",
                table: "Admissions",
                column: "AppliedOn");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_ApprovedByUserId",
                table: "Admissions",
                column: "ApprovedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_DepartmentId",
                table: "Admissions",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_Email",
                table: "Admissions",
                column: "Email");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_NormalizedCnic",
                table: "Admissions",
                column: "NormalizedCnic");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_ReviewedByUserId",
                table: "Admissions",
                column: "ReviewedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_SectionId",
                table: "Admissions",
                column: "SectionId");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_SemesterId",
                table: "Admissions",
                column: "SemesterId");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_Status",
                table: "Admissions",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_StudentId",
                table: "Admissions",
                column: "StudentId",
                unique: true,
                filter: "\"StudentId\" IS NOT NULL AND \"IsDeleted\" = false");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Admissions_Marks",
                table: "Admissions",
                sql: "\"TotalMarks\" IS NULL OR (\"TotalMarks\" > 0 AND (\"ObtainedMarks\" IS NULL OR (\"ObtainedMarks\" >= 0 AND \"ObtainedMarks\" <= \"TotalMarks\")))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Admissions_PreviousPercentage",
                table: "Admissions",
                sql: "\"PreviousPercentage\" >= 0 AND \"PreviousPercentage\" <= 100");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionDocuments_AdmissionId",
                table: "AdmissionDocuments",
                column: "AdmissionId");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionStatusHistories_AdmissionId_ChangedAt",
                table: "AdmissionStatusHistories",
                columns: new[] { "AdmissionId", "ChangedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AdmissionStatusHistories_ChangedByUserId",
                table: "AdmissionStatusHistories",
                column: "ChangedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Admissions_AspNetUsers_ApprovedByUserId",
                table: "Admissions",
                column: "ApprovedByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Admissions_AspNetUsers_ReviewedByUserId",
                table: "Admissions",
                column: "ReviewedByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Admissions_Departments_DepartmentId",
                table: "Admissions",
                column: "DepartmentId",
                principalTable: "Departments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Admissions_Sections_SectionId",
                table: "Admissions",
                column: "SectionId",
                principalTable: "Sections",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Admissions_Semesters_SemesterId",
                table: "Admissions",
                column: "SemesterId",
                principalTable: "Semesters",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Admissions_AspNetUsers_ApprovedByUserId",
                table: "Admissions");

            migrationBuilder.DropForeignKey(
                name: "FK_Admissions_AspNetUsers_ReviewedByUserId",
                table: "Admissions");

            migrationBuilder.DropForeignKey(
                name: "FK_Admissions_Departments_DepartmentId",
                table: "Admissions");

            migrationBuilder.DropForeignKey(
                name: "FK_Admissions_Sections_SectionId",
                table: "Admissions");

            migrationBuilder.DropForeignKey(
                name: "FK_Admissions_Semesters_SemesterId",
                table: "Admissions");

            migrationBuilder.DropTable(
                name: "AdmissionDocuments");

            migrationBuilder.DropTable(
                name: "AdmissionStatusHistories");

            migrationBuilder.DropIndex(
                name: "IX_Admissions_ActiveDuplicate_Cnic_Course_Session",
                table: "Admissions");

            migrationBuilder.DropIndex(
                name: "IX_Admissions_ApplicationNo",
                table: "Admissions");

            migrationBuilder.DropIndex(
                name: "IX_Admissions_AppliedOn",
                table: "Admissions");

            migrationBuilder.DropIndex(
                name: "IX_Admissions_ApprovedByUserId",
                table: "Admissions");

            migrationBuilder.DropIndex(
                name: "IX_Admissions_DepartmentId",
                table: "Admissions");

            migrationBuilder.DropIndex(
                name: "IX_Admissions_Email",
                table: "Admissions");

            migrationBuilder.DropIndex(
                name: "IX_Admissions_NormalizedCnic",
                table: "Admissions");

            migrationBuilder.DropIndex(
                name: "IX_Admissions_ReviewedByUserId",
                table: "Admissions");

            migrationBuilder.DropIndex(
                name: "IX_Admissions_SectionId",
                table: "Admissions");

            migrationBuilder.DropIndex(
                name: "IX_Admissions_SemesterId",
                table: "Admissions");

            migrationBuilder.DropIndex(
                name: "IX_Admissions_Status",
                table: "Admissions");

            migrationBuilder.DropIndex(
                name: "IX_Admissions_StudentId",
                table: "Admissions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Admissions_Marks",
                table: "Admissions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Admissions_PreviousPercentage",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "AdminNotes",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "ApplicationNo",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "ApprovedAt",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "ApprovedByName",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "ApprovedByUserId",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "BoardOrUniversity",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "City",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "CorrectionNotes",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "CorrectionSubmittedAt",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "DepartmentId",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "Domicile",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "EnrolledAt",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "GuardianPhone",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "NormalizedCnic",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "ObtainedMarks",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "PassingYear",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "PreviousInstitution",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "PreviousQualification",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "PreviousRollNo",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "RejectionReason",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "ReviewedByName",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "ReviewedByUserId",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "SectionId",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "SemesterId",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "TotalMarks",
                table: "Admissions");

            migrationBuilder.DropColumn(
                name: "TrackingToken",
                table: "Admissions");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_StudentId",
                table: "Admissions",
                column: "StudentId");
        }
    }
}
