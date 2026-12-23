# College Management System — Government Degree College Madyan (`GDC-Madyan`)

> **Project Type:** Major Academic Software Project  
> **Recognition:** Awarded **3rd Position** at the College Project Exhibition  
> **Tech Stack:** C#, ASP.NET Core MVC (`.NET 10`), PostgreSQL, Entity Framework Core, Bootstrap, Chart.js, ClosedXML, QuestPDF

## Overview
A full-stack College Management System developed for **Government Degree College Madyan, Swat**. The platform centralizes academic, administrative, financial, and public-facing operations into one role-based web application backed by a **34-table PostgreSQL schema**.

---

## Objective
- Replace fragmented manual registers and spreadsheets with a unified, role-secured academic management system.
- Provide administrators, heads of departments (HODs), teachers, students, and accountants with dedicated portals, automated scheduling/clash checks, analytics dashboards, and printable PDF/Excel reports.

---

## Technologies & Packages Used
- **Backend & Web Framework:** C#, ASP.NET Core MVC (`.NET 10`), ASP.NET Core Identity
- **Database & ORM:** PostgreSQL, Entity Framework Core (`Npgsql.EntityFrameworkCore.PostgreSQL`)
- **Frontend:** Razor Views, Bootstrap, HTML5, CSS3, JavaScript, Chart.js
- **Reporting & Documents:** `ClosedXML` (Excel exports), `QuestPDF` (PDF reports & fee receipts), `PdfPig`
- **Deployment / Packaging:** `Dockerfile`, `render.yaml`

---

## Core Features & Modules
- **Role-Based Portals (`Areas/`):** Dedicated workflows for **SuperAdmin / Admin**, **HOD**, **Teacher**, **Student**, and **Accountant**.
- **Academic & Scheduling Management:** Departments, academic sessions, semesters, sections, courses, subjects, classrooms, and spreadsheet-style **Timetable & Exam Schedule Grid Entry** with cross-row teacher/room/section clash detection.
- **Admissions, Attendance & Exams:** Online admission workflow, student enrollments, bulk daily attendance, bulk marks entry, and results processing.
- **Finance & Library:** Fee structures, bulk fee invoice generation with scholarship discounts, payment tracking, PDF fee receipts, and library book cataloging/issuing.
- **Analytics & Reporting (`Services/Analytics.cs`, `Services/ReportService.cs`):** Live PostgreSQL-backed Chart.js analytics dashboard and 8 filterable reports exportable to **Excel** and **PDF**.
- **Dynamic Public Website CMS:** Database-driven branding, menus, news, events, gallery, and configurable landing page sections.

---

## Screenshots

> *Add 3–4 screenshots in `Documentation/screenshots/` showing the Public Portal, Admin/Analytics Dashboard, Timetable Grid, and Student/Fee Report.*

![Analytics Dashboard Screenshot](Documentation/screenshots/analytics-dashboard.png)

---

## Architecture & Documentation
For a complete breakdown of the MVC folder structure, all 34 PostgreSQL entities, and grid-entry workflows, see:
- [`Documentation/INSTALLATION_AND_ARCHITECTURE.md`](Documentation/INSTALLATION_AND_ARCHITECTURE.md)

---

## How to Run Locally

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [PostgreSQL](https://www.postgresql.org/download/)

### Setup Steps
1. **Clone the repository:**
   ```bash
   git clone https://github.com/arifkhan0091/GDC-Madyan.git
   cd GDC-Madyan
   ```
2. **Configure your PostgreSQL connection string and optional seed admin password safely via User Secrets** *(recommended)* or environment variables:
   ```bash
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=college_madyan;Username=postgres;Password=YOUR_PASSWORD"
   dotnet user-secrets set "SeedAdmin:Password" "YOUR_ADMIN_PASSWORD"
   ```
3. **Restore dependencies & run the application:**
   ```bash
   dotnet restore
   dotnet run
   ```
   *(The app runs EF Core migrations and initial seeding automatically on startup via `Program.cs` / `SeedData.cs`.)*

---

## Key Learnings
- Designing a normalized **34-table PostgreSQL database** with Entity Framework Core migrations and soft-delete filters.
- Implementing transactional bulk saves and schedule clash validation across students, teachers, and classrooms.
- Connecting transactional database records to visual **Chart.js analytics** and automated **Excel (`ClosedXML`) / PDF (`QuestPDF`)** reporting—experience that directly supports my transition into **Data Analytics and BI Development**.
