using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Data;

public static class TranscriptSeeder
{
    private record StudentTranscript(
        string RollNo,
        string RegNo,
        string Name,
        string Father,
        Gender Gender,
        decimal Cgpa,
        decimal[] SemGpas,
        int[][] Marks
    );

    public static async Task SeedAsync(AppDbContext db, UserManager<ApplicationUser> userMgr)
    {
        // 1. Ensure multiple Academic Sessions exist so Session dropdowns show full options (not just 2026-2027)
        var sessionSpecs = new (string Name, int StartYear, int EndYear, bool Current)[]
        {
            ("2021-2025", 2021, 2025, false),
            ("2022-2026", 2022, 2026, false),
            ("2023-2027", 2023, 2027, true),
            ("2024-2028", 2024, 2028, false),
            ("2025-2029", 2025, 2029, false),
            ("2026-2030", 2026, 2030, false),
            ("2024-2026", 2024, 2026, false),
            ("2025-2027", 2025, 2027, false),
            ("2026-2027", 2026, 2027, false),
        };
        var existingSessions = await db.AcademicSessions.ToListAsync();
        foreach (var sp in sessionSpecs)
        {
            var row = existingSessions.FirstOrDefault(s => s.Name == sp.Name);
            if (row == null)
            {
                row = new AcademicSession
                {
                    Name = sp.Name,
                    StartDate = new DateOnly(sp.StartYear, 9, 1),
                    EndDate = new DateOnly(sp.EndYear, 6, 30),
                    IsCurrent = sp.Current
                };
                db.AcademicSessions.Add(row);
            }
            else if (sp.Current)
            {
                foreach (var o in existingSessions) o.IsCurrent = false;
                row.IsCurrent = true;
            }
        }
        await db.SaveChangesAsync();

        var session2327 = await db.AcademicSessions.FirstAsync(s => s.Name == "2023-2027");
        var session2428 = await db.AcademicSessions.FirstAsync(s => s.Name == "2024-2028");
        var session2529 = await db.AcademicSessions.FirstAsync(s => s.Name == "2025-2029");

        var csDept = await db.Departments.FirstAsync(d => d.Code == "CS");
        var bscs = await db.Courses.FirstOrDefaultAsync(c => c.Code == "BSCS");
        if (bscs == null)
        {
            bscs = new Course { Name = "BS Computer Science", Code = "BSCS", DepartmentId = csDept.Id, DurationYears = 4, Description = "Four-year degree program in Computer Science." };
            db.Courses.Add(bscs);
            await db.SaveChangesAsync();
        }

        // Clean any duplicate unpaid StudentFees where the same StudentId + FeeStructureId was generated multiple times
        var allUnpaid = await db.StudentFees.Include(f => f.Payments).Where(f => f.Status == FeeStatus.Unpaid).OrderBy(f => f.Id).ToListAsync();
        var seenFeeKeys = new HashSet<(int StudentId, int FeeStructureId)>();
        var dupFees = new List<StudentFee>();
        foreach (var f in allUnpaid)
        {
            if (f.StudentId != null && f.Payments.Count == 0 && !seenFeeKeys.Add((f.StudentId.Value, f.FeeStructureId)))
                dupFees.Add(f);
        }
        if (dupFees.Count > 0)
        {
            db.StudentFees.RemoveRange(dupFees);
            await db.SaveChangesAsync();
        }

        // Ensure Session 2023-27 (57 students, Semesters I-VI) exactly matches the official transcript PDF
        await SeedSession2327Async(db, userMgr, csDept, bscs, session2327);

        // Seed Session 2024-28 (54 students, Semesters I-IV) & Session 2025-29 (50 students, Semesters I-II)
        await SeedSessions2428And2529Async(db, userMgr, csDept, bscs, session2327, session2428, session2529);

        // Ensure BS Chemistry Session 2023-27 (52 students, Semesters I-VI) matches the official transcript PDF
        await ChemistryTranscriptSeeder.SeedSession2327Async(db, userMgr);
    }

    private static async Task SeedSession2327Async(AppDbContext db, UserManager<ApplicationUser> userMgr, Department csDept, Course bscs, AcademicSession session2327)
    {

        var semesters = await db.Semesters.OrderBy(s => s.Number).ToListAsync();
        Semester Sem(int n) => semesters.First(s => s.Number == n);
        var sem7Id = Sem(7).Id;
        var sectionA = await db.Sections.FirstOrDefaultAsync(s => s.DepartmentId == csDept.Id && s.SemesterId == sem7Id)
                       ?? await db.Sections.FirstOrDefaultAsync(s => s.DepartmentId == csDept.Id);
        var csTeacherIds = await db.Teachers.Where(t => t.DepartmentId == csDept.Id).Select(t => t.Id).ToListAsync();

        // 2. Ensure all 32 BS Computer Science Courses across Semesters I to VI exist
        var subjectSpecs = new (int Sem, string Code, string Name, int Cr)[]
        {
            // Semester I (Fall)
            (1, "CS-111", "Introduction to Information and Communication Technology", 3),
            (1, "CS-112", "Programming Fundamentals", 4),
            (1, "MATH-111", "Calculus and Analytical Geometry", 3),
            (1, "ISL-111", "Islamic Studies", 2),
            (1, "PHY-111", "Applied Physics", 3),
            (1, "ENG-111", "English Composition and Comprehension", 3),
            // Semester II (Spring)
            (2, "CS-121", "Object Oriented Programming", 4),
            (2, "CS-122", "Discrete Structures", 3),
            (2, "ENG-121", "Communication and Presentation Skills", 3),
            (2, "STAT-121", "Probability and Statistics", 3),
            (2, "PAK-121", "Pakistan Studies", 2),
            (2, "ACC-121", "Principles of Accounting", 3),
            // Semester III (Fall)
            (3, "CS-231", "Data Structure and Algorithms", 4),
            (3, "CS-232", "Computer Organization and Assembly Language", 4),
            (3, "CS-233", "Digital Logic Design", 4),
            (3, "CS-234", "Professional Practices", 3),
            (3, "MATH-231", "Differential Equations", 3),
            // Semester IV (Spring)
            (4, "CS-241", "Design and Analysis of Algorithms", 3),
            (4, "CS-242", "Theory of Automata", 3),
            (4, "CS-243", "Database Systems", 4),
            (4, "MATH-241", "Linear Algebra", 3),
            (4, "MGT-241", "Organization Behavior", 3),
            // Semester V (Fall)
            (5, "CS-351", "Compiler Construction", 3),
            (5, "CS-352", "Graph Theory", 3),
            (5, "CS-353", "Operating Systems", 4),
            (5, "CS-354", "Software Engineering", 3),
            (5, "CS-355", "Numerical Computing", 3),
            // Semester VI (Spring)
            (6, "CS-361", "Artificial Intelligence", 4),
            (6, "CS-362", "Computer Networks", 4),
            (6, "CS-363", "Modern Programming Languages", 3),
            (6, "CS-364", "Advanced Software Engineering", 3),
            (6, "ENG-361", "Technical and Business Writing", 3),
        };

        var existingSubs = await db.Subjects.ToListAsync();
        var semSubjects = new Dictionary<int, List<Subject>>();
        for (int s = 1; s <= 6; s++) semSubjects[s] = new List<Subject>();

        foreach (var sp in subjectSpecs)
        {
            var sub = existingSubs.FirstOrDefault(x => x.Code == sp.Code);
            if (sub == null)
            {
                sub = new Subject
                {
                    Code = sp.Code,
                    Name = sp.Name,
                    CreditHours = sp.Cr,
                    CourseId = bscs.Id,
                    SemesterId = Sem(sp.Sem).Id,
                    TeacherId = null
                };
                db.Subjects.Add(sub);
                existingSubs.Add(sub);
            }
            semSubjects[sp.Sem].Add(sub);
        }
        await db.SaveChangesAsync();

        // 3. Create 6 Semester Examinations for BSCS Session 2023-2027
        var examNames = new (int Sem, string Name, DateOnly Date)[]
        {
            (1, "BSCS Semester-I Fall (Session 2023-27)", new DateOnly(2024, 1, 15)),
            (2, "BSCS Semester-II Spring (Session 2023-27)", new DateOnly(2024, 6, 15)),
            (3, "BSCS Semester-III Fall (Session 2023-27)", new DateOnly(2025, 1, 15)),
            (4, "BSCS Semester-IV Spring (Session 2023-27)", new DateOnly(2025, 6, 15)),
            (5, "BSCS Semester-V Fall (Session 2023-27)", new DateOnly(2026, 1, 15)),
            (6, "BSCS Semester-VI Spring (Session 2023-27)", new DateOnly(2026, 6, 15)),
        };
        var semExams = new Dictionary<int, Examination>();
        foreach (var en in examNames)
        {
            var ex = await db.Examinations.FirstOrDefaultAsync(e => e.Name == en.Name);
            if (ex == null)
            {
                ex = new Examination
                {
                    Name = en.Name,
                    Type = ExamType.Final,
                    AcademicSessionId = session2327.Id,
                    CourseId = bscs.Id,
                    SemesterId = Sem(en.Sem).Id,
                    StartDate = en.Date,
                    EndDate = en.Date.AddDays(10),
                    IsPublished = true
                };
                db.Examinations.Add(ex);
            }
            semExams[en.Sem] = ex;
        }
        await db.SaveChangesAsync();

        // 4. All 57 BS Computer Science Students from the GDC Madyan Swat Transcript PDF (Session 2023-27)
        var transcripts = new StudentTranscript[]
        {
            new("2365051", "UOS236500051", "Arshad Ali", "Tooti Khan", Gender.Male, 3.63m, new[]{2.99m,3.83m,3.78m,3.57m,3.78m,3.88m},
                new[]{ new[]{64,72,69,82,89,65}, new[]{93,81,80,93,83,91}, new[]{84,88,80,88,80}, new[]{85,80,70,83,85}, new[]{82,82,85,87,79}, new[]{85,85,76,86,85} }),
            new("2365052", "UOS236500052", "Mubashir Ahmad", "Baghe Iram", Gender.Male, 3.08m, new[]{2.52m,3.24m,2.52m,2.96m,3.66m,3.69m},
                new[]{ new[]{57,74,64,75,81,50}, new[]{89,85,68,80,80,57}, new[]{62,65,60,73,75}, new[]{77,65,60,84,80}, new[]{74,80,82,87,84}, new[]{81,87,80,88,76} }),
            new("2365053", "UOS236500053", "Adnan Khan", "Umar Ali", Gender.Male, 3.81m, new[]{3.46m,3.57m,4.00m,3.96m,3.93m,4.00m},
                new[]{ new[]{63,85,80,80,92,77}, new[]{95,77,68,85,77,92}, new[]{97,96,85,86,85}, new[]{95,85,85,83,86}, new[]{85,81,91,90,92}, new[]{93,89,87,92,85} }),
            new("2365054", "UOS236500054", "Muhammad Shafi", "Hazrat Ali", Gender.Male, 3.69m, new[]{3.63m,3.56m,3.73m,3.79m,3.51m,3.91m},
                new[]{ new[]{68,87,87,80,85,80}, new[]{91,80,73,85,74,77}, new[]{83,83,75,89,85}, new[]{93,75,85,86,82}, new[]{76,86,78,83,73}, new[]{87,88,80,88,85} }),
            new("2365055", "UOS236500055", "Brekhna Bibi", "Fasihullah", Gender.Female, 2.82m, new[]{2.30m,2.91m,2.12m,3.05m,3.16m,3.51m},
                new[]{ new[]{53,75,51,71,86,52}, new[]{75,75,66,85,82,50}, new[]{61,53,60,63,74}, new[]{82,61,68,83,74}, new[]{73,81,70,76,73}, new[]{74,85,70,88,80} }),
            new("2365056", "UOS236500056", "Abdussatar", "Ahmad Nawab Khan", Gender.Male, 3.14m, new[]{2.61m,3.28m,2.79m,3.15m,3.43m,3.68m},
                new[]{ new[]{60,72,59,80,86,54}, new[]{79,80,82,73,80,66}, new[]{67,62,63,86,78}, new[]{79,70,65,81,83}, new[]{72,82,75,89,76}, new[]{79,87,72,86,85} }),
            new("2365057", "UOS236500057", "Shaista Hameed", "Fazal Hameed Khan", Gender.Female, 3.05m, new[]{2.47m,2.95m,2.94m,2.90m,3.28m,3.81m},
                new[]{ new[]{55,80,51,82,87,51}, new[]{80,80,80,80,83,38}, new[]{62,80,70,82,68}, new[]{80,65,60,78,80}, new[]{73,80,71,85,72}, new[]{85,89,71,89,85} }),
            new("2365058", "UOS236500058", "Arifullah Khan", "Dil Khuram Khan", Gender.Male, 3.54m, new[]{3.37m,3.52m,3.39m,3.38m,3.89m,3.75m},
                new[]{ new[]{80,85,63,78,90,70}, new[]{80,76,73,88,82,81}, new[]{80,87,67,85,72}, new[]{85,79,76,66,82}, new[]{85,82,88,86,82}, new[]{90,89,75,91,79} }),
            new("2365059", "UOS236500059", "Mian Noman Shah", "Hussain Shah", Gender.Male, 2.86m, new[]{2.66m,2.73m,1.97m,3.21m,3.08m,3.64m},
                new[]{ new[]{63,74,62,76,85,50}, new[]{79,70,66,76,74,51}, new[]{50,54,62,69,72}, new[]{78,67,70,82,83}, new[]{60,85,72,82,69}, new[]{77,85,75,82,85} }),
            new("2365060", "UOS236500060", "Mahmood Ul Hasan", "Sher Zada", Gender.Male, 3.19m, new[]{2.46m,3.16m,2.79m,3.24m,3.78m,3.79m},
                new[]{ new[]{55,77,70,70,74,50}, new[]{78,80,72,78,77,63}, new[]{70,65,65,79,75}, new[]{80,72,72,78,79}, new[]{85,80,80,85,85}, new[]{89,89,77,85,80} }),
            new("2365061", "UOS236500061", "Hajar Hayat", "Hayat Khan", Gender.Female, 3.70m, new[]{3.53m,3.58m,3.54m,3.76m,4.00m,3.84m},
                new[]{ new[]{70,79,86,80,90,80}, new[]{82,80,90,88,87,64}, new[]{81,78,78,85,78}, new[]{90,82,80,82,88}, new[]{86,86,88,92,88}, new[]{92,91,80,95,81} }),
            new("2365062", "UOS236500062", "Khan Gul", "Abdul Qayyum Khan", Gender.Male, 0.13m, new[]{0.77m,0.00m,0.00m,0.00m,0.00m,0.00m},
                new[]{ new[]{43,38,50,58,64,28}, new[]{0,0,0,0,0,0}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0} }),
            new("2365063", "UOS236500063", "Hamza Khan", "Sahar Khan", Gender.Male, 0.43m, new[]{2.47m,0.00m,0.00m,0.00m,0.00m,0.00m},
                new[]{ new[]{62,69,59,75,86,50}, new[]{13,30,0,33,16,27}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0} }),
            new("2365064", "UOS236500064", "Sayed Bilal Shah", "Sayed Gul Rang Shah", Gender.Male, 2.89m, new[]{2.67m,2.71m,2.89m,2.69m,3.05m,3.35m},
                new[]{ new[]{57,74,61,75,71,71}, new[]{79,80,67,68,71,52}, new[]{72,66,65,77,80}, new[]{79,53,60,81,78}, new[]{68,85,71,77,66}, new[]{80,79,78,78,72} }),
            new("2365065", "UOS236500065", "Ameera Zeb", "Alam Zeb Mian", Gender.Female, 3.23m, new[]{3.46m,2.90m,2.37m,2.93m,3.93m,3.88m},
                new[]{ new[]{72,86,62,76,87,95}, new[]{79,68,77,76,87,50}, new[]{70,52,63,79,64}, new[]{76,78,62,67,80}, new[]{85,85,82,88,86}, new[]{89,92,76,96,85} }),
            new("2365066", "UOS236500066", "Asad Ullah Khan", "Ajab Khan", Gender.Male, 2.34m, new[]{2.63m,2.43m,1.59m,1.46m,2.62m,3.31m},
                new[]{ new[]{50,85,74,71,77,50}, new[]{73,80,53,70,70,50}, new[]{50,50,58,55,72}, new[]{71,42,24,67,65}, new[]{69,80,57,76,62}, new[]{72,82,70,82,76} }),
            new("2365067", "UOS236500067", "Sadam Hussain", "Hadi Khan", Gender.Male, 3.15m, new[]{2.99m,2.78m,2.98m,3.43m,3.19m,3.58m},
                new[]{ new[]{62,68,81,82,94,62}, new[]{73,75,77,78,62,52}, new[]{76,80,58,65,89}, new[]{81,75,72,80,85}, new[]{77,85,69,69,78}, new[]{75,85,75,86,80} }),
            new("2365068", "UOS236500068", "Sayed Hassan Shah", "Fazal Rahim", Gender.Male, 2.45m, new[]{2.45m,2.73m,1.48m,2.06m,2.70m,3.31m},
                new[]{ new[]{60,64,63,64,85,56}, new[]{81,76,65,69,73,51}, new[]{48,24,60,78,70}, new[]{75,50,29,79,79}, new[]{63,80,65,69,69}, new[]{74,80,65,85,78} }),
            new("2365069", "UOS236500069", "Rafi Ullah", "Khizar Hayat", Gender.Male, 0.28m, new[]{1.58m,0.00m,0.00m,0.00m,0.00m,0.00m},
                new[]{ new[]{60,42,55,73,71,50}, new[]{11,33,0,32,11,24}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0} }),
            new("2365070", "UOS236500070", "Arshad Khan", "Naik Zada Khan", Gender.Male, 2.79m, new[]{1.97m,2.59m,2.27m,2.92m,3.48m,3.64m},
                new[]{ new[]{60,53,60,77,71,50}, new[]{76,72,56,75,80,50}, new[]{67,57,56,71,72}, new[]{83,65,60,77,78}, new[]{78,85,73,84,73}, new[]{81,82,71,85,85} }),
            new("2365071", "UOS236500071", "Shahab Ahmad Khan", "Nisar Ahmad", Gender.Male, 2.56m, new[]{2.52m,2.21m,1.71m,2.52m,3.03m,3.49m},
                new[]{ new[]{59,60,60,70,77,78}, new[]{70,68,54,80,72,28}, new[]{50,51,56,66,70}, new[]{75,51,62,73,73}, new[]{71,85,66,72,71}, new[]{85,80,62,85,81} }),
            new("2365072", "UOS236500072", "Aziz Ahmad Khan", "Ahmad Sardar Khan", Gender.Male, 3.09m, new[]{2.41m,2.83m,2.53m,2.99m,3.93m,3.96m},
                new[]{ new[]{54,75,54,70,89,55}, new[]{84,85,63,65,67,54}, new[]{54,70,61,79,78}, new[]{80,70,60,82,77}, new[]{85,90,90,84,82}, new[]{88,90,83,87,85} }),
            new("2365073", "UOS236500073", "Suliman Khan", "Muhammad Ishaq", Gender.Male, 2.83m, new[]{2.56m,2.25m,2.90m,2.23m,3.52m,3.56m},
                new[]{ new[]{53,61,71,70,73,78}, new[]{71,68,60,76,68,35}, new[]{85,66,62,75,68}, new[]{71,60,32,82,77}, new[]{80,76,74,85,82}, new[]{81,81,76,85,76} }),
            new("2365074", "UOS236500074", "Noor Ullah Umar", "Umar Wahid", Gender.Male, 3.44m, new[]{3.62m,3.76m,3.32m,3.22m,3.01m,3.69m},
                new[]{ new[]{85,91,66,85,90,75}, new[]{95,86,85,75,76,83}, new[]{75,78,76,77,78}, new[]{85,62,75,84,70}, new[]{72,83,67,73,70}, new[]{80,82,85,89,77} }),
            new("2365075", "UOS236500075", "Laraib Abbasi", "Abdul Qadir Khan", Gender.Female, 1.14m, new[]{2.47m,1.89m,2.18m,0.00m,0.00m,0.00m},
                new[]{ new[]{50,72,65,80,77,58}, new[]{50,69,63,76,68,34}, new[]{60,53,60,70,74}, new[]{0,16,15,19,0}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0} }),
            new("2365076", "UOS236500076", "Fahad Ali Shah", "Muhammad Ali Shah", Gender.Male, 2.52m, new[]{2.79m,2.19m,2.23m,1.76m,2.96m,3.20m},
                new[]{ new[]{52,85,55,80,88,65}, new[]{61,70,68,78,63,25}, new[]{53,58,60,79,75}, new[]{63,50,32,74,71}, new[]{60,85,71,84,60}, new[]{72,85,55,85,77} }),
            new("2365077", "UOS236500077", "Shahzad Ahmad", "Muhammad Dawood", Gender.Male, 2.06m, new[]{2.58m,1.84m,1.32m,1.69m,2.12m,2.81m},
                new[]{ new[]{51,85,59,75,85,50}, new[]{53,76,54,76,60,28}, new[]{34,50,52,70,62}, new[]{60,52,27,77,67}, new[]{57,82,55,57,62}, new[]{73,75,55,68,78} }),
            new("2365078", "UOS236500078", "Israr Khan", "Naik Amal Khan", Gender.Male, 3.01m, new[]{3.37m,2.63m,2.73m,2.74m,3.09m,3.49m},
                new[]{ new[]{62,70,85,79,86,85}, new[]{66,70,70,79,70,56}, new[]{65,66,63,81,74}, new[]{79,60,65,70,75}, new[]{63,85,75,73,70}, new[]{74,85,71,86,77} }),
            new("2365079", "UOS236500079", "Fatima Ali", "Asghar Ali Mian", Gender.Female, 3.76m, new[]{3.53m,3.88m,3.64m,3.81m,3.94m,3.79m},
                new[]{ new[]{70,92,88,78,92,70}, new[]{98,85,81,92,80,88}, new[]{76,82,79,85,86}, new[]{88,85,78,85,83}, new[]{89,82,86,86,94}, new[]{90,88,77,88,80} }),
            new("2365080", "UOS236500080", "Inamullah Khan", "Jehan Zada", Gender.Male, 0.23m, new[]{1.29m,0.00m,0.00m,0.00m,0.00m,0.00m},
                new[]{ new[]{50,17,50,60,79,50}, new[]{0,0,0,0,0,0}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0} }),
            new("2365081", "UOS236500081", "Lal Rukh AkhundKhel", "Mohammad Ali Mian", Gender.Female, 3.51m, new[]{3.36m,3.22m,3.23m,3.44m,4.00m,3.88m},
                new[]{ new[]{77,86,54,75,90,91}, new[]{86,79,76,85,78,50}, new[]{73,75,77,77,77}, new[]{81,77,80,74,81}, new[]{85,85,85,89,91}, new[]{82,88,82,85,85} }),
            new("2365082", "UOS236500082", "Bilal Rahmat", "Rahmat Sher", Gender.Male, 3.16m, new[]{3.11m,2.77m,3.16m,2.96m,3.19m,3.79m},
                new[]{ new[]{60,81,85,70,88,60}, new[]{84,82,63,76,74,33}, new[]{82,85,60,81,65}, new[]{82,72,52,85,80}, new[]{73,81,62,92,78}, new[]{85,80,86,85,80} }),
            new("2365083", "UOS236500083", "Awais Mian", "Mian Faqir Shah", Gender.Male, 0.35m, new[]{1.22m,0.81m,0.00m,0.00m,0.00m,0.00m},
                new[]{ new[]{60,61,43,48,55,50}, new[]{67,31,0,35,63,21}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0} }),
            new("2365084", "UOS236500084", "Abdullah", "Ilyas Khan", Gender.Male, 2.74m, new[]{2.11m,2.28m,2.04m,3.01m,3.53m,3.65m},
                new[]{ new[]{51,64,70,71,68,50}, new[]{65,70,66,72,77,39}, new[]{51,55,68,67,70}, new[]{78,72,62,77,79}, new[]{80,80,79,85,76}, new[]{80,85,73,85,81} }),
            new("2365085", "UOS236500085", "Monawar Shah", "Muhammad Ghufran", Gender.Male, 0.00m, new[]{0.00m,0.00m,0.00m,0.00m,0.00m,0.00m},
                new[]{ new[]{0,25,30,17,28,34}, new[]{0,0,0,0,0,0}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0} }),
            new("2365086", "UOS236500086", "Najeeb Ullah", "Fazal Manan", Gender.Male, 3.28m, new[]{3.07m,2.80m,3.28m,3.21m,3.66m,3.75m},
                new[]{ new[]{62,68,70,80,90,81}, new[]{74,80,62,82,74,50}, new[]{82,72,66,82,82}, new[]{86,60,66,85,83}, new[]{82,86,78,77,87}, new[]{81,85,94,94,73} }),
            new("2365087", "UOS236500087", "Mehran Shah Mian", "Anwar Shah Mian", Gender.Male, 2.55m, new[]{2.24m,2.24m,1.96m,2.57m,2.87m,3.52m},
                new[]{ new[]{52,64,53,73,66,75}, new[]{61,70,66,65,71,50}, new[]{77,50,53,60,63}, new[]{67,62,55,74,83}, new[]{68,80,64,83,62}, new[]{79,85,61,85,85} }),
            new("2365088", "UOS236500088", "Rija Rahim", "Rahim Ullah", Gender.Female, 2.55m, new[]{1.83m,2.48m,1.62m,2.89m,3.31m,3.31m},
                new[]{ new[]{60,60,50,68,68,50}, new[]{64,65,70,77,70,53}, new[]{70,52,55,65,46}, new[]{85,65,56,81,77}, new[]{75,85,66,73,86}, new[]{78,92,63,78,75} }),
            new("2365089", "UOS236500089", "Kamran Ullah", "Sher Ali", Gender.Male, 3.13m, new[]{2.64m,3.18m,2.59m,2.87m,3.68m,3.86m},
                new[]{ new[]{60,72,69,75,85,50}, new[]{87,72,73,78,78,60}, new[]{70,68,60,73,68}, new[]{77,64,61,77,80}, new[]{76,83,78,86,88}, new[]{85,88,74,87,85} }),
            new("2365090", "UOS236500090", "Sarfaraz Ahmad", "Muhammad Yousaf", Gender.Male, 0.89m, new[]{3.02m,2.07m,0.00m,0.00m,0.00m,0.00m},
                new[]{ new[]{62,77,69,80,91,67}, new[]{63,68,65,61,78,32}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0} }),
            new("2365091", "UOS236500091", "Maaz Khan", "Wiqar Ahmad", Gender.Male, 3.27m, new[]{3.24m,3.22m,3.18m,2.29m,3.87m,3.80m},
                new[]{ new[]{62,85,78,80,91,62}, new[]{91,70,73,73,81,68}, new[]{75,61,81,75,85}, new[]{76,62,24,78,76}, new[]{85,86,85,93,76}, new[]{76,92,83,89,85} }),
            new("2365092", "UOS236500092", "Mian Anees Hussain", "Azim Shah Mian", Gender.Male, 2.48m, new[]{2.88m,2.52m,1.07m,2.03m,2.87m,3.58m},
                new[]{ new[]{65,80,58,75,85,63}, new[]{82,80,64,68,67,37}, new[]{43,44,55,58,68}, new[]{72,56,42,71,76}, new[]{63,83,61,74,75}, new[]{74,86,73,81,85} }),
            new("2365093", "UOS236500093", "Yaqoob Khan", "Muhammad Zahir Khan", Gender.Male, 2.62m, new[]{2.21m,2.32m,2.79m,2.23m,2.86m,3.35m},
                new[]{ new[]{65,76,59,63,60,50}, new[]{73,72,63,60,62,50}, new[]{73,76,67,64,66}, new[]{77,62,35,73,76}, new[]{65,82,73,66,67}, new[]{70,79,82,85,72} }),
            new("2365094", "UOS236500094", "Safeer Ahmad", "Sherin Zada", Gender.Male, 2.83m, new[]{2.42m,2.58m,1.87m,3.33m,3.36m,3.56m},
                new[]{ new[]{50,75,59,80,85,50}, new[]{63,78,73,75,68,50}, new[]{50,60,56,69,65}, new[]{81,72,71,84,78}, new[]{77,82,76,70,82}, new[]{85,86,62,82,81} }),
            new("2365095", "UOS236500095", "Samoona Karam", "Mian Gul Karam", Gender.Female, 3.36m, new[]{3.05m,3.17m,2.84m,3.45m,3.93m,3.81m},
                new[]{ new[]{65,85,61,73,85,64}, new[]{82,67,88,80,88,54}, new[]{76,65,60,83,72}, new[]{85,73,72,77,87}, new[]{85,81,85,95,86}, new[]{88,89,74,89,82} }),
            new("2365096", "UOS236500096", "Latif Ur Rahman", "Abdur Rahman", Gender.Male, 3.19m, new[]{3.33m,2.74m,2.68m,3.03m,3.44m,3.98m},
                new[]{ new[]{60,80,73,80,84,89}, new[]{65,78,73,76,80,51}, new[]{64,72,61,71,74}, new[]{83,65,62,79,81}, new[]{72,90,73,83,78}, new[]{86,85,84,88,85} }),
            new("2365097", "UOS236500097", "Masood Ahmad", "Rahmat Ali", Gender.Male, 2.64m, new[]{2.49m,2.55m,2.42m,2.76m,2.48m,3.15m},
                new[]{ new[]{60,69,57,71,62,80}, new[]{71,74,75,77,68,38}, new[]{60,66,61,63,78}, new[]{68,70,62,73,76}, new[]{65,80,53,72,68}, new[]{70,81,63,85,72} }),
            new("2365098", "UOS236500098", "Shuaib Khan", "Alamgir Khan", Gender.Male, 3.29m, new[]{3.14m,3.01m,2.62m,3.31m,3.76m,4.00m},
                new[]{ new[]{60,72,89,63,77,85}, new[]{70,75,73,73,80,68}, new[]{66,65,60,81,71}, new[]{85,72,60,85,85}, new[]{72,86,91,87,82}, new[]{90,85,86,89,85} }),
            new("2365099", "UOS236500099", "Ibrar Ahmad", "Bakht Wazir", Gender.Male, 2.60m, new[]{2.09m,2.37m,2.42m,2.58m,2.89m,3.32m},
                new[]{ new[]{56,59,85,68,50,57}, new[]{72,67,63,70,63,51}, new[]{79,62,54,65,70}, new[]{70,55,60,75,81}, new[]{64,85,65,70,72}, new[]{65,85,71,85,78} }),
            new("2365100", "UOS236500100", "Rizwan Hussain", "Amjad Hussain", Gender.Male, 3.85m, new[]{3.40m,3.82m,4.00m,4.00m,3.94m,4.00m},
                new[]{ new[]{70,90,57,85,95,84}, new[]{98,85,85,82,85,74}, new[]{92,93,85,94,85}, new[]{93,87,85,87,90}, new[]{88,85,85,91,82}, new[]{91,90,92,90,85} }),
            new("2365101", "UOS236500101", "Roma Bibi", "Razimand Khan", Gender.Female, 3.78m, new[]{3.64m,3.75m,3.57m,3.88m,3.88m,4.00m},
                new[]{ new[]{78,85,85,80,90,70}, new[]{99,82,87,85,88,70}, new[]{82,80,77,79,86}, new[]{90,86,80,94,85}, new[]{85,90,80,92,94}, new[]{91,93,85,93,85} }),
            new("2365102", "UOS236500102", "Sahil Aziz", "Qari Bacha Zada", Gender.Male, 3.14m, new[]{2.87m,2.96m,2.89m,3.18m,3.56m,3.45m},
                new[]{ new[]{67,77,69,83,88,51}, new[]{88,73,68,80,75,51}, new[]{66,72,61,85,75}, new[]{83,68,67,78,83}, new[]{80,85,74,84,77}, new[]{85,86,63,78,74} }),
            new("2265058", "UOS226500058", "Adnan Zia (SR)", "Zia Ullah", Gender.Male, 2.09m, new[]{2.58m,1.73m,1.07m,1.78m,2.44m,3.02m},
                new[]{ new[]{81,69,70,59,69,55}, new[]{54,69,57,67,64,27}, new[]{40,40,52,63,67}, new[]{73,50,33,78,60}, new[]{51,82,52,76,76}, new[]{70,80,62,76,75} }),
            new("2265074", "UOS226500074", "Abdul Wahid Shah (SR)", "-", Gender.Male, 2.21m, new[]{2.29m,2.12m,0.00m,0.00m,0.00m,0.00m},
                new[]{ new[]{70,67,70,80,38,66}, new[]{55,73,62,80,71,26}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0}, new[]{0,0,0,0,0} }),
            new("2265100", "UOS226500100", "Syed Zainuddin (SR)", "Sayed Sardarud Din", Gender.Male, 2.19m, new[]{1.84m,2.41m,1.28m,1.96m,2.61m,3.17m},
                new[]{ new[]{72,54,69,67,54,50}, new[]{71,81,61,75,66,37}, new[]{35,55,51,57,66}, new[]{64,51,50,75,65}, new[]{55,82,65,72,67}, new[]{73,78,66,79,79} }),
            new("2357039", "UOS235700039", "Fasihullah (mig)", "Muhammad Saleem", Gender.Male, 2.57m, new[]{1.93m,2.50m,3.28m,1.58m,2.63m,3.42m},
                new[]{ new[]{63,72,50,72,53,50}, new[]{67,51,76,67,56,82}, new[]{74,72,78,79,80}, new[]{62,51,41,64,69}, new[]{60,78,62,74,66}, new[]{73,85,67,85,78} }),
            new("2363083", "UOS236300083", "Wafa Zada (mig)", "Bakht Zada", Gender.Male, 3.28m, new[]{2.81m,2.51m,3.44m,3.17m,4.00m,3.84m},
                new[]{ new[]{80,62,53,77,82,75}, new[]{64,50,69,61,73,94}, new[]{73,81,76,80,83}, new[]{85,65,65,86,76}, new[]{87,85,86,91,94}, new[]{85,87,80,89,81} }),
        };

        var sem7 = Sem(7);   // Fall 2026: batch 2023-27 has completed 6 semesters and is now in Semester VII (In Progress)
        var sem7SubIds = await db.Subjects.AsNoTracking().Where(s => s.CourseId == bscs.Id && s.SemesterId == sem7.Id).Select(s => s.Id).ToListAsync();
        var sem78ExamIds = await db.Examinations.AsNoTracking().Where(e => e.AcademicSessionId == session2327.Id && (e.SemesterId == sem7.Id || e.Semester!.Number >= 7)).Select(e => e.Id).ToListAsync();

        foreach (var tr in transcripts)
        {
            var email = $"{tr.RollNo}@gdcmadyan.edu.pk";
            var u = await userMgr.FindByNameAsync(tr.RegNo);
            if (u == null)
            {
                u = new ApplicationUser
                {
                    UserName = tr.RegNo,
                    Email = email,
                    FullName = tr.Name,
                    IsActive = true,
                    EmailConfirmed = true
                };
                await userMgr.CreateAsync(u, AccountProvisioner.DefaultPassword);
                await userMgr.AddToRoleAsync(u, Roles.Student);
            }

            var st = await db.Students.FirstOrDefaultAsync(s => s.RegistrationNo == tr.RegNo || s.RollNo == tr.RollNo);
            if (st == null)
            {
                st = new Student
                {
                    UserId = u.Id,
                    RollNo = tr.RollNo,
                    RegistrationNo = tr.RegNo,
                    FullName = tr.Name,
                    FatherName = tr.Father,
                    Gender = tr.Gender,
                    DateOfBirth = new DateOnly(2005, 3, 15),
                    Email = email,
                    Address = "Madyan, District Swat",
                    DepartmentId = csDept.Id,
                    CourseId = bscs.Id,
                    SemesterId = sem7.Id,
                    SectionId = sectionA?.Id,
                    AcademicSessionId = session2327.Id,
                    AdmissionDate = new DateOnly(2023, 9, 1),
                    Status = PersonStatus.Active
                };
                db.Students.Add(st);
                await db.SaveChangesAsync();
            }
            else
            {
                st.UserId ??= u.Id;
                st.RollNo = tr.RollNo;
                st.RegistrationNo = tr.RegNo;
                st.FullName = tr.Name;
                st.FatherName = tr.Father;
                st.Gender = tr.Gender;
                st.DepartmentId = csDept.Id;
                st.CourseId = bscs.Id;
                st.SemesterId = sem7.Id;
                st.AcademicSessionId = session2327.Id;
                await db.SaveChangesAsync();
            }

            // Remove any Semester 7/8 marks or results for this student (Semester 7 is currently ongoing / In Progress)
            var staleSem7Marks = await db.Marks.Where(m => m.StudentId == st.Id && (sem7SubIds.Contains(m.SubjectId) || sem78ExamIds.Contains(m.ExaminationId))).ToListAsync();
            if (staleSem7Marks.Count > 0) db.Marks.RemoveRange(staleSem7Marks);
            var staleSem7Results = await db.Results.Where(r => r.StudentId == st.Id && sem78ExamIds.Contains(r.ExaminationId)).ToListAsync();
            if (staleSem7Results.Count > 0) db.Results.RemoveRange(staleSem7Results);

            var existingMarks = await db.Marks.Where(m => m.StudentId == st.Id && !sem7SubIds.Contains(m.SubjectId)).ToListAsync();
            var existingResults = await db.Results.Where(r => r.StudentId == st.Id && !sem78ExamIds.Contains(r.ExaminationId)).ToListAsync();
            if (existingMarks.Count > 0) db.Marks.RemoveRange(existingMarks);
            if (existingResults.Count > 0) db.Results.RemoveRange(existingResults);
            await db.SaveChangesAsync();

            var existingEnrollSubIds = (await db.Enrollments.Where(e => e.StudentId == st.Id).Select(e => e.SubjectId).ToListAsync()).ToHashSet();

            for (int s = 1; s <= 6; s++)
            {
                var subs = semSubjects[s];
                var exam = semExams[s];
                var mArr = tr.Marks[s - 1];
                decimal totalMarks = subs.Count * 100m;
                decimal obtainedMarks = 0;

                for (int i = 0; i < subs.Count; i++)
                {
                    var got = i < mArr.Length ? mArr[i] : 0;
                    obtainedMarks += got;
                    var pres = Math.Clamp(Math.Round(got * 0.10m, 0), 0, 10);
                    var quiz = Math.Clamp(Math.Round(got * 0.05m, 0), 0, 5);
                    var asgn = Math.Clamp(Math.Round(got * 0.05m, 0), 0, 5);
                    var mid = Math.Clamp(Math.Round(got * 0.20m, 0), 0, 20);
                    var fin = Math.Clamp(got - (pres + quiz + asgn + mid), 0, 60);
                    db.Marks.Add(new Mark
                    {
                        ExaminationId = exam.Id,
                        SubjectId = subs[i].Id,
                        StudentId = st.Id,
                        PresentationMarks = pres,
                        QuizMarks = quiz,
                        AssignmentMarks = asgn,
                        MidtermMarks = mid,
                        FinalMarks = fin,
                        TotalMarks = 100,
                        ObtainedMarks = got
                    });
                    if (existingEnrollSubIds.Add(subs[i].Id))
                    {
                        db.Enrollments.Add(new Enrollment
                        {
                            StudentId = st.Id,
                            SubjectId = subs[i].Id,
                            AcademicSessionId = session2327.Id
                        });
                    }
                }

                var pct = Math.Round(obtainedMarks / totalMarks * 100m, 2);
                var semGpa = tr.SemGpas[s - 1];
                db.Results.Add(new Result
                {
                    ExaminationId = exam.Id,
                    StudentId = st.Id,
                    TotalMarks = totalMarks,
                    ObtainedMarks = obtainedMarks,
                    Percentage = pct,
                    Gpa = semGpa,
                    Cgpa = tr.Cgpa,
                    Grade = pct < 50 ? "F" : GradeHelper.Grade(pct),
                    IsPass = semGpa > 0 && pct >= 50,
                    IsPublished = true
                });
            }
            // Enroll active Semester 7 students in the ongoing Semester 7 subjects (without marks/results)
            foreach (var s7SubId in sem7SubIds)
            {
                if (existingEnrollSubIds.Add(s7SubId))
                {
                    db.Enrollments.Add(new Enrollment
                    {
                        StudentId = st.Id,
                        SubjectId = s7SubId,
                        AcademicSessionId = session2327.Id
                    });
                }
            }
            await db.SaveChangesAsync();
        }
    }

    private static async Task SeedSessions2428And2529Async(
        AppDbContext db,
        UserManager<ApplicationUser> userMgr,
        Department csDept,
        Course bscs,
        AcademicSession session2327,
        AcademicSession session2428,
        AcademicSession session2529)
    {
        var semesters = await db.Semesters.OrderBy(s => s.Number).ToListAsync();
        Semester Sem(int n) => semesters.First(s => s.Number == n);
        var existingSubs = await db.Subjects.Where(s => s.CourseId == bscs.Id).ToListAsync();
        Subject EnsureSubject(int semNum, string code, string name, int cr)
        {
            var semId = Sem(semNum).Id;
            var sub = existingSubs.FirstOrDefault(x => x.Code.Equals(code, StringComparison.OrdinalIgnoreCase))
                      ?? existingSubs.FirstOrDefault(x => x.SemesterId == semId && x.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && x.CreditHours == cr);
            if (sub == null)
            {
                sub = new Subject
                {
                    Code = code,
                    Name = name,
                    CreditHours = cr,
                    CourseId = bscs.Id,
                    SemesterId = semId,
                    TeacherId = null
                };
                db.Subjects.Add(sub);
                existingSubs.Add(sub);
            }
            return sub;
        }

        // Session 2024-28 Curriculum Subjects (Semesters I to IV)
        var subs2428 = new Dictionary<int, List<Subject>>
        {
            [1] = new()
            {
                EnsureSubject(1, "ENG-101", "Functional English", 3),
                EnsureSubject(1, "CS-112", "Programming Fundamentals", 4),
                EnsureSubject(1, "CS-111", "Introduction to Information and Communication Technology", 3),
                EnsureSubject(1, "ISL-111", "Islamic Studies", 2),
                EnsureSubject(1, "ECO-101", "Introduction to Economics", 3),
                EnsureSubject(1, "PHY-111", "Applied Physics", 3),
                EnsureSubject(1, "HQ-101", "Teaching of the Holy Quran with translation, Tafseer and Tajweed", 0),
                EnsureSubject(1, "MATH-101N", "Mathematics-I", 0),
            },
            [2] = new()
            {
                EnsureSubject(2, "PAK-121", "Pakistan Studies", 2),
                EnsureSubject(2, "CS-121", "Object Oriented Programming", 4),
                EnsureSubject(2, "ENG-122", "English-II (Expository Writing)", 3),
                EnsureSubject(2, "CS-124", "Professional Practices", 2),
                EnsureSubject(2, "MATH-121", "Calculus and Analytic Geometry", 3),
                EnsureSubject(2, "PAK-122", "Ideology and Constitution of Pakistan", 2),
                EnsureSubject(2, "SOC-121", "Civic and Community Engagement", 2),
                EnsureSubject(2, "HQ-102", "Teaching of the Holy Quran with translation, Tafseer and Tajweed", 0),
                EnsureSubject(2, "MATH-102N", "Mathematics-II (Only Student with Medical Background)", 0),
            },
            [3] = new()
            {
                EnsureSubject(3, "CS-231", "Data Structures", 4),
                EnsureSubject(3, "CS-235", "Computer Networks", 3),
                EnsureSubject(3, "CS-233", "Digital Logic Design", 3),
                EnsureSubject(3, "ENG-231", "Technical & Business Writing", 3),
                EnsureSubject(3, "MGT-231", "Entrepreneurship", 2),
                EnsureSubject(3, "CS-236", "Quantitative Reasoning-1 (Discrete Structures)", 3),
                EnsureSubject(3, "HQ-203", "Teaching of the Holy Quran with translation, Tafseer and Tajweed", 0),
            },
            [4] = new()
            {
                EnsureSubject(4, "CS-243", "Database System", 4),
                EnsureSubject(4, "CS-244", "Operating System", 3),
                EnsureSubject(4, "CS-241", "Analysis of Algorithms", 3),
                EnsureSubject(4, "CS-245", "Computer Organization and Assembly Language", 3),
                EnsureSubject(4, "MGT-242", "Introduction to Marketing", 3),
                EnsureSubject(4, "HQ-204", "Teaching of the Holy Quran with translation, Tafseer and Tajweed", 0),
            }
        };

        // Session 2025-29 Curriculum Subjects (Semesters I to II)
        var subs2529 = new Dictionary<int, List<Subject>>
        {
            [1] = new()
            {
                EnsureSubject(1, "ISL-101", "Seerat Un Nabi", 2),
                EnsureSubject(1, "CS-112", "Programming Fundamentals", 4),
                EnsureSubject(1, "CS-110", "Introduction to ICT", 3),
                EnsureSubject(1, "ENG-101", "Functional English", 3),
                EnsureSubject(1, "ECO-102", "Introduction to Economics", 2),
                EnsureSubject(1, "PHY-111", "Applied Physics", 3),
                EnsureSubject(1, "MATH-101N", "Mathematics-I", 0),
            },
            [2] = new()
            {
                EnsureSubject(2, "ENG-123", "Expository Writing", 3),
                EnsureSubject(2, "MATH-122", "Basic Mathematics", 3),
                EnsureSubject(2, "STAT-122", "Basic Statistics", 3),
                EnsureSubject(2, "MATH-123", "QR-I (Calculus and Analytical Geometry)", 3),
                EnsureSubject(2, "ISL-122", "Fehm-e-Quran", 1),
                EnsureSubject(2, "CS-121", "Object Oriented Programming", 4),
                EnsureSubject(2, "MATH-102N", "Mathematics-II", 0),
            }
        };
        await db.SaveChangesAsync();

        async Task<Examination> EnsureExamAsync(AcademicSession ses, int semNum, string name, DateOnly date)
        {
            var ex = await db.Examinations.FirstOrDefaultAsync(e => e.Name == name);
            if (ex == null)
            {
                ex = new Examination
                {
                    Name = name,
                    Type = ExamType.Final,
                    AcademicSessionId = ses.Id,
                    CourseId = bscs.Id,
                    SemesterId = Sem(semNum).Id,
                    StartDate = date,
                    EndDate = date.AddDays(10),
                    IsPublished = true
                };
                db.Examinations.Add(ex);
                await db.SaveChangesAsync();
            }
            return ex;
        }

        var exams2428 = new Dictionary<int, Examination>
        {
            [1] = await EnsureExamAsync(session2428, 1, "BSCS Semester-I Fall (Session 2024-28)", new DateOnly(2025, 1, 15)),
            [2] = await EnsureExamAsync(session2428, 2, "BSCS Semester-II Spring (Session 2024-28)", new DateOnly(2025, 6, 15)),
            [3] = await EnsureExamAsync(session2428, 3, "BSCS Semester-III Fall (Session 2024-28)", new DateOnly(2026, 1, 15)),
            [4] = await EnsureExamAsync(session2428, 4, "BSCS Semester-IV Spring (Session 2024-28)", new DateOnly(2026, 6, 15)),
        };

        var exams2529 = new Dictionary<int, Examination>
        {
            [1] = await EnsureExamAsync(session2529, 1, "BSCS Semester-I Fall (Session 2025-29)", new DateOnly(2026, 1, 15)),
            [2] = await EnsureExamAsync(session2529, 2, "BSCS Semester-II Spring (Session 2025-29)", new DateOnly(2026, 6, 15)),
        };

        async Task UpsertStudentTranscriptAsync(
            StudentTranscript tr,
            AcademicSession session,
            int currentSemNum,
            DateOnly admissionDate,
            Dictionary<int, List<Subject>> semSubjectMap,
            Dictionary<int, Examination> semExamMap)
        {
            var email = $"{tr.RollNo}@gdcmadyan.edu.pk";
            var u = await userMgr.FindByNameAsync(tr.RegNo);
            if (u == null)
            {
                u = new ApplicationUser
                {
                    UserName = tr.RegNo,
                    Email = email,
                    FullName = tr.Name,
                    IsActive = true,
                    EmailConfirmed = true
                };
                await userMgr.CreateAsync(u, AccountProvisioner.DefaultPassword);
                await userMgr.AddToRoleAsync(u, Roles.Student);
            }

            var st = await db.Students.FirstOrDefaultAsync(s => s.RegistrationNo == tr.RegNo || s.RollNo == tr.RollNo);
            var targetSemId = Sem(currentSemNum).Id;
            if (st == null)
            {
                st = new Student
                {
                    UserId = u.Id,
                    RollNo = tr.RollNo,
                    RegistrationNo = tr.RegNo,
                    FullName = tr.Name,
                    FatherName = tr.Father,
                    Gender = tr.Gender,
                    DateOfBirth = new DateOnly(2006, 4, 15),
                    Email = email,
                    Address = "Madyan, District Swat",
                    DepartmentId = csDept.Id,
                    CourseId = bscs.Id,
                    SemesterId = targetSemId,
                    AcademicSessionId = session.Id,
                    AdmissionDate = admissionDate,
                    Status = PersonStatus.Active
                };
                db.Students.Add(st);
                await db.SaveChangesAsync();
            }
            else
            {
                st.UserId ??= u.Id;
                st.RollNo = tr.RollNo;
                st.RegistrationNo = tr.RegNo;
                st.FullName = tr.Name;
                st.FatherName = tr.Father;
                st.Gender = tr.Gender;
                st.DepartmentId = csDept.Id;
                st.CourseId = bscs.Id;
                st.SemesterId = targetSemId;
                st.AcademicSessionId = session.Id;
                await db.SaveChangesAsync();
            }

            // Clear any old marks/results for this student in these exams so re-seeding is clean
            var oldMarks = await db.Marks.Where(m => m.StudentId == st.Id).ToListAsync();
            var oldResults = await db.Results.Where(r => r.StudentId == st.Id).ToListAsync();
            var oldEnrolls = await db.Enrollments.Where(e => e.StudentId == st.Id).ToListAsync();
            if (oldMarks.Count > 0) db.Marks.RemoveRange(oldMarks);
            if (oldResults.Count > 0) db.Results.RemoveRange(oldResults);
            if (oldEnrolls.Count > 0) db.Enrollments.RemoveRange(oldEnrolls);
            await db.SaveChangesAsync();

            var enrolledSubIds = new HashSet<int>();
            for (int s = 1; s <= tr.Marks.Length; s++)
            {
                var mArr = tr.Marks[s - 1];
                if (mArr == null || mArr.Length == 0) continue;
                var subs = semSubjectMap[s];
                var exam = semExamMap[s];
                int countToSave = Math.Min(subs.Count, mArr.Length);
                decimal totalMarks = countToSave * 100m;
                decimal obtainedMarks = 0;

                for (int i = 0; i < countToSave; i++)
                {
                    var sub = subs[i];
                    var got = mArr[i];
                    obtainedMarks += got;
                    var pres = Math.Clamp(Math.Round(got * 0.10m, 0), 0, 10);
                    var quiz = Math.Clamp(Math.Round(got * 0.05m, 0), 0, 5);
                    var asgn = Math.Clamp(Math.Round(got * 0.05m, 0), 0, 5);
                    var mid = Math.Clamp(Math.Round(got * 0.20m, 0), 0, 20);
                    var fin = Math.Clamp(got - (pres + quiz + asgn + mid), 0, 60);

                    db.Marks.Add(new Mark
                    {
                        ExaminationId = exam.Id,
                        SubjectId = sub.Id,
                        StudentId = st.Id,
                        PresentationMarks = pres,
                        QuizMarks = quiz,
                        AssignmentMarks = asgn,
                        MidtermMarks = mid,
                        FinalMarks = fin,
                        TotalMarks = 100,
                        ObtainedMarks = got
                    });

                    if (enrolledSubIds.Add(sub.Id))
                    {
                        db.Enrollments.Add(new Enrollment
                        {
                            StudentId = st.Id,
                            SubjectId = sub.Id,
                            AcademicSessionId = session.Id
                        });
                    }
                }

                var pct = totalMarks > 0 ? Math.Round(obtainedMarks / totalMarks * 100m, 2) : 0m;
                var semGpa = s - 1 < tr.SemGpas.Length ? tr.SemGpas[s - 1] : 0m;
                db.Results.Add(new Result
                {
                    ExaminationId = exam.Id,
                    StudentId = st.Id,
                    TotalMarks = totalMarks,
                    ObtainedMarks = obtainedMarks,
                    Percentage = pct,
                    Gpa = semGpa,
                    Cgpa = tr.Cgpa,
                    Grade = pct < 50 ? "F" : GradeHelper.Grade(pct),
                    IsPass = semGpa > 0 && pct >= 50,
                    IsPublished = true
                });
            }
            await db.SaveChangesAsync();
        }

        // Seed all 54 BSCS Students of Session 2024-28 (Semesters I to IV, currently in Semester V - Fall 2026 In Progress)
        {
            var batch2428 = new StudentTranscript[]
            {
                new("2465051", "UOS246500051", "Saliha Khalid", "Khalid Mian", Gender.Female, 3.82m, new[]{3.56m,3.97m,3.95m,3.79m},
                    new[]{ new[]{85,68,80,89,82,95,82,80}, new[]{84,91,85,84,86,84,94,68,55}, new[]{85,86,83,85,95,84,67}, new[]{88,89,85,81,77,80} }),
                new("2465052", "UOS246500052", "Muhammad Aziz Khan", "Ihsan Ullah", Gender.Male, 1.27m, new[]{2.54m,0.00m},
                    new[]{ new[]{77,50,61,69,69,89,75,63}, new[]{29,21,24,35,31,29,32,24,30} }),
                new("2465053", "UOS246500053", "Hamza Rahmat", "Rahmat Ali", Gender.Male, 1.48m, new[]{2.95m,0.00m},
                    new[]{ new[]{84,63,57,83,66,87,85,69}, new[]{0,0,0,0,0,0,0,9,0} }),
                new("2465054", "UOS246500054", "Tahad Saeed", "Muhammad Saeed", Gender.Male, 3.32m, new[]{3.19m,3.22m,3.45m,3.45m},
                    new[]{ new[]{76,65,75,75,76,86,81,80}, new[]{81,74,65,75,82,79,75,64,77}, new[]{80,83,70,82,75,81,66}, new[]{84,79,76,79,73,82} }),
                new("2465055", "UOS246500055", "Waheed Ullah", "Rahim Ullah", Gender.Male, 3.38m, new[]{3.13m,3.49m,3.50m,3.39m},
                    new[]{ new[]{76,64,75,79,71,84,82,79}, new[]{82,84,70,73,81,75,86,65,75}, new[]{73,85,76,83,82,76,67}, new[]{83,78,79,80,69,86} }),
                new("2465056", "UOS246500056", "Abdullah", "Muhammad Zada", Gender.Male, 2.76m, new[]{2.21m,2.43m,3.27m,3.19m},
                    new[]{ new[]{65,55,57,68,61,77,74,74}, new[]{62,60,71,67,61,67,75,56,66}, new[]{74,79,68,78,74,83,58}, new[]{82,71,76,75,69,86} }),
                new("2465057", "UOS246500057", "Kashif Khan", "Arsala Khan", Gender.Male, 2.94m, new[]{2.57m,2.33m,3.34m,3.57m},
                    new[]{ new[]{75,58,66,68,62,79,83,80}, new[]{61,70,60,74,50,64,75,60,64}, new[]{72,81,70,82,78,82,63}, new[]{86,77,83,79,74,81} }),
                new("2465058", "UOS246500058", "Himayat Ullah Mian", "Ubaid Ullah", Gender.Male, 3.74m, new[]{3.47m,3.76m,3.88m,3.89m},
                    new[]{ new[]{83,80,78,75,70,90,86,80}, new[]{88,94,82,82,80,76,93,84,80}, new[]{86,86,77,88,89,85,76}, new[]{92,85,86,94,79,89} }),
                new("2465059", "UOS246500059", "Ahmad Abbas Mian", "Abdur Rahim Mian", Gender.Male, 3.94m, new[]{3.96m,3.98m,3.93m,3.89m},
                    new[]{ new[]{86,83,86,87,87,90,86,80}, new[]{91,90,89,83,86,93,95,80,82}, new[]{92,93,82,90,92,84,78}, new[]{92,91,89,90,79,87} }),
                new("2465060", "UOS246500060", "Ilyas Khan", "Ali Dad Khan", Gender.Male, 3.07m, new[]{2.99m,2.74m,3.04m,3.57m},
                    new[]{ new[]{73,69,69,82,68,80,85,73}, new[]{74,59,73,73,68,66,80,60,54}, new[]{68,63,71,76,82,83,78}, new[]{86,74,83,76,78,77} }),
                new("2465061", "UOS246500061", "Asma Bibi", "KifayatUllah", Gender.Female, 3.22m, new[]{3.13m,3.24m,3.06m,3.49m},
                    new[]{ new[]{78,72,78,79,62,80,78,67}, new[]{82,73,76,73,69,74,92,53,61}, new[]{71,60,67,84,84,80,63}, new[]{90,83,78,70,77,80} }),
                new("2465062", "UOS246500062", "Mahpara", "Fayaz Ahmad", Gender.Female, 3.33m, new[]{3.18m,3.23m,3.24m,3.68m},
                    new[]{ new[]{80,67,82,82,66,81,72,79}, new[]{83,68,79,75,72,77,88,68,52}, new[]{73,65,71,87,80,82,68}, new[]{86,78,82,81,81,84} }),
                new("2465063", "UOS246500063", "Muhammad Ayaz", "Umar Zada", Gender.Male, 2.97m, new[]{2.50m,2.72m,3.25m,3.48m},
                    new[]{ new[]{74,53,58,82,61,82,91,86}, new[]{84,55,61,72,74,68,85,89,54}, new[]{74,72,60,82,83,87,82}, new[]{88,73,79,76,79,87} }),
                new("2465064", "UOS246500064", "Alveena Khan", "Muhammad Ali Khan", Gender.Female, 3.58m, new[]{3.39m,3.43m,3.71m,3.81m},
                    new[]{ new[]{84,74,70,82,75,82,85,79}, new[]{83,78,72,74,76,87,81,67,52}, new[]{77,88,75,86,93,86,75}, new[]{91,86,84,82,78,86} }),
                new("2465065", "UOS246500065", "Asma Ahmad", "Ghous Ahmad", Gender.Female, 3.29m, new[]{3.00m,3.37m,3.33m,3.49m},
                    new[]{ new[]{82,68,62,83,69,79,85,78}, new[]{70,73,83,70,76,84,86,62,60}, new[]{77,79,64,79,84,83,77}, new[]{84,78,80,78,73,80} }),
                new("2465066", "UOS246500066", "Syed Awais Ali Shah", "Syed Wali Shah", Gender.Male, 3.12m, new[]{2.88m,2.88m,3.28m,3.48m},
                    new[]{ new[]{71,67,67,80,66,82,81,86}, new[]{74,64,62,68,81,71,82,64,63}, new[]{74,74,68,79,77,85,65}, new[]{86,71,84,75,74,85} }),
                new("2465067", "UOS246500067", "Safeena Naz", "Ghani Ur Rahman", Gender.Female, 3.63m, new[]{3.58m,3.68m,3.73m,3.52m},
                    new[]{ new[]{81,79,74,85,80,89,84,86}, new[]{82,83,90,73,79,81,92,73,68}, new[]{77,85,78,87,88,84,75}, new[]{80,85,78,76,78,78} }),
                new("2465068", "UOS246500068", "Sayed Izhar Ahmad", "Amir Ghazi Jan", Gender.Male, 2.64m, new[]{2.01m,2.17m,3.12m,3.34m},
                    new[]{ new[]{74,52,48,66,62,78,79,51}, new[]{63,51,60,64,71,60,76,67,58}, new[]{77,71,71,77,68,80,37}, new[]{86,71,76,73,75,80} }),
                new("2465069", "UOS246500069", "Hassan Ali", "Mian Sayed Wahab", Gender.Male, 3.31m, new[]{3.13m,3.13m,3.37m,3.64m},
                    new[]{ new[]{79,67,70,82,78,78,86,81}, new[]{84,63,77,76,67,82,87,79,83}, new[]{77,78,73,85,80,72,76}, new[]{85,77,78,86,79,80} }),
                new("2465070", "UOS246500070", "Hizbullah Bacha", "Khaista Bacha", Gender.Male, 3.28m, new[]{3.66m,2.63m,3.43m,3.41m},
                    new[]{ new[]{85,81,76,93,80,82,84,86}, new[]{75,63,69,72,52,73,84,79,85}, new[]{76,79,75,81,90,76,76}, new[]{83,69,81,84,71,80} }),
                new("2465071", "UOS246500071", "Farhan Ali", "Ali Rahman", Gender.Male, 3.22m, new[]{2.89m,3.24m,3.49m,3.27m},
                    new[]{ new[]{73,70,66,80,62,80,82,73}, new[]{80,81,71,70,69,80,83,74,87}, new[]{80,81,71,84,84,77,78}, new[]{85,70,77,80,67,80} }),
                new("2465072", "UOS246500072", "Zarlish Khan", "Muhammad Shoaib", Gender.Female, 3.17m, new[]{3.22m,2.99m,3.26m,3.23m},
                    new[]{ new[]{76,71,73,85,68,83,81,77}, new[]{70,65,74,73,78,63,90,80,54}, new[]{79,65,72,80,83,81,78}, new[]{82,75,72,76,70,67} }),
                new("2465073", "UOS246500073", "Muhammad Bilal", "Muhammad Saeed", Gender.Male, 3.21m, new[]{3.10m,3.36m,3.36m,3.01m},
                    new[]{ new[]{77,64,72,77,72,84,82,84}, new[]{66,81,74,70,85,74,82,68,52}, new[]{79,71,78,78,81,80,74}, new[]{79,67,73,79,67,69} }),
                new("2465074", "UOS246500074", "Ashraf Ali", "Muhammad Miskin", Gender.Male, 3.17m, new[]{3.39m,3.02m,3.21m,3.04m},
                    new[]{ new[]{81,68,76,79,82,85,84,79}, new[]{81,68,77,68,65,77,84,78,50}, new[]{72,76,72,77,82,74,75}, new[]{79,65,71,84,67,75} }),
                new("2465075", "UOS246500075", "Waqar Alam", "Sarfaraz Khan", Gender.Male, 3.12m, new[]{3.28m,3.21m,3.56m},
                    new[]{ new[]{79,64,78,91,72,85,82,80}, new[]{83,76,72,75,67,72,87,78,66}, new[]{74,80,83,78,82,84,73} }),
                new("2465076", "UOS246500076", "Hamza Khan", "Habib Ullah", Gender.Male, 0.00m, new[]{0.00m},
                    new[]{ new[]{33,31,33,32,23,40,24,33} }),
                new("2465077", "UOS246500077", "Sadan Shahab", "Shahab Uddin", Gender.Male, 1.64m, new[]{2.49m,2.78m,0.00m},
                    new[]{ new[]{73,58,63,59,67,78,77,70}, new[]{80,63,68,64,72,71,74,65,58}, new[]{0,0,0,0,0,0,0} }),
                new("2465078", "UOS246500078", "Abbas Khan", "Sher Zada", Gender.Male, 3.14m, new[]{2.99m,2.81m,3.36m,3.44m},
                    new[]{ new[]{78,69,58,83,69,84,82,78}, new[]{78,69,62,70,71,71,73,66,64}, new[]{79,79,77,73,76,81,74}, new[]{85,64,79,85,74,85} }),
                new("2465079", "UOS246500079", "Ibrar Ahmad", "Muhammad Farooq", Gender.Male, 3.12m, new[]{3.04m,2.89m,3.28m,3.31m},
                    new[]{ new[]{77,64,73,83,68,80,81,86}, new[]{69,65,74,68,76,70,78,71,59}, new[]{77,76,69,77,78,82,71}, new[]{78,75,80,78,72,83} }),
                new("2465080", "UOS246500080", "Salman Shah", "Yousaf Khan", Gender.Male, 3.31m, new[]{3.37m,3.24m,3.34m,3.28m},
                    new[]{ new[]{83,73,80,81,69,82,80,87}, new[]{76,72,75,74,75,79,82,80,58}, new[]{71,82,68,80,82,84,76}, new[]{81,70,79,75,77,83} }),
                new("2465081", "UOS246500081", "Imad Ullah", "Shakir Ullah Khan", Gender.Male, 1.30m, new[]{1.71m,2.47m,0.00m},
                    new[]{ new[]{60,50,53,68,57,62,73,79}, new[]{76,62,62,63,71,62,65,68,55}, new[]{0,0,0,0,0,0,0} }),
                new("2465082", "UOS246500082", "Jawad Ahmad", "Ali Rahmat", Gender.Male, 2.97m, new[]{2.67m,2.99m,2.92m,3.34m},
                    new[]{ new[]{77,60,64,79,65,72,80,81}, new[]{73,74,69,74,61,79,81,73,62}, new[]{79,64,56,74,73,82,82}, new[]{91,70,80,75,72,83} }),
                new("2465083", "UOS246500083", "Hakim Ullah", "Akhtar Ali", Gender.Male, 2.89m, new[]{2.96m,2.93m,3.42m},
                    new[]{ new[]{81,68,65,77,70,77,87,80}, new[]{63,74,70,66,72,76,75,71,45}, new[]{74,77,76,77,80,86,76} }),
                new("2465084", "UOS246500084", "Shakir Ullah", "Abdul Wahid", Gender.Male, 3.29m, new[]{3.06m,3.35m,3.29m,3.49m},
                    new[]{ new[]{83,67,72,76,66,80,84,86}, new[]{78,79,70,78,80,73,86,82,54}, new[]{72,78,67,76,86,84,79}, new[]{84,65,85,84,73,86} }),
                new("2465085", "UOS246500085", "Fazal Hayat", "Umar Hayat", Gender.Male, 3.03m, new[]{2.84m,3.01m,2.97m,3.31m},
                    new[]{ new[]{82,61,68,78,64,77,86,81}, new[]{63,71,68,76,86,69,73,79,64}, new[]{68,69,76,72,62,84,75}, new[]{80,69,80,83,72,81} }),
                new("2465086", "UOS246500086", "Khusheeba Begum", "Maidar Shah", Gender.Female, 0.00m, new[]{0.00m},
                    new[]{ new[]{0,17,0,19,0,0,19,0} }),
                new("2465087", "UOS246500087", "Azan Khan", "Muhammad Faraz Khan", Gender.Male, 3.25m, new[]{3.06m,3.01m,3.36m,3.60m},
                    new[]{ new[]{78,68,69,79,81,71,82,80}, new[]{83,66,73,74,65,78,78,73,67}, new[]{76,74,69,75,86,86,72}, new[]{81,77,82,88,79,75} }),
                new("2465088", "UOS246500088", "Muhammad Siraj", "Khan Daryab", Gender.Male, 2.96m, new[]{2.77m,2.70m,2.91m,3.51m},
                    new[]{ new[]{73,64,62,74,70,75,81,79}, new[]{72,74,72,69,50,68,81,81,62}, new[]{70,61,64,73,77,84,77}, new[]{85,74,80,77,79,74} }),
                new("2465089", "UOS246500089", "Waleed Ahmad Mian", "Kahmir Badshah", Gender.Male, 2.89m, new[]{2.48m,2.77m,3.00m,3.38m},
                    new[]{ new[]{83,57,58,72,66,66,76,63}, new[]{76,61,73,67,63,70,89,69,68}, new[]{71,59,65,82,83,81,63}, new[]{84,73,73,74,79,78} }),
                new("2465090", "UOS246500090", "Asad Ullah", "Muhammad Amin", Gender.Male, 3.02m, new[]{2.97m,3.17m,2.49m,3.49m},
                    new[]{ new[]{79,66,70,76,69,78,81,74}, new[]{82,74,72,71,65,78,87,30,83}, new[]{0,74,69,71,86,80,65}, new[]{82,83,75,82,72,69} }),
                new("2465091", "UOS246500091", "Tahseen Khan", "Sultan Khan", Gender.Male, 2.89m, new[]{2.14m,3.12m,3.08m,3.24m},
                    new[]{ new[]{60,57,59,59,62,75,74,81}, new[]{79,71,74,66,79,83,69,56,59}, new[]{73,72,65,71,86,78,76}, new[]{84,57,76,83,76,84} }),
                new("2465092", "UOS246500092", "Maryam Qayum", "Muhammad Qayum", Gender.Female, 3.15m, new[]{3.20m,2.94m,3.22m,3.26m},
                    new[]{ new[]{79,81,70,77,68,78,82,81}, new[]{67,73,75,73,65,71,79,74,51}, new[]{73,74,73,74,79,78,69}, new[]{83,60,83,76,75,84} }),
                new("2465093", "UOS246500093", "Mehek Rahim", "Rahim Ud Din", Gender.Female, 3.12m, new[]{3.12m,3.09m,3.09m,3.17m},
                    new[]{ new[]{83,59,73,76,77,83,84,74}, new[]{69,71,77,70,78,68,84,74,51}, new[]{71,73,69,75,76,80,74}, new[]{81,64,77,75,74,88} }),
                new("2465094", "UOS246500094", "Rahim Ud Din", "Rahim Shah", Gender.Male, 2.56m, new[]{2.23m,2.26m,2.77m,3.03m},
                    new[]{ new[]{65,51,57,71,66,78,74,67}, new[]{63,62,60,67,67,60,64,55,78}, new[]{73,55,66,82,53,84,53}, new[]{82,57,80,75,70,85} }),
                new("2465095", "UOS246500095", "Arsalan Sherin", "Muhammad Sherin", Gender.Male, 3.20m, new[]{3.10m,3.26m,3.10m,3.36m},
                    new[]{ new[]{76,72,75,72,73,72,72,79}, new[]{78,90,77,64,70,71,80,56,71}, new[]{78,67,56,82,89,81,55}, new[]{84,69,79,80,73,73} }),
                new("2465096", "UOS246500096", "Alishba Ahmad", "Rashid Ahmad", Gender.Female, 2.77m, new[]{2.21m,2.81m,2.82m,3.31m},
                    new[]{ new[]{70,51,63,79,62,62,67,51}, new[]{77,71,70,64,63,70,77,61,35}, new[]{63,69,67,78,70,79,67}, new[]{83,64,84,76,72,85} }),
                new("2465097", "UOS246500097", "Essa Khan", "Sher Azim Khan", Gender.Male, 3.00m, new[]{3.04m,2.80m,2.72m,3.51m},
                    new[]{ new[]{74,64,74,89,69,76,78,48}, new[]{84,61,66,69,71,66,83,64,84}, new[]{74,43,75,75,74,80,68}, new[]{84,73,80,82,74,87} }),
                new("2465098", "UOS246500098", "Saleem Ullah", "Mian Liaqat Ali", Gender.Male, 2.61m, new[]{2.13m,2.58m,2.66m,3.12m},
                    new[]{ new[]{71,55,46,64,71,79,84,60}, new[]{68,66,63,69,74,53,78,70,60}, new[]{72,55,64,76,63,75,66}, new[]{82,59,82,83,63,85} }),
                new("2465099", "UOS246500099", "Abdus Salam Khan", "Ahmad Nawab Khan", Gender.Male, 3.47m, new[]{3.42m,3.56m,3.20m,3.74m},
                    new[]{ new[]{83,75,78,83,74,76,87,73}, new[]{79,78,80,77,83,82,84,66,50}, new[]{82,58,76,71,85,81,62}, new[]{88,79,83,83,81,78} }),
                new("2465100", "UOS246500100", "Jawad Khan", "Wiqar Ahmad", Gender.Male, 2.13m, new[]{2.41m,2.84m,1.62m},
                    new[]{ new[]{69,67,60,72,58,68,76,73}, new[]{71,60,66,80,81,72,72,60,43}, new[]{0,49,63,64,61,81,58} }),
                new("2465101", "UOS246500101", "Muhammad Hamza", "Muhammad Kusheed", Gender.Male, 2.85m, new[]{2.77m,2.88m,2.74m,3.03m},
                    new[]{ new[]{72,64,67,71,68,78,80,87}, new[]{71,60,65,74,83,75,77,63,67}, new[]{65,58,67,70,80,83,60}, new[]{79,57,76,80,73,84} }),
                new("2465102", "UOS246500102", "Muhammad Shehzad", "Muhammad Siraj", Gender.Male, 2.89m, new[]{2.49m,2.82m,2.96m,3.32m},
                    new[]{ new[]{70,60,56,73,64,78,80,82}, new[]{64,70,68,69,74,69,76,73,57}, new[]{72,58,74,72,73,82,65}, new[]{81,67,80,81,77,85} }),
                new("2465103", "UOS246500103", "Tanveer Iqbal", "Naveed Iqbal", Gender.Male, 2.90m, new[]{2.49m,2.57m,3.22m,3.36m},
                    new[]{ new[]{72,62,56,75,61,75,80,76}, new[]{74,50,74,75,64,73,75,69,76}, new[]{71,78,72,74,83,77,76}, new[]{85,69,78,82,70,77} }),
                new("2465104", "UOS246500104", "Muhammad Ehtasham Saeed", "Muhammad Saeed", Gender.Male, 3.63m, new[]{3.56m,3.66m,3.60m,3.72m},
                    new[]{ new[]{85,81,80,82,80,73,74,71}, new[]{74,88,81,82,87,74,79,65,59}, new[]{93,86,61,90,85,80,79}, new[]{91,76,88,85,75,72} }),
            };

            var sem5Id = Sem(5).Id;
            var sem5SubIds = await db.Subjects.AsNoTracking()
                .Where(s => s.CourseId == bscs.Id && s.SemesterId == sem5Id && (s.TeacherId != null || db.Timetables.Any(t => t.SubjectId == s.Id)))
                .Select(s => s.Id).ToListAsync();
            foreach (var tr in batch2428)
            {
                await UpsertStudentTranscriptAsync(tr, session2428, 5, new DateOnly(2024, 9, 1), subs2428, exams2428);
                var st24 = await db.Students.AsNoTracking().FirstOrDefaultAsync(s => s.RegistrationNo == tr.RegNo);
                if (st24 != null)
                {
                    var enrolled24 = (await db.Enrollments.Where(e => e.StudentId == st24.Id).Select(e => e.SubjectId).ToListAsync()).ToHashSet();
                    foreach (var s5SubId in sem5SubIds)
                    {
                        if (enrolled24.Add(s5SubId))
                        {
                            db.Enrollments.Add(new Enrollment
                            {
                                StudentId = st24.Id,
                                SubjectId = s5SubId,
                                AcademicSessionId = session2428.Id
                            });
                        }
                    }
                    await db.SaveChangesAsync();
                }
            }
        }

        // Seed all 50 BSCS Students of Session 2025-29 (Semesters I to II completed; Semester 3 ongoing in Fall 2026)
        var sem3Id = Sem(3).Id;
        if (!await db.Students.AnyAsync(s => s.RegistrationNo == "UOS256500100" && s.SemesterId == sem3Id))
        {
            var batch2529 = new StudentTranscript[]
            {
                new("2565051", "UOS256500051", "Saqib Ali Mian", "Nasir Ullah Mian", Gender.Male, 3.61m, new[]{3.40m,3.82m},
                    new[]{ new[]{86,83,80,69,74,75,91}, new[]{83,91,86,90,93,78,66} }),
                new("2565052", "UOS256500052", "Adeeb Jehangir", "Jehangir", Gender.Male, 3.70m, new[]{3.55m,3.85m},
                    new[]{ new[]{85,86,84,66,80,78}, new[]{82,91,95,92,91,81} }),
                new("2565053", "UOS256500053", "Ayub Khan", "Fazal Wahid", Gender.Male, 3.79m, new[]{3.57m,4.00m},
                    new[]{ new[]{88,88,90,71,83,70}, new[]{88,97,96,93,92,89} }),
                new("2565054", "UOS256500054", "Inam Ullah", "Muhammad Faras Khan", Gender.Male, 3.40m, new[]{3.01m,3.79m},
                    new[]{ new[]{81,79,79,66,68,67,90}, new[]{85,95,87,87,89,73,65} }),
                new("2565055", "UOS256500055", "Jawad Alam", "Naik Amal", Gender.Male, 3.24m, new[]{2.75m,3.72m},
                    new[]{ new[]{82,75,67,63,66,65,89}, new[]{84,93,81,91,87,75,85} }),
                new("2565056", "UOS256500056", "Ziaullah", "Noor Rahman", Gender.Male, 2.89m, new[]{2.65m,3.12m},
                    new[]{ new[]{83,69,74,63,55,64}, new[]{72,79,65,83,74,72} }),
                new("2565057", "UOS256500057", "Mian Wahaj Ali", "Mian Mehmood Ali", Gender.Male, 3.51m, new[]{3.52m,3.51m},
                    new[]{ new[]{86,83,79,74,76,79,96}, new[]{88,83,67,92,89,75,74} }),
                new("2565058", "UOS256500058", "Murad Ali Swati", "Ajab Khan", Gender.Male, 3.57m, new[]{3.38m,3.77m},
                    new[]{ new[]{84,77,82,72,71,80,91}, new[]{79,88,82,92,90,82,76} }),
                new("2565059", "UOS256500059", "Shaukat Ali", "Ibni Amin", Gender.Male, 3.79m, new[]{3.61m,3.96m},
                    new[]{ new[]{86,82,83,72,73,86,90}, new[]{88,88,84,87,91,84,75} }),
                new("2565060", "UOS256500060", "Shakirullah", "Abdul Raziq", Gender.Male, 3.55m, new[]{3.31m,3.79m},
                    new[]{ new[]{86,73,80,71,70,82,86}, new[]{81,91,86,90,91,79,75} }),
                new("2565061", "UOS256500061", "Muhammad Rayyan", "Sher Shah", Gender.Male, 2.98m, new[]{2.34m,3.62m},
                    new[]{ new[]{77,54,72,63,61,66,86}, new[]{81,88,82,91,86,71,80} }),
                new("2565062", "UOS256500062", "Guleena Zaib", "Syed Amir Zaib", Gender.Female, 3.08m, new[]{2.64m,3.51m},
                    new[]{ new[]{81,64,72,59,66,70,91}, new[]{83,74,80,88,83,73,86} }),
                new("2565063", "UOS256500063", "Muzammil Nawaz Khan", "Rab Nawaz", Gender.Male, 3.05m, new[]{2.55m,3.55m},
                    new[]{ new[]{79,67,62,64,68,67,88}, new[]{81,81,80,86,80,75,78} }),
                new("2565064", "UOS256500064", "Marwa Syed", "Said Ali Shah", Gender.Female, 2.99m, new[]{2.35m,3.64m},
                    new[]{ new[]{79,65,65,59,62,61,88}, new[]{80,86,81,84,86,75,77} }),
                new("2565065", "UOS256500065", "Habiba Nawaz", "Muhammad Nawaz Khan", Gender.Female, 3.10m, new[]{2.49m,3.71m},
                    new[]{ new[]{79,64,60,64,70,65,95}, new[]{86,83,84,82,86,75,87} }),
                new("2565066", "UOS256500066", "Ghufran Mir", "Mir Muhammad", Gender.Male, 2.69m, new[]{2.42m,2.96m},
                    new[]{ new[]{74,65,67,57,65,68}, new[]{58,76,80,81,77,68} }),
                new("2565067", "UOS256500067", "Farooq Ahmad", "Muhammad Fayaz", Gender.Male, 2.87m, new[]{2.55m,3.20m},
                    new[]{ new[]{84,69,61,63,63,63,97}, new[]{81,89,60,75,86,72,93} }),
                new("2565068", "UOS256500068", "Izaz Ullah Mian", "Muhammad Anwar Mian", Gender.Male, 3.12m, new[]{2.92m,3.32m},
                    new[]{ new[]{85,69,74,70,70,64,96}, new[]{79,88,65,76,87,76,82} }),
                new("2565069", "UOS256500069", "Sayed Shafi Ud Din", "Mizajud Din", Gender.Male, 2.95m, new[]{2.49m,3.41m},
                    new[]{ new[]{82,69,67,62,73,53,85}, new[]{77,91,77,73,85,75,91} }),
                new("2565070", "UOS256500070", "Abdullah Khan", "Muhammad Shoaib", Gender.Male, 2.70m, new[]{1.99m,3.41m},
                    new[]{ new[]{31,56,70,61,68,67,91}, new[]{80,84,76,89,84,67,94} }),
                new("2565071", "UOS256500071", "Asma Bibi", "Karim Khan", Gender.Female, 1.98m, new[]{1.00m,2.95m},
                    new[]{ new[]{64,62,46,47,57,49,83}, new[]{79,77,61,87,68,63,84} }),
                new("2565072", "UOS256500072", "Muskan Karam", "Bakht Karam", Gender.Female, 3.23m, new[]{2.99m,3.47m},
                    new[]{ new[]{84,74,71,73,64,66,93}, new[]{87,91,67,77,91,79,91} }),
                new("2565073", "UOS256500073", "Syed Muhammad", "Dost Muhammad", Gender.Male, 0.00m, new[]{0.00m},
                    new[]{ new[]{0,0,0,0,0,0} }),
                new("2565074", "UOS256500074", "Awais Ahmed Khan", "Ali Sher Khan", Gender.Male, 3.29m, new[]{3.04m,3.54m},
                    new[]{ new[]{82,81,76,68,66,65,95}, new[]{81,92,71,86,83,74,89} }),
                new("2565075", "UOS256500075", "Omayya Bibi", "Muftah Uddin", Gender.Female, 3.14m, new[]{2.55m,3.72m},
                    new[]{ new[]{82,78,54,66,62,61,90}, new[]{85,82,84,90,82,75,85} }),
                new("2565076", "UOS256500076", "Jawarya Anwar", "Anwar Ul Haq", Gender.Female, 3.13m, new[]{2.57m,3.68m},
                    new[]{ new[]{81,73,65,61,57,65,87}, new[]{85,90,79,91,86,73,83} }),
                new("2565077", "UOS256500077", "Humaira Nawab", "Muhammad Nawab", Gender.Female, 3.47m, new[]{3.05m,3.88m},
                    new[]{ new[]{79,77,76,67,74,69,80}, new[]{84,89,82,88,86,83,86} }),
                new("2565078", "UOS256500078", "Irfan Ali", "Fazal Muhammad", Gender.Male, 3.44m, new[]{3.04m,3.84m},
                    new[]{ new[]{79,80,81,62,72,66,81}, new[]{84,91,88,92,87,79,82} }),
                new("2565079", "UOS256500079", "Yasina Ahmed", "Ahmad Jan", Gender.Female, 3.23m, new[]{2.72m,3.73m},
                    new[]{ new[]{78,66,71,63,71,69,83}, new[]{85,84,82,83,86,76,77} }),
                new("2565080", "UOS256500080", "Islam Uddin", "Mian Alim Jan", Gender.Male, 3.33m, new[]{3.01m,3.64m},
                    new[]{ new[]{83,71,73,64,70,77,93}, new[]{80,88,82,85,84,73,85} }),
                new("2565081", "UOS256500081", "Salman Khan", "Amir Akbar Khan", Gender.Male, 3.40m, new[]{3.17m,3.62m},
                    new[]{ new[]{85,80,74,63,71,74,90}, new[]{83,88,81,79,89,77,79} }),
                new("2565082", "UOS256500082", "Ayaz Khan", "Khog Bacha", Gender.Male, 3.18m, new[]{2.88m,3.48m},
                    new[]{ new[]{80,73,72,68,67,68,92}, new[]{83,86,78,87,81,66,77} }),
                new("2565083", "UOS256500083", "Shahid Khan", "Muhammad Rahim Gul", Gender.Male, 3.16m, new[]{2.94m,3.39m},
                    new[]{ new[]{83,74,73,62,73,66,85}, new[]{81,90,72,86,78,68,81} }),
                new("2565084", "UOS256500084", "Irshad Hussain", "Chand Mian", Gender.Male, 3.45m, new[]{3.18m,3.73m},
                    new[]{ new[]{86,78,77,63,81,70,93}, new[]{78,89,85,89,87,76,80} }),
                new("2565085", "UOS256500085", "Asghar Khan", "Zafar Khan", Gender.Male, 3.24m, new[]{2.89m,3.59m},
                    new[]{ new[]{84,72,76,65,66,65,0}, new[]{79,87,72,88,79,81,19} }),
                new("2565086", "UOS256500086", "Wajiha Sajjad", "Sajjad Ali", Gender.Female, 3.12m, new[]{2.65m,3.59m},
                    new[]{ new[]{83,65,73,66,62,62,90}, new[]{84,89,77,79,90,76,80} }),
                new("2565087", "UOS256500087", "Junaid Khan", "Rahmat Ali", Gender.Male, 3.00m, new[]{2.57m,3.44m},
                    new[]{ new[]{84,66,70,71,63,54,90}, new[]{85,95,74,81,93,67,80} }),
                new("2565088", "UOS256500088", "Arfa Rahman", "Bakht Rahman", Gender.Female, 3.17m, new[]{2.83m,3.51m},
                    new[]{ new[]{82,79,77,61,68,59}, new[]{74,85,72,82,89,80} }),
                new("2565089", "UOS256500089", "Wahid Ullah", "Toti Jan", Gender.Male, 0.95m, new[]{1.90m,0.00m},
                    new[]{ new[]{74,67,63,57,48,53}, new[]{0,0,0,0,17,0} }),
                new("2565090", "UOS256500090", "Abubakar Khan", "Akbar Ali", Gender.Male, 2.90m, new[]{2.40m,3.40m},
                    new[]{ new[]{80,64,68,62,70,54,83}, new[]{79,91,80,79,82,70,86} }),
                new("2565091", "UOS256500091", "Nida Sahil", "Muhammad Amin", Gender.Female, 3.19m, new[]{2.79m,3.59m},
                    new[]{ new[]{80,69,65,69,69,72,85}, new[]{86,92,72,94,86,72,85} }),
                new("2565092", "UOS256500092", "Samreena Nawaz", "Muhammad Nawaz Khan", Gender.Female, 3.48m, new[]{3.31m,3.65m},
                    new[]{ new[]{86,75,82,71,72,75,85}, new[]{86,92,84,87,81,69,91} }),
                new("2565093", "UOS256500093", "Akif-ul-Haq", "Fazal Mabood", Gender.Male, 2.52m, new[]{1.66m,3.37m},
                    new[]{ new[]{64,51,65,51,53,60,88}, new[]{76,89,78,87,74,66,91} }),
                new("2565094", "UOS256500094", "Waqar Ahmad", "Akbar Ali", Gender.Male, 2.79m, new[]{2.36m,3.22m},
                    new[]{ new[]{70,57,75,62,54,71,87}, new[]{74,89,81,74,73,65,92} }),
                new("2565095", "UOS256500095", "Nawab Khan Mian", "Nadar Khan Mian", Gender.Male, 0.00m, new[]{0.00m},
                    new[]{ new[]{0,0,0,0,0,0} }),
                new("2565096", "UOS256500096", "Naveed Muhammad", "Muhammad Zada Mian", Gender.Male, 2.61m, new[]{1.83m,3.38m},
                    new[]{ new[]{78,55,67,51,47,67,90}, new[]{75,92,80,83,65,71,80} }),
                new("2565097", "UOS256500097", "Hina Hussain", "Rashid Hussain", Gender.Female, 3.77m, new[]{3.62m,3.93m},
                    new[]{ new[]{88,92,90,71,81,75,72}, new[]{90,90,81,94,89,87,84} }),
                new("2565098", "UOS256500098", "Waqar Muhammad", "Akbar Muhammad", Gender.Male, 3.36m, new[]{2.93m,3.79m},
                    new[]{ new[]{85,79,69,68,69,63,72}, new[]{80,92,89,93,88,80,90} }),
                new("2565099", "UOS256500099", "Rafi Ullah Khan", "Adil Shah", Gender.Male, 2.92m, new[]{2.28m,3.56m},
                    new[]{ new[]{74,60,72,56,61,61,81}, new[]{80,92,84,91,84,68,83} }),
                new("2565100", "UOS256500100", "Bilal Khan", "Sadiq Akbar", Gender.Male, 2.38m, new[]{2.08m,2.68m},
                    new[]{ new[]{66,64,58,58,61,59,83}, new[]{80,92,36,74,70,62,81} }),
            };

            var sem3SubIds = await db.Subjects
                .Where(s => s.CourseId == bscs.Id && s.SemesterId == sem3Id && s.TeacherId != null)
                .Select(s => s.Id).ToListAsync();
            foreach (var tr in batch2529)
            {
                await UpsertStudentTranscriptAsync(tr, session2529, 3, new DateOnly(2025, 9, 1), subs2529, exams2529);
                var st25 = await db.Students.AsNoTracking().FirstOrDefaultAsync(s => s.RegistrationNo == tr.RegNo);
                if (st25 != null)
                {
                    var enrolled25 = (await db.Enrollments.Where(e => e.StudentId == st25.Id).Select(e => e.SubjectId).ToListAsync()).ToHashSet();
                    foreach (var s3SubId in sem3SubIds)
                    {
                        if (enrolled25.Add(s3SubId))
                        {
                            db.Enrollments.Add(new Enrollment
                            {
                                StudentId = st25.Id,
                                SubjectId = s3SubId,
                                AcademicSessionId = session2529.Id
                            });
                        }
                    }
                    await db.SaveChangesAsync();
                }
            }
        }
    }
}
