using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CollegeMS.Migrations
{
    /// <inheritdoc />
    public partial class FixPublicHeaderMenusAndHomeOrder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                UPDATE ""WebsiteMenus"" SET ""IsActive"" = false
                WHERE ""Location"" = 'Header' AND (""Url"" = '/p/admissions' OR LOWER(""Title"") = 'admissions');

                UPDATE ""WebsiteMenus"" SET ""Title"" = 'Academic Programs'
                WHERE ""Location"" = 'Header' AND ""Url"" = '/p/programs';

                UPDATE ""WebsiteSections"" SET ""IsEnabled"" = false
                WHERE ""WebsitePageId"" IS NULL AND ""Type"" = 'Departments';

                UPDATE ""WebsiteSections"" SET ""SortOrder"" = 1 WHERE ""WebsitePageId"" IS NULL AND ""Type"" = 'Hero';
                UPDATE ""WebsiteSections"" SET ""SortOrder"" = 2 WHERE ""WebsitePageId"" IS NULL AND ""Type"" = 'Cards';
                UPDATE ""WebsiteSections"" SET ""SortOrder"" = 3 WHERE ""WebsitePageId"" IS NULL AND ""Type"" = 'Message';
                UPDATE ""WebsiteSections"" SET ""SortOrder"" = 4 WHERE ""WebsitePageId"" IS NULL AND ""Type"" = 'Stats';
                UPDATE ""WebsiteSections"" SET ""SortOrder"" = 5 WHERE ""WebsitePageId"" IS NULL AND ""Type"" = 'News';
                UPDATE ""WebsiteSections"" SET ""SortOrder"" = 6 WHERE ""WebsitePageId"" IS NULL AND ""Type"" = 'Events';
                UPDATE ""WebsiteSections"" SET ""SortOrder"" = 7 WHERE ""WebsitePageId"" IS NULL AND ""Type"" = 'CallToAction';
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                UPDATE ""WebsiteMenus"" SET ""IsActive"" = true
                WHERE ""Location"" = 'Header' AND ""Url"" = '/p/admissions';

                UPDATE ""WebsiteMenus"" SET ""Title"" = 'Programs'
                WHERE ""Location"" = 'Header' AND ""Url"" = '/p/programs';

                UPDATE ""WebsiteSections"" SET ""IsEnabled"" = true
                WHERE ""WebsitePageId"" IS NULL AND ""Type"" = 'Departments';
            ");
        }
    }
}
