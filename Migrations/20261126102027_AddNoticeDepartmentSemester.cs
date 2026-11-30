using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CollegeMS.Migrations
{
    /// <inheritdoc />
    public partial class AddNoticeDepartmentSemester : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DepartmentId",
                table: "Notices",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SemesterId",
                table: "Notices",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notices_DepartmentId",
                table: "Notices",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_Notices_SemesterId",
                table: "Notices",
                column: "SemesterId");

            migrationBuilder.AddForeignKey(
                name: "FK_Notices_Departments_DepartmentId",
                table: "Notices",
                column: "DepartmentId",
                principalTable: "Departments",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Notices_Semesters_SemesterId",
                table: "Notices",
                column: "SemesterId",
                principalTable: "Semesters",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Notices_Departments_DepartmentId",
                table: "Notices");

            migrationBuilder.DropForeignKey(
                name: "FK_Notices_Semesters_SemesterId",
                table: "Notices");

            migrationBuilder.DropIndex(
                name: "IX_Notices_DepartmentId",
                table: "Notices");

            migrationBuilder.DropIndex(
                name: "IX_Notices_SemesterId",
                table: "Notices");

            migrationBuilder.DropColumn(
                name: "DepartmentId",
                table: "Notices");

            migrationBuilder.DropColumn(
                name: "SemesterId",
                table: "Notices");
        }
    }
}
