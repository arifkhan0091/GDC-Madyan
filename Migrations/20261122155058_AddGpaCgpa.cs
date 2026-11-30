using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CollegeMS.Migrations
{
    /// <inheritdoc />
    public partial class AddGpaCgpa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "Cgpa",
                table: "Results",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "Gpa",
                table: "Results",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: false,
                defaultValue: 0m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Cgpa",
                table: "Results");

            migrationBuilder.DropColumn(
                name: "Gpa",
                table: "Results");
        }
    }
}
