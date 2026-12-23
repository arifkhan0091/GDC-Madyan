using CollegeMS.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Data;

public static class SeedData
{
    public static async Task InitializeAsync(IServiceProvider sp)
    {
        var db = sp.GetRequiredService<AppDbContext>();
        var roleMgr = sp.GetRequiredService<RoleManager<IdentityRole>>();
        var userMgr = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var cfg = sp.GetRequiredService<IConfiguration>();

        foreach (var r in Roles.All)
            if (!await roleMgr.RoleExistsAsync(r)) await roleMgr.CreateAsync(new IdentityRole(r));

        // Remove any obsolete roles (such as SuperAdmin or custom roles) and ensure every user has a single valid role
        var extraRoles = await roleMgr.Roles.Where(r => !Roles.All.Contains(r.Name!)).ToListAsync();
        foreach (var er in extraRoles)
        {
            foreach (var u in await userMgr.GetUsersInRoleAsync(er.Name!))
            {
                await userMgr.RemoveFromRoleAsync(u, er.Name!);
                if ((await userMgr.GetRolesAsync(u)).Count == 0)
                    await userMgr.AddToRoleAsync(u, Roles.Admin);
            }
            await roleMgr.DeleteAsync(er);
        }

        var userName = cfg["SeedAdmin:UserName"] ?? "admin";
        var seedPassword = cfg["SeedAdmin:Password"];
        if (!string.IsNullOrWhiteSpace(seedPassword) && await userMgr.FindByNameAsync(userName) == null)
        {
            var u = new ApplicationUser { UserName = userName, Email = cfg["SeedAdmin:Email"] ?? "admin@gdcmadyan.edu.pk", FullName = "College Administrator", EmailConfirmed = true };
            var res = await userMgr.CreateAsync(u, seedPassword);
            if (res.Succeeded) await userMgr.AddToRoleAsync(u, Roles.Admin);
        }

        await SeedSettings(db);
        if (!await db.WebsitePages.AnyAsync()) await SeedPages(db);
        var aboutPage = await db.WebsitePages.FirstOrDefaultAsync(p => p.Slug == "about");
        if (aboutPage != null && (string.IsNullOrWhiteSpace(aboutPage.Content) || aboutPage.Content.Contains("dedicated to providing quality higher education") || aboutPage.Content.Contains("Edit this page from")))
        {
            aboutPage.Content = "<div class=\"text-center mb-4\"><div class=\"motto-arabic fw-bold fs-3 mb-2\" style=\"color: var(--pub-secondary, #1e3a5f);\">رَبِّ زِدْنِي عِلْماً</div><span class=\"badge rounded-pill px-3 py-1.5\" style=\"background: rgba(212, 175, 55, 0.15); color: #B45309; border: 1px solid rgba(212, 175, 55, 0.4); font-size: 0.82rem;\"><i class=\"bi bi-shield-check me-1.5\"></i>Khyber Pakhtunkhwa &bull; Higher Education Department</span></div><p class=\"fs-5 text-center fw-medium mb-3 text-secondary\">A premier public sector educational institution under the Higher Education Department, Govt. of Khyber Pakhtunkhwa. Affiliated with BISE Swat for HSSC and University of Swat for BS 4-Year degrees.</p>";
            await db.SaveChangesAsync();
        }
        if (!await db.AcademicSessions.AnyAsync())
        {
            var y = DateTime.Today.Year;
            db.AcademicSessions.Add(new AcademicSession { Name = $"{y}-{y + 1}", StartDate = new DateOnly(y, 9, 1), EndDate = new DateOnly(y + 1, 6, 30), IsCurrent = true });
            await db.SaveChangesAsync();
            var ses = await db.AcademicSessions.FirstAsync();
            for (int i = 1; i <= 8; i++) db.Semesters.Add(new Semester { Name = $"Semester {i}", Number = i, AcademicSessionId = ses.Id, IsCurrent = i == 1 });
            db.BookCategories.AddRange(new BookCategory { Name = "Textbooks" }, new BookCategory { Name = "Reference" }, new BookCategory { Name = "General" });
            await db.SaveChangesAsync();
        }
        if (!await db.Departments.AnyAsync())
        {
            db.Departments.AddRange(
                new Department { Name = "Computer Science", Code = "CS", Description = "Programming, databases, software engineering and networks." },
                new Department { Name = "English", Code = "ENG", Description = "Language, literature and communication skills." },
                new Department { Name = "Urdu", Code = "URD", Description = "Urdu language, classical & modern literature and poetry." },
                new Department { Name = "Islamic Studies", Code = "ISL", Description = "Quranic studies, Hadith, Fiqh and Islamic history." },
                new Department { Name = "Mathematics", Code = "MATH", Description = "Pure and applied mathematics and statistics." },
                new Department { Name = "Physics", Code = "PHY", Description = "Classical and modern physics with laboratory work." },
                new Department { Name = "Chemistry", Code = "CHEM", Description = "Organic, inorganic and physical chemistry." },
                new Department { Name = "Political Science", Code = "POL", Description = "Political theory, governance and international relations." },
                new Department { Name = "Economics", Code = "ECO", Description = "Microeconomics, macroeconomics and development studies." });
            await db.SaveChangesAsync();
        }
        // Fake demo records (Ahmad Khan, Section A, demo fees...) stay disabled:
        // await SeedSampleRecordsAsync(db, userMgr);
        await TimetableSeeder.SeedAsync(db, userMgr);   // CS teachers, sections, subjects + Fall 2026 timetable
        await TranscriptSeeder.SeedAsync(db, userMgr);  // BSCS students (Session 2023-27) with their results
        await AdmissionModuleSeeder.SeedAsync(db);      // Admission Categories, Programs, Session Cycle, Seat Quotas & Tracking IDs

        var adminUser = await userMgr.FindByNameAsync("admin");
        if (adminUser != null)
        {
            var unownedNotices = await db.Notices.Where(n => n.CreatedByUserId == null).ToListAsync();
            if (unownedNotices.Count > 0)
            {
                foreach (var n in unownedNotices)
                {
                    n.CreatedByUserId = adminUser.Id;
                    n.CreatedByName = $"{adminUser.FullName} (Admin)";
                }
                await db.SaveChangesAsync();
            }
        }
    }

    private static async Task SeedSampleRecordsAsync(AppDbContext db, UserManager<ApplicationUser> userMgr)
    {
        if (await db.Courses.AnyAsync()) return;

        async Task<ApplicationUser> EnsureUser(string uname, string email, string fullName, string role, string pw = "College@123")
        {
            var u = await userMgr.FindByNameAsync(uname);
            if (u == null)
            {
                u = new ApplicationUser { UserName = uname, Email = email, FullName = fullName, EmailConfirmed = true };
                await userMgr.CreateAsync(u, pw);
            }
            if (!await userMgr.IsInRoleAsync(u, role)) await userMgr.AddToRoleAsync(u, role);
            return u;
        }

        await EnsureUser("admin", "admin2@gdcmadyan.edu.pk", "College Administrator", Roles.Admin, "Admin@12345");
        await EnsureUser("accountant", "accounts@gdcmadyan.edu.pk", "Chief Accountant", Roles.Accountant, "College@123");

        var cs = await db.Departments.FirstAsync(d => d.Code == "CS");
        var eng = await db.Departments.FirstAsync(d => d.Code == "ENG");
        var math = await db.Departments.FirstAsync(d => d.Code == "MATH");
        var phy = await db.Departments.FirstAsync(d => d.Code == "PHY");
        var ses = await db.AcademicSessions.FirstAsync(s => s.IsCurrent);
        var sem1 = await db.Semesters.FirstAsync(s => s.Number == 1);
        var sem2 = await db.Semesters.FirstAsync(s => s.Number == 2);

        var bscs = new Course { Name = "BS Computer Science", Code = "BSCS", DepartmentId = cs.Id, DurationYears = 4, Description = "Four-year degree program in Computer Science." };
        var bseng = new Course { Name = "BS English", Code = "BSENG", DepartmentId = eng.Id, DurationYears = 4, Description = "Four-year degree program in English Literature & Linguistics." };
        var bsmath = new Course { Name = "BS Mathematics", Code = "BSMATH", DepartmentId = math.Id, DurationYears = 4, Description = "Four-year degree program in Mathematics." };
        var fsc = new Course { Name = "F.Sc Pre-Engineering", Code = "FSC-PE", DepartmentId = phy.Id, DurationYears = 2, Description = "Intermediate Pre-Engineering program." };
        db.Courses.AddRange(bscs, bseng, bsmath, fsc);

        var secA = new Section { Name = "Section A", DepartmentId = cs.Id, SemesterId = sem1.Id, Capacity = 50 };
        var secB = new Section { Name = "Section B", DepartmentId = eng.Id, SemesterId = sem1.Id, Capacity = 50 };
        db.Sections.AddRange(secA, secB);

        var r101 = new Classroom { Name = "Room 101", Building = "Main Block", Capacity = 50 };
        var lab1 = new Classroom { Name = "CS Lab 1", Building = "IT Block", Capacity = 40 };
        db.Classrooms.AddRange(r101, lab1);
        await db.SaveChangesAsync();

        var hodUser = await EnsureUser("hod.cs@gdcmadyan.edu.pk", "hod.cs@gdcmadyan.edu.pk", "Dr. Kamran Afridi", Roles.HOD);
        var tUser2 = await EnsureUser("teacher.cs@gdcmadyan.edu.pk", "teacher.cs@gdcmadyan.edu.pk", "Prof. Tariq Mahmood", Roles.Teacher);
        var tUser3 = await EnsureUser("teacher.eng@gdcmadyan.edu.pk", "teacher.eng@gdcmadyan.edu.pk", "Prof. Sana Gul", Roles.Teacher);

        var t1 = new Teacher { UserId = hodUser.Id, FullName = "Dr. Kamran Afridi", Email = "hod.cs@gdcmadyan.edu.pk", Phone = "0345-9001122", Gender = Gender.Male, Qualification = "PhD Computer Science", ExperienceYears = 12, Designation = "Associate Professor & HOD", DepartmentId = cs.Id };
        var t2 = new Teacher { UserId = tUser2.Id, FullName = "Prof. Tariq Mahmood", Email = "teacher.cs@gdcmadyan.edu.pk", Phone = "0346-9003344", Gender = Gender.Male, Qualification = "MS Software Engineering", ExperienceYears = 7, Designation = "Lecturer", DepartmentId = cs.Id };
        var t3 = new Teacher { UserId = tUser3.Id, FullName = "Prof. Sana Gul", Email = "teacher.eng@gdcmadyan.edu.pk", Phone = "0347-9005566", Gender = Gender.Female, Qualification = "MPhil English", ExperienceYears = 6, Designation = "Lecturer", DepartmentId = eng.Id };
        db.Teachers.AddRange(t1, t2, t3);
        await db.SaveChangesAsync();

        cs.HodTeacherId = t1.Id;
        await db.SaveChangesAsync();

        var sub1 = new Subject { Code = "CS-101", Name = "Programming Fundamentals", CreditHours = 4, CourseId = bscs.Id, SemesterId = sem1.Id, TeacherId = t1.Id };
        var sub2 = new Subject { Code = "CS-102", Name = "Database Systems", CreditHours = 3, CourseId = bscs.Id, SemesterId = sem1.Id, TeacherId = t2.Id };
        var sub3 = new Subject { Code = "ENG-101", Name = "Functional English", CreditHours = 3, CourseId = bseng.Id, SemesterId = sem1.Id, TeacherId = t3.Id };
        var sub4 = new Subject { Code = "MATH-101", Name = "Calculus I", CreditHours = 3, CourseId = bsmath.Id, SemesterId = sem1.Id, TeacherId = t2.Id };
        db.Subjects.AddRange(sub1, sub2, sub3, sub4);
        await db.SaveChangesAsync();

        var year = DateTime.Today.Year;
        var studentSpecs = new (string Reg, string Name, string Father, Gender G, Department D, Course C, Section Sec, int MonthsAgo)[]
        {
            ($"GDCM-{year}-0001", "Ahmad Khan", "Fazal Karim", Gender.Male, cs, bscs, secA, 3),
            ($"GDCM-{year}-0002", "Salman Yousaf", "Yousaf Shah", Gender.Male, cs, bscs, secA, 2),
            ($"GDCM-{year}-0003", "Ayesha Bibi", "Abdul Rehman", Gender.Female, cs, bscs, secA, 2),
            ($"GDCM-{year}-0004", "Hira Naz", "Gul Zaman", Gender.Female, eng, bseng, secB, 1),
            ($"GDCM-{year}-0005", "Bilal Ahmad", "Sher Alam", Gender.Male, math, bsmath, secA, 1),
            ($"GDCM-{year}-0006", "Usman Ali", "Bakhtiar Ali", Gender.Male, phy, fsc, secA, 0),
        };
        var students = new List<Student>();
        foreach (var sp in studentSpecs)
        {
            var su = await EnsureUser(sp.Reg, $"{sp.Reg.ToLower()}@gdcmadyan.edu.pk", sp.Name, Roles.Student);
            var st = new Student
            {
                UserId = su.Id, RegistrationNo = sp.Reg, FullName = sp.Name, FatherName = sp.Father, Gender = sp.G,
                DateOfBirth = new DateOnly(2006, 5, 14), Phone = "0345-1234567", Email = $"{sp.Reg.ToLower()}@gdcmadyan.edu.pk",
                Address = "Madyan, District Swat", DepartmentId = sp.D.Id, CourseId = sp.C.Id, SemesterId = sem1.Id,
                SectionId = sp.Sec.Id, AcademicSessionId = ses.Id,
                IsLegacyStudent = true,
                AdmissionDate = DateOnly.FromDateTime(DateTime.Today.AddMonths(-sp.MonthsAgo))
            };
            students.Add(st);
            db.Students.Add(st);
        }
        await db.SaveChangesAsync();

        foreach (var st in students.Where(s => s.CourseId == bscs.Id))
        {
            db.Enrollments.Add(new Enrollment { StudentId = st.Id, SubjectId = sub1.Id, AcademicSessionId = ses.Id });
            db.Enrollments.Add(new Enrollment { StudentId = st.Id, SubjectId = sub2.Id, AcademicSessionId = ses.Id });
        }

        for (int d = 1; d <= 10; d++)
        {
            var dt = DateOnly.FromDateTime(DateTime.Today.AddDays(-d));
            foreach (var st in students.Where(s => s.CourseId == bscs.Id))
            {
                db.Attendances.Add(new Attendance { StudentId = st.Id, SubjectId = sub1.Id, Date = dt, Status = (d + st.Id) % 5 == 0 ? AttendanceStatus.Absent : AttendanceStatus.Present, MarkedByTeacherId = t1.Id });
                db.Attendances.Add(new Attendance { StudentId = st.Id, SubjectId = sub2.Id, Date = dt, Status = AttendanceStatus.Present, MarkedByTeacherId = t2.Id });
            }
        }

        var exam = new Examination { Name = "Fall Midterm Examination", Type = ExamType.Midterm, AcademicSessionId = ses.Id, CourseId = bscs.Id, SemesterId = sem1.Id, StartDate = DateOnly.FromDateTime(DateTime.Today.AddDays(-15)), EndDate = DateOnly.FromDateTime(DateTime.Today.AddDays(-10)), IsPublished = true };
        db.Examinations.Add(exam);
        await db.SaveChangesAsync();

        db.ExamSchedules.AddRange(
            new ExamSchedule { ExaminationId = exam.Id, SubjectId = sub1.Id, Date = exam.StartDate, ClassroomId = r101.Id, TotalMarks = 100 },
            new ExamSchedule { ExaminationId = exam.Id, SubjectId = sub2.Id, Date = exam.StartDate.AddDays(2), ClassroomId = lab1.Id, TotalMarks = 100 });

        var scores = new[] { (86m, 82m), (74m, 78m), (91m, 88m) };
        var csStudents = students.Where(s => s.CourseId == bscs.Id).ToList();
        for (int i = 0; i < csStudents.Count; i++)
        {
            var st = csStudents[i];
            var (m1, m2) = scores[i % scores.Length];
            db.Marks.AddRange(
                new Mark { ExaminationId = exam.Id, SubjectId = sub1.Id, StudentId = st.Id, TotalMarks = 100, ObtainedMarks = m1 },
                new Mark { ExaminationId = exam.Id, SubjectId = sub2.Id, StudentId = st.Id, TotalMarks = 100, ObtainedMarks = m2 });
            var pct = (m1 + m2) / 2;
            var gpa = Math.Round((Services.GradeHelper.GradePoint(m1) * 4 + Services.GradeHelper.GradePoint(m2) * 3) / 7m, 2);
            db.Results.Add(new Result { ExaminationId = exam.Id, StudentId = st.Id, TotalMarks = 200, ObtainedMarks = m1 + m2, Percentage = pct, Gpa = gpa, Cgpa = gpa, Grade = Services.GradeHelper.Grade(pct), IsPass = true, IsPublished = true });
        }

        var fs = new FeeStructure { Name = "BS Semester Tuition Fee", Amount = 12000, Frequency = FeeFrequency.Semester, CourseId = bscs.Id, AcademicSessionId = ses.Id, Description = "Standard semester tuition fee." };
        db.FeeStructures.Add(fs);
        await db.SaveChangesAsync();

        db.Scholarships.Add(new Scholarship { StudentId = csStudents[2].Id, Name = "Merit Scholarship", Percentage = 25, IsActive = true });

        for (int i = 0; i < csStudents.Count; i++)
        {
            var st = csStudents[i];
            var disc = i == 2 ? 3000m : 0m;
            var inv = new StudentFee { InvoiceNo = $"INV-{year}01-0000{i + 1}", StudentId = st.Id, FeeStructureId = fs.Id, Amount = 12000, Discount = disc, DueDate = DateOnly.FromDateTime(DateTime.Today.AddDays(15)), Status = i == 0 ? FeeStatus.Paid : i == 1 ? FeeStatus.Partial : FeeStatus.Unpaid };
            db.StudentFees.Add(inv);
            await db.SaveChangesAsync();
            if (i == 0) db.Payments.Add(new Payment { StudentFeeId = inv.Id, Amount = 12000, PaidOn = DateOnly.FromDateTime(DateTime.Today.AddDays(-5)), Method = PaymentMethod.Cash, ReceiptNo = $"RCP-{year}01-00001", ReceivedBy = "accountant" });
            if (i == 1) db.Payments.Add(new Payment { StudentFeeId = inv.Id, Amount = 6000, PaidOn = DateOnly.FromDateTime(DateTime.Today.AddDays(-2)), Method = PaymentMethod.BankTransfer, ReceiptNo = $"RCP-{year}01-00002", ReceivedBy = "accountant" });
        }

        db.Timetables.AddRange(
            new Timetable { SubjectId = sub1.Id, TeacherId = t1.Id, SectionId = secA.Id, ClassroomId = r101.Id, Day = DateTime.Today.DayOfWeek, Period = 1, StartTime = new TimeOnly(8, 30), EndTime = new TimeOnly(9, 30) },
            new Timetable { SubjectId = sub2.Id, TeacherId = t2.Id, SectionId = secA.Id, ClassroomId = lab1.Id, Day = DateTime.Today.DayOfWeek, Period = 2, StartTime = new TimeOnly(9, 30), EndTime = new TimeOnly(10, 30) },
            new Timetable { SubjectId = sub3.Id, TeacherId = t3.Id, SectionId = secB.Id, ClassroomId = r101.Id, Day = DayOfWeek.Monday, Period = 3, StartTime = new TimeOnly(10, 45), EndTime = new TimeOnly(11, 45) });

        var cat = await db.BookCategories.FirstAsync();
        var b1 = new Book { Title = "Introduction to Algorithms", Author = "Cormen, Leiserson, Rivest, Stein", Isbn = "978-0262046305", BookCategoryId = cat.Id, TotalCopies = 5, AvailableCopies = 4, Shelf = "CS-A1" };
        var b2 = new Book { Title = "Database System Concepts", Author = "Silberschatz, Korth", Isbn = "978-0078022159", BookCategoryId = cat.Id, TotalCopies = 4, AvailableCopies = 4, Shelf = "CS-A2" };
        db.Books.AddRange(b1, b2);
        await db.SaveChangesAsync();
        db.BookIssues.Add(new BookIssue { BookId = b1.Id, StudentId = csStudents[0].Id, IssueDate = DateOnly.FromDateTime(DateTime.Today.AddDays(-4)), DueDate = DateOnly.FromDateTime(DateTime.Today.AddDays(10)) });

        db.Notices.AddRange(
            new Notice { Title = "Admissions Open for Fall Session", Body = "Online and on-campus admissions are open for BS and F.Sc programs.", Audience = Audience.Everyone, PublishedOn = DateOnly.FromDateTime(DateTime.Today.AddDays(-3)), IsPublished = true },
            new Notice { Title = "Midterm Examination Results Announced", Body = "Fall Midterm results have been published. Students can check their portal.", Audience = Audience.Everyone, PublishedOn = DateOnly.FromDateTime(DateTime.Today.AddDays(-1)), IsPublished = true });
        db.Events.Add(new Event { Title = "Annual Sports Week & Prize Distribution", Description = "Inter-departmental sports competitions at the main college ground.", StartDate = DateOnly.FromDateTime(DateTime.Today.AddDays(10)), EndDate = DateOnly.FromDateTime(DateTime.Today.AddDays(14)), Venue = "Main College Ground, GDC Madyan", IsPublished = true });
        db.Admissions.Add(new Admission { ApplicantName = "Zainab Shah", FatherName = "anwar Shah", Gender = Gender.Female, DateOfBirth = new DateOnly(2007, 3, 21), Phone = "0344-5556677", Email = "zainab@example.com", CourseId = bscs.Id, AcademicSessionId = ses.Id, PreviousPercentage = 81.5m, Status = AdmissionStatus.Pending });

        await db.SaveChangesAsync();
    }

    private static async Task SeedSettings(AppDbContext db)
    {
        var existingKeys = await db.WebsiteSettings.Select(s => s.Key).ToHashSetAsync(StringComparer.OrdinalIgnoreCase);
        void S(string g, string k, string v)
        {
            if (!existingKeys.Contains(k))
                db.WebsiteSettings.Add(new WebsiteSetting { Group = g, Key = k, Value = v });
        }
        S("Branding", "CollegeName", "Government Degree College Madyan, Swat");
        S("Branding", "Tagline", "Education for a brighter tomorrow");
        S("Branding", "Logo", "");
        S("Branding", "Favicon", "");
        S("Branding", "SiteTitle", "GDC Madyan - Official Website");
        S("Branding", "SiteDescription", "Official website of Government Degree College Madyan, Swat, Khyber Pakhtunkhwa.");
        S("Contact", "Email", "info@gdcmadyan.edu.pk");
        S("Contact", "Phone", "+92 946 000000");
        S("Contact", "Address", "Government Degree College Madyan, Tehsil Bahrain, District Swat, Khyber Pakhtunkhwa, Pakistan");
        S("Contact", "MapUrl", "");
        S("Social", "Facebook", "https://facebook.com");
        S("Social", "Twitter", "https://x.com");
        S("Social", "YouTube", "https://youtube.com");
        S("Social", "Instagram", "https://instagram.com");
        S("Design", "PrimaryColor", "#1d3557");
        S("Design", "SecondaryColor", "#457b9d");
        S("Design", "AccentColor", "#e9b44c");
        S("Design", "Theme", "white");
        S("Design", "FontFamily", "'Segoe UI', system-ui, sans-serif");
        S("Design", "LayoutWidth", "full");
        S("Footer", "FooterAbout", "Government Degree College Madyan provides quality higher education to the youth of Swat valley.");
        S("Footer", "CopyrightText", "Government Degree College Madyan, Swat. All rights reserved.");
        S("PublicAdmissions", "AdmissionsOpen", "true");
        S("PublicAdmissions", "AdmissionAnnouncementText", "Admissions Open 2026-2027");
        S("PublicAdmissions", "ShowStatStudents", "true");
        S("PublicAdmissions", "ShowStatTeachers", "true");
        S("PublicAdmissions", "ShowStatDepartments", "true");
        S("PublicAdmissions", "ShowStatPrograms", "true");
        S("PublicAdmissions", "AcademicCatalogBadge", "Live Academic Catalog");
        S("PublicAdmissions", "AcademicCatalogTitle", "Our Academic Programs");
        S("Academic", "PassPercentage", "40");
        S("Academic", "LibraryFinePerDay", "5");
        S("Academic", "LibraryLoanDays", "14");
        S("Academic", "SmtpHost", "");
        S("Academic", "SmtpPort", "587");
        S("Academic", "SmtpUser", "");
        S("Academic", "SmtpPassword", "");
        S("Academic", "SmtpFromEmail", "info@gdcmadyan.edu.pk");
        await db.SaveChangesAsync();
    }

    private static async Task SeedPages(AppDbContext db)
    {
        var about = new WebsitePage { Title = "About Us", Slug = "about", SortOrder = 1, Content = "<div class=\"text-center mb-4\"><div class=\"motto-arabic fw-bold fs-3 mb-2\" style=\"color: var(--pub-secondary, #1e3a5f);\">رَبِّ زِدْنِي عِلْماً</div><span class=\"badge rounded-pill px-3 py-1.5\" style=\"background: rgba(212, 175, 55, 0.15); color: #B45309; border: 1px solid rgba(212, 175, 55, 0.4); font-size: 0.82rem;\"><i class=\"bi bi-shield-check me-1.5\"></i>Khyber Pakhtunkhwa &bull; Higher Education Department</span></div><p class=\"fs-5 text-center fw-medium mb-3 text-secondary\">A premier public sector educational institution under the Higher Education Department, Govt. of Khyber Pakhtunkhwa. Affiliated with BISE Swat for HSSC and University of Swat for BS 4-Year degrees.</p>", MetaDescription = "About the college" };
        var adm = new WebsitePage { Title = "Admissions", Slug = "admissions", PageType = PageType.Admission, SortOrder = 2, Content = "<p>Apply online using the form below. Our admission office will review your application and contact you.</p>" };
        var deps = new WebsitePage { Title = "Departments", Slug = "departments", PageType = PageType.Departments, SortOrder = 3, Content = "<p>Our academic departments.</p>" };
        var progs = new WebsitePage { Title = "Programs", Slug = "programs", PageType = PageType.Programs, SortOrder = 4, Content = "<p>Programs offered by the college.</p>" };
        var fac = new WebsitePage { Title = "Faculty", Slug = "faculty", PageType = PageType.Faculty, SortOrder = 5, Content = "<p>Meet our teaching staff.</p>" };
        var gal = new WebsitePage { Title = "Gallery", Slug = "gallery", PageType = PageType.Gallery, SortOrder = 6, Content = "<p>Moments from campus life.</p>" };
        var news = new WebsitePage { Title = "News & Events", Slug = "news", PageType = PageType.News, SortOrder = 7, Content = "<p>Latest news, notices and events.</p>" };
        var contact = new WebsitePage { Title = "Contact Us", Slug = "contact", PageType = PageType.Contact, SortOrder = 8, Content = "<p>We would love to hear from you.</p>" };
        db.WebsitePages.AddRange(about, adm, deps, progs, fac, gal, news, contact);

        int o = 1;
        db.WebsiteMenus.Add(new WebsiteMenu { Title = "Home", Url = "/", SortOrder = o++ });
        var aboutMenu = new WebsiteMenu { Title = "About", Url = "/p/about", SortOrder = o++ };
        db.WebsiteMenus.Add(aboutMenu);
        var academics = new WebsiteMenu { Title = "Academics", Url = "/p/departments", SortOrder = o++ };
        db.WebsiteMenus.Add(academics);
        await db.SaveChangesAsync();
        db.WebsiteMenus.Add(new WebsiteMenu { Title = "Departments", Url = "/p/departments", ParentId = academics.Id, SortOrder = 1 });
        db.WebsiteMenus.Add(new WebsiteMenu { Title = "Academic Programs", Url = "/p/programs", ParentId = academics.Id, SortOrder = 2 });
        db.WebsiteMenus.Add(new WebsiteMenu { Title = "Faculty", Url = "/p/faculty", ParentId = academics.Id, SortOrder = 3 });
        db.WebsiteMenus.Add(new WebsiteMenu { Title = "News & Events", Url = "/p/news", SortOrder = o++ });
        db.WebsiteMenus.Add(new WebsiteMenu { Title = "Gallery", Url = "/p/gallery", SortOrder = o++ });
        db.WebsiteMenus.Add(new WebsiteMenu { Title = "Contact", Url = "/p/contact", SortOrder = o++ });
        db.WebsiteMenus.Add(new WebsiteMenu { Title = "About Us", Url = "/p/about", Location = MenuLocation.Footer, SortOrder = 1 });
        db.WebsiteMenus.Add(new WebsiteMenu { Title = "Admissions", Url = "/p/admissions", Location = MenuLocation.Footer, SortOrder = 2 });
        db.WebsiteMenus.Add(new WebsiteMenu { Title = "Contact", Url = "/p/contact", Location = MenuLocation.Footer, SortOrder = 3 });
        db.WebsiteMenus.Add(new WebsiteMenu { Title = "Portal Login", Url = "/Account/Login", Location = MenuLocation.Footer, SortOrder = 4 });

        int s = 1;
        db.WebsiteSections.AddRange(
            new WebsiteSection { Type = SectionType.Hero, Title = "Welcome to Government Degree College Madyan", Subtitle = "Quality higher education in the heart of Swat valley", ButtonText = "Apply for Admission", ButtonUrl = "/p/admissions", SortOrder = s++ },
            new WebsiteSection { Type = SectionType.Cards, Title = "Why Choose Us", Subtitle = "What makes our college special", Items = "Qualified Faculty|Experienced and dedicated teachers|bi-person-workspace\nModern Labs|Well-equipped science and computer labs|bi-pc-display\nLibrary|Large collection of books and references|bi-book\nAffordable|Low-cost government education|bi-cash-coin", SortOrder = s++ },
            new WebsiteSection { Type = SectionType.Stats, Title = "Our College in Numbers", Items = "Students|{students}\nTeachers|{teachers}\nDepartments|{departments}\nPrograms|{courses}", SortOrder = s++ },
            new WebsiteSection { Type = SectionType.News, Title = "Latest News & Notices", SortOrder = s++ },
            new WebsiteSection { Type = SectionType.Message, Title = "Message from the Principal", Subtitle = "Principal, GDC Madyan", Body = "<p>Welcome to our college. We are committed to nurturing knowledge, character and leadership in every student. (Edit this message from the Admin Panel.)</p>", SortOrder = s++ },
            new WebsiteSection { Type = SectionType.Events, Title = "Upcoming Events", SortOrder = s++ },
            new WebsiteSection { Type = SectionType.CallToAction, Title = "Ready to join us?", Subtitle = "Admissions are open. Apply online today.", ButtonText = "Apply Now", ButtonUrl = "/p/admissions", SortOrder = s++ });
        await db.SaveChangesAsync();
    }
}
