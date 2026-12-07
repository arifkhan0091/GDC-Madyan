using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

var builder = WebApplication.CreateBuilder(args);

// Cloud Port Binding (e.g. Render, Railway, Heroku)
var envPort = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrEmpty(envPort))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{envPort}");
}

// Database Connection String (Supports Render DATABASE_URL & standard appsettings)
var rawDbUrl = Environment.GetEnvironmentVariable("DATABASE_URL");
if (string.IsNullOrWhiteSpace(rawDbUrl) && !OperatingSystem.IsWindows())
{
    rawDbUrl = "postgresql://college_madyan_user:FfFoBR29b29SG17jhLmgTIcd7YRcQouC@dpg-dc6su04ipgvc73afbf50-a/college_madyan";
}

string cs;
if (!string.IsNullOrWhiteSpace(rawDbUrl) && (rawDbUrl.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) || rawDbUrl.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase)))
{
    var uri = new Uri(rawDbUrl);
    var userInfo = uri.UserInfo.Split(':');
    var user = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : "";
    var pass = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "";
    var host = uri.Host;
    var port = uri.Port > 0 ? uri.Port : 5432;
    var db = uri.AbsolutePath.TrimStart('/');
    cs = $"Host={host};Port={port};Database={db};Username={user};Password={pass};SSL Mode=Prefer;Trust Server Certificate=true;Include Error Detail=true";
}
else
{
    cs = builder.Configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing in appsettings.json");
}

builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseNpgsql(cs).ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning)));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(o =>
{
    o.Password.RequiredLength = 8;
    o.Password.RequireDigit = true;
    o.Password.RequireUppercase = true;
    o.Password.RequireLowercase = true;
    o.Password.RequireNonAlphanumeric = false;
    o.User.RequireUniqueEmail = false;
    o.Lockout.MaxFailedAccessAttempts = 5;
    o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
}).AddEntityFrameworkStores<AppDbContext>().AddDefaultTokenProviders();

builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Account/Login";
    o.AccessDeniedPath = "/Account/AccessDenied";
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
    o.SlidingExpiration = true;
    o.Cookie.HttpOnly = true;
});

builder.Services.AddControllersWithViews(o =>
{
    o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    o.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute());
    o.MaxModelBindingCollectionSize = 5000; // timetable import preview posts one item per class
});
builder.Services.Configure<FormOptions>(o => { o.MultipartBodyLengthLimit = 100 * 1024 * 1024; o.ValueCountLimit = 30000; });
builder.Services.AddMemoryCache();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<FileService>();
builder.Services.AddScoped<NumberService>();
builder.Services.AddScoped<CurrentPerson>();
builder.Services.AddScoped<AccountProvisioner>();
builder.Services.AddScoped<AnalyticsService>();
builder.Services.AddScoped<ReportBuilder>();
builder.Services.AddScoped<AttendanceService>();
builder.Services.AddScoped<ExamService>();
builder.Services.AddScoped<ExamPlannerService>();
builder.Services.AddScoped<ExamCalendarService>();
builder.Services.AddScoped<NoticeAudienceService>();
builder.Services.AddScoped<FeeService>();
builder.Services.AddScoped<AdmissionIdHelper>();
builder.Services.AddScoped<AdmissionNotificationService>();
builder.Services.AddScoped<AdmissionSeatService>();
builder.Services.AddScoped<MeritListService>();
builder.Services.AddScoped<AdmissionService>();
builder.Services.AddScoped<RecycleBinService>();
builder.Services.AddHostedService<RecycleBinCleanupService>();
builder.Services.AddScoped<TeacherScheduleService>();
builder.Services.AddScoped<EmailService>();
builder.Services.AddScoped<WhatsAppService>();
builder.Services.AddScoped<PromotionService>();
builder.Services.AddSingleton<SiteService>();
builder.Services.AddSingleton<ReportService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    if (!builder.Configuration.GetValue<bool>("DisableHttpsRedirect")) app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/Home/StatusCode", "?code={0}");
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
    ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});
// HTTPS redirection is skipped in Development and whenever "DisableHttpsRedirect": true (plain-HTTP LAN demo).
if (!app.Environment.IsDevelopment() && !builder.Configuration.GetValue<bool>("DisableHttpsRedirect")) app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute("areas", "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");
app.MapControllerRoute("page", "p/{slug}", new { controller = "Site", action = "Page" });
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");

using (var scope = app.Services.CreateScope())
{
    var log = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Console.WriteLine("[STARTUP] Testing database connection and running migrations...");
        for (int retry = 1; retry <= 5; retry++)
        {
            try
            {
                await db.Database.MigrateAsync();
                Console.WriteLine("[STARTUP] Database migrations applied successfully.");
                break;
            }
            catch (Exception dbEx) when (retry < 5)
            {
                Console.WriteLine($"[STARTUP] Database connection attempt {retry}/5 failed: {dbEx.Message}. Retrying in 3s...");
                await Task.Delay(3000);
            }
        }
        // A null CourseId represents a college-wide examination (All courses).
        try { await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"Examinations\" ALTER COLUMN \"CourseId\" DROP NOT NULL"); } catch { }
        try { await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"Timetables\" ADD COLUMN IF NOT EXISTS \"AcademicSessionId\" integer NULL REFERENCES \"AcademicSessions\"(\"Id\") ON DELETE SET NULL"); } catch { }
        try { await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"MediaFiles\" ALTER COLUMN \"Caption\" TYPE character varying(4000)"); } catch { }
        var examScheduleCols = new[]
        {
            "ALTER TABLE \"ExamSchedules\" ADD COLUMN IF NOT EXISTS \"IsAnnounced\" boolean NOT NULL DEFAULT FALSE",
            "ALTER TABLE \"ExamSchedules\" ADD COLUMN IF NOT EXISTS \"AnnouncedAt\" timestamp with time zone NULL",
            "ALTER TABLE \"ExamSchedules\" ADD COLUMN IF NOT EXISTS \"AnnouncedByName\" character varying(120) NULL",
            "ALTER TABLE \"ExamSchedules\" ADD COLUMN IF NOT EXISTS \"AnnouncedByRole\" character varying(40) NULL",
            "ALTER TABLE \"ExamSchedules\" ADD COLUMN IF NOT EXISTS \"CreatedByUserId\" character varying(100) NULL",
            "ALTER TABLE \"ExamSchedules\" ADD COLUMN IF NOT EXISTS \"CreatedByName\" character varying(120) NULL",
            "ALTER TABLE \"ExamSchedules\" ADD COLUMN IF NOT EXISTS \"CreatedByRole\" character varying(40) NULL"
        };
        foreach (var sql in examScheduleCols)
        {
            try { await db.Database.ExecuteSqlRawAsync(sql); } catch { }
        }
        try
        {
            await db.Database.ExecuteSqlRawAsync(@"
                CREATE TABLE IF NOT EXISTS ""Complaints"" (
                    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                    ""CreatedAt"" timestamp with time zone NOT NULL DEFAULT NOW(),
                    ""UpdatedAt"" timestamp with time zone NULL,
                    ""IsDeleted"" boolean NOT NULL DEFAULT FALSE,
                    ""TicketNo"" character varying(50) NOT NULL,
                    ""Subject"" character varying(150) NOT NULL,
                    ""Category"" character varying(60) NOT NULL,
                    ""TargetAuthority"" character varying(40) NOT NULL,
                    ""Description"" character varying(2000) NOT NULL,
                    ""Status"" character varying(40) NOT NULL DEFAULT 'Open',
                    ""SubmitterUserId"" character varying(100) NOT NULL,
                    ""SubmitterName"" character varying(150) NOT NULL,
                    ""SubmitterRole"" character varying(50) NOT NULL,
                    ""SubmitterDepartmentId"" integer NULL,
                    ""TargetDepartmentId"" integer NULL,
                    ""TargetTeacherId"" integer NULL,
                    ""Response"" character varying(2000) NULL,
                    ""RespondedByName"" character varying(150) NULL,
                    ""RespondedByUserId"" character varying(100) NULL,
                    ""RespondedAt"" timestamp with time zone NULL
                )");
        }
        catch { }
        try
        {
            await db.Database.ExecuteSqlRawAsync(@"
                CREATE TABLE IF NOT EXISTS ""TeacherAbsences"" (
                    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                    ""CreatedAt"" timestamp with time zone NOT NULL DEFAULT NOW(),
                    ""UpdatedAt"" timestamp with time zone NULL,
                    ""IsDeleted"" boolean NOT NULL DEFAULT FALSE,
                    ""TeacherId"" integer NOT NULL,
                    ""Date"" date NOT NULL,
                    ""Note"" character varying(250) NULL
                )");
        }
        catch { }
        try
        {
            await db.Database.ExecuteSqlRawAsync(@"
                CREATE TABLE IF NOT EXISTS ""SemesterPromotionRequests"" (
                    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                    ""CreatedAt"" timestamp with time zone NOT NULL DEFAULT NOW(),
                    ""UpdatedAt"" timestamp with time zone NULL,
                    ""IsDeleted"" boolean NOT NULL DEFAULT FALSE,
                    ""DepartmentId"" integer NOT NULL,
                    ""CourseId"" integer NULL,
                    ""AcademicSessionId"" integer NOT NULL,
                    ""CurrentSemesterId"" integer NOT NULL,
                    ""TargetSemesterId"" integer NOT NULL,
                    ""RequestedByUserId"" character varying(100) NOT NULL,
                    ""RequestedByName"" character varying(150) NOT NULL,
                    ""RequestedAt"" timestamp with time zone NOT NULL DEFAULT NOW(),
                    ""Status"" character varying(40) NOT NULL DEFAULT 'Pending',
                    ""ReviewedByUserId"" character varying(100) NULL,
                    ""ReviewedByName"" character varying(150) NULL,
                    ""ReviewedAt"" timestamp with time zone NULL,
                    ""RejectionReason"" character varying(1000) NULL,
                    ""Notes"" character varying(1000) NULL,
                    ""TotalStudents"" integer NOT NULL DEFAULT 0,
                    ""EligibleCount"" integer NOT NULL DEFAULT 0,
                    ""OnHoldCount"" integer NOT NULL DEFAULT 0,
                    ""ExcludedCount"" integer NOT NULL DEFAULT 0,
                    ""PromotedCount"" integer NOT NULL DEFAULT 0
                );
                CREATE TABLE IF NOT EXISTS ""SemesterPromotionStudents"" (
                    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                    ""CreatedAt"" timestamp with time zone NOT NULL DEFAULT NOW(),
                    ""UpdatedAt"" timestamp with time zone NULL,
                    ""IsDeleted"" boolean NOT NULL DEFAULT FALSE,
                    ""PromotionRequestId"" integer NOT NULL,
                    ""StudentId"" integer NOT NULL,
                    ""FromSemesterId"" integer NOT NULL,
                    ""ToSemesterId"" integer NOT NULL,
                    ""Eligibility"" character varying(40) NOT NULL DEFAULT 'Eligible',
                    ""IsSelectedForPromotion"" boolean NOT NULL DEFAULT TRUE,
                    ""Gpa"" numeric(14,2) NULL,
                    ""Cgpa"" numeric(14,2) NULL,
                    ""TotalSubjects"" integer NOT NULL DEFAULT 0,
                    ""PassedSubjects"" integer NOT NULL DEFAULT 0,
                    ""FailedSubjects"" integer NOT NULL DEFAULT 0,
                    ""ResultsFinalized"" boolean NOT NULL DEFAULT FALSE,
                    ""Remarks"" character varying(500) NULL,
                    ""IsPromoted"" boolean NOT NULL DEFAULT FALSE,
                    ""PromotedAt"" timestamp with time zone NULL
                );
                CREATE TABLE IF NOT EXISTS ""StudentPromotionHistories"" (
                    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                    ""CreatedAt"" timestamp with time zone NOT NULL DEFAULT NOW(),
                    ""UpdatedAt"" timestamp with time zone NULL,
                    ""IsDeleted"" boolean NOT NULL DEFAULT FALSE,
                    ""StudentId"" integer NOT NULL,
                    ""FromSemesterId"" integer NOT NULL,
                    ""ToSemesterId"" integer NOT NULL,
                    ""AcademicSessionId"" integer NOT NULL,
                    ""DepartmentId"" integer NOT NULL,
                    ""PromotionRequestId"" integer NULL,
                    ""RequestedByUserId"" character varying(100) NOT NULL,
                    ""RequestedByName"" character varying(150) NOT NULL,
                    ""RequestedAt"" timestamp with time zone NOT NULL DEFAULT NOW(),
                    ""ApprovedByUserId"" character varying(100) NOT NULL,
                    ""ApprovedByName"" character varying(150) NOT NULL,
                    ""ApprovedAt"" timestamp with time zone NOT NULL DEFAULT NOW(),
                    ""Status"" character varying(50) NOT NULL DEFAULT 'Promoted',
                    ""Remarks"" character varying(500) NULL
                );
                CREATE TABLE IF NOT EXISTS ""StudentStatusHistories"" (
                    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                    ""CreatedAt"" timestamp with time zone NOT NULL DEFAULT NOW(),
                    ""UpdatedAt"" timestamp with time zone NULL,
                    ""IsDeleted"" boolean NOT NULL DEFAULT FALSE,
                    ""StudentId"" integer NOT NULL,
                    ""FromStatus"" character varying(40) NULL,
                    ""ToStatus"" character varying(40) NOT NULL,
                    ""Reason"" character varying(1000) NOT NULL,
                    ""ChangedByUserId"" character varying(100) NOT NULL,
                    ""ChangedByName"" character varying(150) NOT NULL,
                    ""ChangedByRole"" character varying(50) NOT NULL,
                    ""ChangedAt"" timestamp with time zone NOT NULL DEFAULT NOW(),
                    ""EmailDeliveryStatus"" character varying(50) NOT NULL DEFAULT 'Pending',
                    ""EmailDeliveryNote"" character varying(500) NULL
                );
                CREATE INDEX IF NOT EXISTS ""IX_StudentStatusHistories_StudentId"" ON ""StudentStatusHistories"" (""StudentId"");
                DROP INDEX IF EXISTS ""IX_Admissions_StudentId"";
                CREATE INDEX IF NOT EXISTS ""IX_Admissions_StudentId"" ON ""Admissions"" (""StudentId"");
                ALTER TABLE ""Students"" ADD COLUMN IF NOT EXISTS ""IsLegacyStudent"" boolean NOT NULL DEFAULT false;
                ALTER TABLE ""Departments"" ADD COLUMN IF NOT EXISTS ""IsAdmissionOpen"" boolean NOT NULL DEFAULT true;
                UPDATE ""Students"" SET ""IsLegacyStudent"" = true WHERE ""AdmissionTrackingId"" IS NULL AND NOT EXISTS (SELECT 1 FROM ""Admissions"" a WHERE a.""StudentId"" = ""Students"".""Id"");
                DO $$
                DECLARE tbl record;
                BEGIN
                    FOR tbl IN
                        SELECT c.table_schema, c.table_name
                        FROM information_schema.columns c
                        WHERE c.table_schema = 'public'
                          AND c.column_name = 'IsDeleted'
                          AND NOT EXISTS (
                              SELECT 1 FROM information_schema.columns c2
                              WHERE c2.table_schema = c.table_schema
                                AND c2.table_name = c.table_name
                                AND c2.column_name = 'DeletedAt'
                          )
                    LOOP
                        EXECUTE format('ALTER TABLE %I.%I ADD COLUMN IF NOT EXISTS ""DeletedAt"" timestamp with time zone NULL', tbl.table_schema, tbl.table_name);
                    END LOOP;
                    FOR tbl IN
                        SELECT c.table_schema, c.table_name
                        FROM information_schema.columns c
                        WHERE c.table_schema = 'public' AND c.column_name = 'DeletedAt'
                    LOOP
                        EXECUTE format('UPDATE %I.%I SET ""DeletedAt"" = COALESCE(""UpdatedAt"", ""CreatedAt"", NOW()) WHERE ""IsDeleted"" = true AND ""DeletedAt"" IS NULL', tbl.table_schema, tbl.table_name);
                    END LOOP;
                END $$;");
        }
        catch { }
        await SeedData.InitializeAsync(scope.ServiceProvider);
        if (args.Contains("--test-enrollment"))
        {
            var exitCode = await EnrollmentTestRunner.RunAllTestsAsync(scope.ServiceProvider);
            Environment.Exit(exitCode);
            return;
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[CRITICAL STARTUP ERROR] {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
        log.LogCritical(ex, "Database initialization failed. Check the PostgreSQL connection string in appsettings.json.");
        throw;
    }
}

app.Run();
