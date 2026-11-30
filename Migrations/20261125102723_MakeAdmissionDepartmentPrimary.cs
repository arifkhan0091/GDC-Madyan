using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CollegeMS.Migrations
{
    /// <inheritdoc />
    public partial class MakeAdmissionDepartmentPrimary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Admissions_Courses_CourseId",
                table: "Admissions");

            migrationBuilder.DropIndex(
                name: "IX_Admissions_ActiveDuplicate_Cnic_Course_Session",
                table: "Admissions");

            migrationBuilder.AlterColumn<int>(
                name: "CourseId",
                table: "Admissions",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.Sql(@"
                UPDATE ""Admissions"" a
                SET ""DepartmentId"" = c.""DepartmentId""
                FROM ""Courses"" c
                WHERE a.""DepartmentId"" IS NULL AND a.""CourseId"" = c.""Id"";");

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_ActiveDuplicate_Cnic_Dept_Session",
                table: "Admissions",
                columns: new[] { "NormalizedCnic", "DepartmentId", "AcademicSessionId" },
                unique: true,
                filter: "\"IsDeleted\" = false AND \"NormalizedCnic\" IS NOT NULL AND \"NormalizedCnic\" <> '' AND \"DepartmentId\" IS NOT NULL AND \"Status\" <> 'Rejected'");

            migrationBuilder.AddForeignKey(
                name: "FK_Admissions_Courses_CourseId",
                table: "Admissions",
                column: "CourseId",
                principalTable: "Courses",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Admissions_Courses_CourseId",
                table: "Admissions");

            migrationBuilder.DropIndex(
                name: "IX_Admissions_ActiveDuplicate_Cnic_Dept_Session",
                table: "Admissions");

            migrationBuilder.AlterColumn<int>(
                name: "CourseId",
                table: "Admissions",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Admissions_ActiveDuplicate_Cnic_Course_Session",
                table: "Admissions",
                columns: new[] { "NormalizedCnic", "CourseId", "AcademicSessionId" },
                unique: true,
                filter: "\"IsDeleted\" = false AND \"NormalizedCnic\" IS NOT NULL AND \"NormalizedCnic\" <> '' AND \"Status\" <> 'Rejected'");

            migrationBuilder.AddForeignKey(
                name: "FK_Admissions_Courses_CourseId",
                table: "Admissions",
                column: "CourseId",
                principalTable: "Courses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
