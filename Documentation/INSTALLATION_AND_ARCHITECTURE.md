# Architecture, Database Schema & Installation Guide
## Government Degree College Madyan, Swat — College Management System (.NET 10 + PostgreSQL)

---

## 1. MVC Project Structure

```text
CollegeMS/
├── CollegeMS.sln
├── README.md
└── CollegeMS/
    ├── CollegeMS.csproj                  # .NET 10, EF Core 10, Npgsql 10, Identity, QuestPDF, ClosedXML
    ├── Program.cs                        # DI, Identity, Security headers, Routes, Auto-migration & Seeding
    ├── appsettings.json                  # PostgreSQL connection string & SeedAdmin configuration
    ├── Areas/
    │   ├── Admin/                        # SuperAdmin & Admin controllers + views (CMS, Users, AuditLogs, Settings, all CRUD)
    │   ├── HOD/                          # Department-scoped Dashboard, Students, Teachers, Subjects, Attendance, Results, Reports
    │   ├── Teacher/                      # Assigned Classes, Students, Mark Attendance, Enter Marks, Timetable, Notices
    │   ├── Student/                      # Student Dashboard, Profile, Attendance, Published Results, Fees, Payments, Library, Timetable
    │   ├── Accountant/                   # Finance Dashboard, Fee Structures, Invoices, Payments, Scholarships, Financial Reports
    │   └── OtherAreas.cs                 # Consolidated area controllers for Teacher, HOD, Accountant & Student
    ├── Controllers/
    │   ├── CrudController.cs             # Generic metadata-driven CRUD, Search, Filter, Sort, Pagination, PDF/Excel export
    │   ├── PublicControllers.cs          # HomeController, SiteController (Dynamic CMS pages, Online Admission, Contact), AccountController
    │   ├── SharedBases.cs                # AnalyticsDashboardBase, ReportsBase
    │   └── FeeBases.cs                   # Reusable FeeStructures, Scholarships, StudentFees & Payments base controllers
    ├── Data/
    │   ├── AppDbContext.cs               # IdentityDbContext<ApplicationUser>, 34 DbSets, indexes, unique filters, soft-delete filter
    │   └── SeedData.cs                   # Roles, SuperAdmin/Admin/HOD/Teacher/Student/Accountant accounts, CMS pages/sections/menus, sample data
    ├── Migrations/                       # EF Core 10 PostgreSQL Migrations (InitialCreate)
    ├── Models/
    │   └── Entities.cs                   # All 34+ domain & CMS entities, enums, validation attributes
    ├── Services/
    │   ├── CoreServices.cs               # AuditService, FileService, SiteService (cached CMS settings/menus), NumberService, AccountProvisioner
    │   ├── Operations.cs                 # AttendanceService, ExamService, FeeService
    │   ├── Analytics.cs                  # AnalyticsService (live PostgreSQL Chart.js aggregations) & ReportBuilder (8 reports)
    │   └── ReportService.cs              # QuestPDF (tabular PDFs + Fee Receipts) & ClosedXML Excel generator
    ├── Views/
    │   ├── Shared/
    │   │   ├── _PublicLayout.cshtml      # Dynamic Public Website layout (branding, colors, theme, menus, footer from PostgreSQL)
    │   │   ├── _AdminLayout.cshtml       # Role-aware sidebar, topbar, notifications badge, dark/light mode, confirmation modal
    │   │   ├── _Sections.cshtml          # Dynamic CMS section renderer (Hero, Slider, Stats, Message, Text, Cards, Departments, News, Events, Gallery, CTA)
    │   │   ├── Crud/                     # Reusable Index.cshtml, Form.cshtml, Details.cshtml
    │   │   ├── Attendance/Mark.cshtml    # Bulk daily attendance marking sheet
    │   │   ├── Marks/Sheet.cshtml        # Bulk examination marks entry sheet
    │   │   ├── Fees/Generate.cshtml      # Bulk invoice generator with scholarship discounts
    │   │   ├── Analytics/Dashboard.cshtml# Chart.js 4 analytics dashboard
    │   │   └── Reports/                  # Filterable report catalog & HTML/PDF/Excel report viewer
    │   ├── Home/                         # Public Homepage & HTTP StatusCode page
    │   ├── Site/Page.cshtml              # Dynamic CMS page renderer + Online Admission & Contact forms
    │   └── Account/                      # Login, AccessDenied, ChangePassword, Notifications
    └── wwwroot/
        ├── css/                          # public.css & admin.css (light/dark mode + dynamic CSS variables)
        ├── js/                           # admin.js (theme toggle, confirmation modal, attendance helpers)
        ├── lib/                          # Bootstrap 5, Bootstrap Icons, Chart.js 4, jQuery
        └── uploads/                      # Validated user uploads (branding, media, student/teacher photos & documents)
```

---

## 2. PostgreSQL Database Entities (34 Tables)

- **Identity & Security:** `AspNetUsers` (`ApplicationUser`), `AspNetRoles`, `AspNetUserRoles`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens`, `AspNetRoleClaims`, `AuditLogs`, `Notifications`
- **Academic Structure:** `Departments`, `AcademicSessions`, `Semesters`, `Sections`, `Courses`, `Subjects`, `Classrooms`, `Timetables`
- **People & Admissions:** `Students`, `Teachers`, `Admissions`, `Enrollments`
- **Attendance & Examinations:** `Attendances`, `Examinations`, `ExamSchedules`, `Marks`, `Results`
- **Finance:** `FeeStructures`, `StudentFees`, `Payments`, `Scholarships`
- **Library:** `BookCategories`, `Books`, `BookIssues`
- **Communication:** `Notices`, `Events`
- **Dynamic Website CMS:** `WebsiteSettings`, `WebsitePages`, `WebsiteSections`, `WebsiteMenus`, `MediaFiles`

---

## Timetable & Exam Schedule: grid entry (save everything at once)
Both screens now use a spreadsheet-style grid. Press **New timetable** (Timetable page) or **New Exam Schedule** (Exam Schedules / examination details page), fill one row per class or per paper, and press **Save** once.
- Choosing a **Department** in a row loads only that department's programs, sections, subjects and teachers/invigilators in the same row.
- Choosing a subject fills its code and assigned teacher automatically.
- All rows are validated together (teacher / room / section / student clashes, also between the rows of the grid). If any row has a problem nothing is saved and the faulty rows are highlighted; otherwise every row is saved in one transaction.
- Server actions: `Timetables/BulkSave` (Admin, HOD) and `ExamSchedules|Examinations/BulkAddPapers` (Admin, HOD).

## Multi-day classes and multi-select delete
- **Timetable grid:** each row has day chips (Mon-Sun). Tick several days (e.g. Mon, Tue, Wed) and one class per ticked day is created for that subject/teacher/time.
- **Multi-select delete:** on every list (Students, Teachers, Subjects, ...), the Timetable class cards and the exam paper cards you can **Ctrl+click** items to select several (Shift+click = range, Ctrl+A = all, Esc = clear), or use the tick boxes in lists. A bar appears at the bottom with **Delete selected**.
- Server actions: `BulkDelete` (all CRUD controllers, soft-delete; student/teacher login accounts are cleaned up exactly like a single delete) and `BulkDeletePapers` (exam papers).
