using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CollegeMS.Migrations
{
    /// <inheritdoc />
    public partial class AddExamScheduleInvigilator : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "InvigilatorTeacherId",
                table: "ExamSchedules",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExamSchedules_InvigilatorTeacherId",
                table: "ExamSchedules",
                column: "InvigilatorTeacherId");

            migrationBuilder.AddForeignKey(
                name: "FK_ExamSchedules_Teachers_InvigilatorTeacherId",
                table: "ExamSchedules",
                column: "InvigilatorTeacherId",
                principalTable: "Teachers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ExamSchedules_Teachers_InvigilatorTeacherId",
                table: "ExamSchedules");

            migrationBuilder.DropIndex(
                name: "IX_ExamSchedules_InvigilatorTeacherId",
                table: "ExamSchedules");

            migrationBuilder.DropColumn(
                name: "InvigilatorTeacherId",
                table: "ExamSchedules");
        }
    }
}
