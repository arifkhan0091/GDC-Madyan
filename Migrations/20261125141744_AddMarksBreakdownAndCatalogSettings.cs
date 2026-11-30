using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CollegeMS.Migrations
{
    /// <inheritdoc />
    public partial class AddMarksBreakdownAndCatalogSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "AssignmentMarks",
                table: "Marks",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "FinalMarks",
                table: "Marks",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "MidtermMarks",
                table: "Marks",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "PresentationMarks",
                table: "Marks",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "QuizMarks",
                table: "Marks",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "HomepageOrder",
                table: "Courses",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<bool>(
                name: "ShowOnHomepage",
                table: "Courses",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.Sql(@"
                UPDATE ""Courses""
                SET ""ShowOnHomepage"" = true,
                    ""HomepageOrder"" = CASE WHEN ""HomepageOrder"" <= 0 THEN 1 ELSE ""HomepageOrder"" END;

                UPDATE ""Marks""
                SET ""PresentationMarks"" = LEAST(10, GREATEST(0, ROUND(""ObtainedMarks"" * 0.10, 0))),
                    ""QuizMarks""         = LEAST(5,  GREATEST(0, ROUND(""ObtainedMarks"" * 0.05, 0))),
                    ""AssignmentMarks""   = LEAST(5,  GREATEST(0, ROUND(""ObtainedMarks"" * 0.05, 0))),
                    ""MidtermMarks""      = LEAST(20, GREATEST(0, ROUND(""ObtainedMarks"" * 0.20, 0))),
                    ""FinalMarks""        = LEAST(60, GREATEST(0, ""ObtainedMarks"" - (
                        LEAST(10, GREATEST(0, ROUND(""ObtainedMarks"" * 0.10, 0))) +
                        LEAST(5,  GREATEST(0, ROUND(""ObtainedMarks"" * 0.05, 0))) +
                        LEAST(5,  GREATEST(0, ROUND(""ObtainedMarks"" * 0.05, 0))) +
                        LEAST(20, GREATEST(0, ROUND(""ObtainedMarks"" * 0.20, 0)))
                    )))
                WHERE ""ObtainedMarks"" > 0
                  AND ""PresentationMarks"" = 0
                  AND ""QuizMarks"" = 0
                  AND ""AssignmentMarks"" = 0
                  AND ""MidtermMarks"" = 0
                  AND ""FinalMarks"" = 0;

                INSERT INTO ""WebsiteSettings"" (""Key"", ""Value"", ""Group"", ""CreatedAt"", ""IsDeleted"")
                SELECT 'AcademicCatalogBadge', 'Live Academic Catalog', 'PublicAdmissions', NOW(), false
                WHERE NOT EXISTS (SELECT 1 FROM ""WebsiteSettings"" WHERE ""Key"" = 'AcademicCatalogBadge' AND NOT ""IsDeleted"");

                INSERT INTO ""WebsiteSettings"" (""Key"", ""Value"", ""Group"", ""CreatedAt"", ""IsDeleted"")
                SELECT 'AcademicCatalogTitle', 'Our Academic Programs', 'PublicAdmissions', NOW(), false
                WHERE NOT EXISTS (SELECT 1 FROM ""WebsiteSettings"" WHERE ""Key"" = 'AcademicCatalogTitle' AND NOT ""IsDeleted"");
            ");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Marks_ComponentRanges",
                table: "Marks",
                sql: "\"PresentationMarks\" >= 0 AND \"PresentationMarks\" <= 10 AND \"QuizMarks\" >= 0 AND \"QuizMarks\" <= 5 AND \"AssignmentMarks\" >= 0 AND \"AssignmentMarks\" <= 5 AND \"MidtermMarks\" >= 0 AND \"MidtermMarks\" <= 20 AND \"FinalMarks\" >= 0 AND \"FinalMarks\" <= 60 AND \"ObtainedMarks\" >= 0 AND \"TotalMarks\" > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Marks_ComponentRanges",
                table: "Marks");

            migrationBuilder.DropColumn(
                name: "AssignmentMarks",
                table: "Marks");

            migrationBuilder.DropColumn(
                name: "FinalMarks",
                table: "Marks");

            migrationBuilder.DropColumn(
                name: "MidtermMarks",
                table: "Marks");

            migrationBuilder.DropColumn(
                name: "PresentationMarks",
                table: "Marks");

            migrationBuilder.DropColumn(
                name: "QuizMarks",
                table: "Marks");

            migrationBuilder.DropColumn(
                name: "HomepageOrder",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "ShowOnHomepage",
                table: "Courses");
        }
    }
}
