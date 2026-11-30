using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CollegeMS.Migrations
{
    /// <inheritdoc />
    public partial class AddErpSyncFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TeacherCode",
                table: "Teachers",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AdmissionRefNo",
                table: "Students",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsCurrent",
                table: "Semesters",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Departments",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.Sql(@"
                UPDATE ""Departments"" SET ""IsActive"" = true;
                UPDATE ""Teachers"" SET ""TeacherCode"" = 'TCH-' || LPAD(""Id""::text, 4, '0') WHERE ""TeacherCode"" IS NULL OR ""TeacherCode"" = '';
                UPDATE ""Students"" s SET ""AdmissionRefNo"" = a.""ApplicationNo""
                FROM ""Admissions"" a
                WHERE a.""StudentId"" = s.""Id"" AND (s.""AdmissionRefNo"" IS NULL OR s.""AdmissionRefNo"" = '');
                UPDATE ""Semesters"" SET ""IsCurrent"" = true
                WHERE ""Number"" = 1 AND ""IsDeleted"" = false
                  AND NOT EXISTS (SELECT 1 FROM ""Semesters"" WHERE ""IsCurrent"" = true AND ""IsDeleted"" = false);

                INSERT INTO ""WebsiteSettings"" (""Key"", ""Value"", ""Group"", ""CreatedAt"", ""IsDeleted"")
                SELECT v.k, v.val, 'PublicAdmissions', NOW(), false
                FROM (VALUES
                    ('AdmissionsOpen', 'true'),
                    ('AdmissionAnnouncementText', 'Admissions Open 2026-2027'),
                    ('ShowStatStudents', 'true'),
                    ('ShowStatTeachers', 'true'),
                    ('ShowStatDepartments', 'true'),
                    ('ShowStatPrograms', 'true')
                ) AS v(k, val)
                WHERE NOT EXISTS (
                    SELECT 1 FROM ""WebsiteSettings"" ws WHERE ws.""Key"" = v.k AND ws.""IsDeleted"" = false
                );
            ");

            migrationBuilder.CreateIndex(
                name: "IX_Teachers_TeacherCode",
                table: "Teachers",
                column: "TeacherCode",
                unique: true,
                filter: "\"IsDeleted\" = false AND \"TeacherCode\" IS NOT NULL AND \"TeacherCode\" <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_Students_AdmissionRefNo",
                table: "Students",
                column: "AdmissionRefNo");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Teachers_TeacherCode",
                table: "Teachers");

            migrationBuilder.DropIndex(
                name: "IX_Students_AdmissionRefNo",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "TeacherCode",
                table: "Teachers");

            migrationBuilder.DropColumn(
                name: "AdmissionRefNo",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "IsCurrent",
                table: "Semesters");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Departments");
        }
    }
}
