using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Data;

public static class ChemistryTranscriptSeeder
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

    public static async Task SeedSession2327Async(AppDbContext db, UserManager<ApplicationUser> userMgr)
    {
        var session2327 = await db.AcademicSessions.FirstOrDefaultAsync(s => s.Name == "2023-2027");
        if (session2327 == null) return;

        var chemDept = await db.Departments.FirstOrDefaultAsync(d => d.Code == "CHEM" || d.Name == "Chemistry");
        if (chemDept == null)
        {
            chemDept = new Department
            {
                Name = "Chemistry",
                Code = "CHEM",
                Description = "Department of Chemistry",
                IsActive = true,
                IsAdmissionOpen = true
            };
            db.Departments.Add(chemDept);
            await db.SaveChangesAsync();
        }

        var bschem = await db.Courses.FirstOrDefaultAsync(c => c.Code == "BSCHEM" || (c.DepartmentId == chemDept.Id && c.Name == "BS Chemistry"));
        if (bschem == null)
        {
            bschem = new Course
            {
                Name = "BS Chemistry",
                Code = "BSCHEM",
                DepartmentId = chemDept.Id,
                DurationYears = 4,
                DegreeLevel = "BS",
                TotalSemesters = 8,
                TotalCreditHours = 134,
                IsActive = true,
                IsAdmissionOpen = true,
                Description = "Four-year BS degree program in Chemistry."
            };
            db.Courses.Add(bschem);
            await db.SaveChangesAsync();
        }

        // Fast idempotency check: if all 52 transcripts + 312 semester results already exist cleanly
        // AND progressive semester CGPA has already been computed, skip
        var existingCount = await db.Students.AsNoTracking()
            .CountAsync(s => s.DepartmentId == chemDept.Id && s.CourseId == bschem.Id && s.AcademicSessionId == session2327.Id);
        if (existingCount >= 52)
        {
            var chemExamCount = await db.Examinations.AsNoTracking()
                .CountAsync(e => e.CourseId == bschem.Id && e.AcademicSessionId == session2327.Id);
            if (chemExamCount >= 6)
            {
                var chemResultCount = await db.Results.AsNoTracking()
                    .CountAsync(r => r.Student!.DepartmentId == chemDept.Id && r.Student.CourseId == bschem.Id);
                if (chemResultCount >= 52 * 6)
                {
                    // Ensure Semester-I CGPA isn't still locked to final Semester-VI CGPA from earlier seed
                    var needsProgressiveCgpaRepair = await db.Results.AsNoTracking()
                        .AnyAsync(r => r.Student!.RollNo == "2365001"
                            && r.Examination!.CourseId == bschem.Id
                            && r.Examination.Semester!.Number == 1
                            && r.Cgpa != r.Gpa);
                    if (!needsProgressiveCgpaRepair) return;
                }
            }
        }

        var semesters = await db.Semesters.OrderBy(s => s.Number).ToListAsync();
        Semester Sem(int n) => semesters.First(s => s.Number == n);
        var sem7 = Sem(7);

        var sectionA = await db.Sections.FirstOrDefaultAsync(s => s.DepartmentId == chemDept.Id)
                       ?? new Section { Name = "Section A", DepartmentId = chemDept.Id, SemesterId = Sem(5).Id, Capacity = 60 };
        if (sectionA.Id == 0)
        {
            db.Sections.Add(sectionA);
            await db.SaveChangesAsync();
        }

        // 1. Ensure all 32 BS Chemistry Subjects across Semesters I to VI (Total Credit Hours = 104)
        var subjectSpecs = new (int Sem, string Code, string Name, int Cr)[]
        {
            // Semester I (Fall) - 19 Cr.Hrs
            (1, "CHM-111", "Inorganic Chemistry", 4),
            (1, "CHM-112", "English-I (Functional)", 3),
            (1, "CHM-113", "Introduction to Biotechnology", 3),
            (1, "CHM-114", "Basic Geology for Chemists", 3),
            (1, "CHM-115", "Mathematics-I", 3),
            (1, "CHM-116", "Computer Applications", 3),

            // Semester II (Spring) - 18 Cr.Hrs
            (2, "CHM-121", "Organic Chemistry", 4),
            (2, "CHM-122", "English-II (Communication and Presentation Skills)", 3),
            (2, "CHM-123", "Islamic Studies", 2),
            (2, "CHM-124", "Geomorphology", 3),
            (2, "CHM-125", "Mathematics-II", 3),
            (2, "CHM-126", "Statistics", 3),

            // Semester III (Fall) - 18 Cr.Hrs
            (3, "CHM-231", "Physical Chemistry", 4),
            (3, "CHM-232", "Environmental Chemistry", 3),
            (3, "CHM-233", "English-III (Technical Writing and Presentation Skills)", 3),
            (3, "CHM-234", "Pakistan Studies", 2),
            (3, "CHM-235", "Cell Biology, Genetics and Evolution", 3),
            (3, "CHM-236", "Fundamental Microbiology", 3),

            // Semester IV (Spring) - 17 Cr.Hrs
            (4, "CHM-241", "Analytical Chemistry", 3),
            (4, "CHM-242", "Applied Chemistry", 2),
            (4, "CHM-243", "Biochemistry", 3),
            (4, "CHM-244", "English-IV (Advanced Academic Reading and Writing)", 3),
            (4, "CHM-245", "Introduction to Medical Microbiology", 3),
            (4, "CHM-246", "Advanced Academic Applications of Computer", 3),

            // Semester V (Fall) - 16 Cr.Hrs
            (5, "CHM-351", "Inorganic Chemistry-I", 4),
            (5, "CHM-352", "Organic Chemistry-I", 4),
            (5, "CHM-353", "Physical Chemistry-I", 4),
            (5, "CHM-354", "Analytical Chemistry-I", 4),

            // Semester VI (Spring) - 16 Cr.Hrs
            (6, "CHM-361", "Inorganic Chemistry-II", 4),
            (6, "CHM-362", "Organic Chemistry-II", 4),
            (6, "CHM-363", "Physical Chemistry-II", 4),
            (6, "CHM-364", "Analytical Chemistry-II", 4),
        };

        var existingSubs = await db.Subjects.Where(x => x.Code.StartsWith("CHM-") || x.CourseId == bschem.Id).ToListAsync();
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
                    CourseId = bschem.Id,
                    SemesterId = Sem(sp.Sem).Id,
                    TeacherId = null
                };
                db.Subjects.Add(sub);
                existingSubs.Add(sub);
            }
            semSubjects[sp.Sem].Add(sub);
        }
        await db.SaveChangesAsync();

        // 2. Ensure 6 Semester Examinations for BS Chemistry Session 2023-2027
        var examNames = new (int Sem, string Name, DateOnly Date)[]
        {
            (1, "BSCHEM Semester-I Fall (Session 2023-27)", new DateOnly(2024, 1, 15)),
            (2, "BSCHEM Semester-II Spring (Session 2023-27)", new DateOnly(2024, 6, 15)),
            (3, "BSCHEM Semester-III Fall (Session 2023-27)", new DateOnly(2025, 1, 15)),
            (4, "BSCHEM Semester-IV Spring (Session 2023-27)", new DateOnly(2025, 6, 15)),
            (5, "BSCHEM Semester-V Fall (Session 2023-27)", new DateOnly(2026, 1, 15)),
            (6, "BSCHEM Semester-VI Spring (Session 2023-27)", new DateOnly(2026, 8, 25)),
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
                    DepartmentId = chemDept.Id,
                    CourseId = bschem.Id,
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

        // 3. All 52 BS Chemistry Students from the GDC Madyan Swat Transcript PDF (Session 2023-27)
        var transcripts = new StudentTranscript[]
        {
            new("2365001", "UOS236500001", "Komal Zeb", "Amir Zeb Khan", Gender.Female, 3.86m, new[]{4.00m,3.58m,3.88m,3.86m,3.83m,4.00m},
                new[]{ new[]{85,85,89,85,87,90}, new[]{75,87,77,82,77,87}, new[]{89,89,87,79,87,82}, new[]{74,89,86,85,91,92}, new[]{91,77,85,90}, new[]{90,87,85,85} }),
            new("2365002", "UOS236500002", "Malak Saad", "Khaista Rahman", Gender.Male, 3.56m, new[]{3.51m,3.31m,3.72m,3.75m,3.45m,3.63m},
                new[]{ new[]{85,74,75,80,72,88}, new[]{72,85,68,75,80,78}, new[]{87,90,73,85,87,74}, new[]{85,87,86,74,85,78}, new[]{89,70,72,92}, new[]{87,80,72,85} }),
            new("2365003", "UOS236500003", "Kawsar Bibi", "Jan Parveez", Gender.Female, 3.01m, new[]{3.02m,2.98m,2.49m,3.26m,3.20m,3.15m},
                new[]{ new[]{69,68,85,73,66,76}, new[]{85,66,66,74,70,65}, new[]{84,57,60,67,79,50}, new[]{60,85,76,75,85,77}, new[]{87,76,64,73}, new[]{86,79,73,61} }),
            new("2365004", "UOS236500004", "Sheema Bibi", "Farman Ali", Gender.Female, 3.24m, new[]{3.21m,2.86m,3.21m,3.44m,3.13m,3.63m},
                new[]{ new[]{72,80,86,64,65,85}, new[]{75,61,66,66,85,68}, new[]{84,76,67,73,85,62}, new[]{72,85,81,75,80,80}, new[]{87,77,60,74}, new[]{85,88,86,66} }),
            new("2365005", "UOS236500005", "Kashif Ahmad", "Muhammad Siraj", Gender.Male, 3.01m, new[]{2.91m,2.79m,3.29m,2.91m,3.00m,3.20m},
                new[]{ new[]{61,69,66,66,84,85}, new[]{64,61,70,72,72,81}, new[]{82,76,80,71,84,62}, new[]{62,87,82,63,77,63}, new[]{91,65,56,85}, new[]{85,72,78,64} }),
            new("2365006", "UOS236500006", "Suneeda Mehreen", "Ajeeb Ullah Mian", Gender.Female, 3.98m, new[]{4.00m,3.86m,4.00m,4.00m,4.00m,4.00m},
                new[]{ new[]{97,89,85,90,97,91}, new[]{96,80,80,88,90,95}, new[]{90,94,90,90,95,92}, new[]{96,92,97,92,94,94}, new[]{94,87,95,97}, new[]{93,96,95,88} }),
            new("2365007", "UOS236500007", "Gul Khuban", "Jamshid Khan", Gender.Female, 1.00m, new[]{2.91m,2.68m,0.00m,0.00m,0.00m,0.00m},
                new[]{ new[]{73,76,64,68,60,86}, new[]{60,63,76,62,73,81}, new[]{0,0,0,0,0,0}, new[]{0,0,0,0,0,0}, new[]{0,0,0,0}, new[]{0,0,0,0} }),
            new("2365008", "UOS236500008", "Sanaullah", "Wali-Ur-Rahman", Gender.Male, 2.76m, new[]{2.68m,2.72m,3.06m,2.54m,2.70m,2.85m},
                new[]{ new[]{75,66,62,60,65,81}, new[]{62,60,82,60,77,81}, new[]{84,79,61,79,74,62}, new[]{50,85,69,60,85,60}, new[]{87,74,52,64}, new[]{87,65,72,60} }),
            new("2365009", "UOS236500009", "Ujala Biland", "Bakht Biland", Gender.Female, 3.81m, new[]{3.81m,3.78m,3.89m,3.93m,3.45m,4.00m},
                new[]{ new[]{89,85,77,80,92,90}, new[]{76,86,79,87,85,90}, new[]{89,87,82,80,90,86}, new[]{87,88,92,81,91,92}, new[]{91,68,75,87}, new[]{89,90,91,88} }),
            new("2365010", "UOS236500010", "Said Mian", "Mian Said Jamal", Gender.Male, 0.89m, new[]{2.56m,2.45m,0.00m,0.00m,0.00m,0.00m},
                new[]{ new[]{64,66,60,60,66,85}, new[]{62,60,70,65,73,64}, new[]{0,8,23,14,6,14}, new[]{0,0,0,0,0,0}, new[]{0,0,0,0}, new[]{0,0,0,0} }),
            new("2365011", "UOS236500011", "Kainat Sarwar", "Muhammad Sarwar Khan", Gender.Female, 0.62m, new[]{1.77m,1.69m,0.00m,0.00m,0.00m,0.00m},
                new[]{ new[]{55,61,44,52,68,76}, new[]{44,54,68,51,74,69}, new[]{0,9,20,11,12,9}, new[]{0,0,0,0,0,0}, new[]{0,0,0,0}, new[]{0,0,0,0} }),
            new("2365012", "UOS236500012", "Shahid Ali", "Muhammad Rahman", Gender.Male, 3.98m, new[]{3.97m,3.92m,4.00m,4.00m,4.00m,4.00m},
                new[]{ new[]{85,86,83,87,91,96}, new[]{86,90,77,87,90,93}, new[]{89,92,87,89,94,89}, new[]{94,91,95,90,92,94}, new[]{93,86,95,96}, new[]{85,93,92,85} }),
            new("2365013", "UOS236500013", "Nazish Bibi", "Shafiullah", Gender.Female, 3.04m, new[]{3.15m,3.06m,3.08m,3.14m,2.60m,3.18m},
                new[]{ new[]{88,72,66,70,63,88}, new[]{69,70,80,73,75,76}, new[]{84,68,64,69,80,72}, new[]{60,85,74,64,85,80}, new[]{87,64,72,50}, new[]{85,75,70,69} }),
            new("2365014", "UOS236500014", "Muhammad Nawaz", "Sher Nawaz Khan", Gender.Male, 2.58m, new[]{2.75m,1.88m,2.68m,2.89m,2.53m,2.78m},
                new[]{ new[]{69,65,66,74,57,86}, new[]{54,64,64,50,62,62}, new[]{79,67,61,57,67,76}, new[]{62,85,73,72,69,69}, new[]{86,61,60,60}, new[]{85,67,67,61} }),
            new("2365015", "UOS236500015", "Muhammad Yaseer", "Wahid Zaman", Gender.Male, 3.90m, new[]{3.79m,3.80m,4.00m,4.00m,3.83m,4.00m},
                new[]{ new[]{94,87,75,80,97,92}, new[]{85,80,79,82,86,87}, new[]{89,90,89,89,94,90}, new[]{86,89,88,85,94,90}, new[]{92,77,90,88}, new[]{87,91,88,93} }),
            new("2365016", "UOS236500016", "Seerat Khan", "Manawar Khan", Gender.Female, 2.52m, new[]{2.11m,2.52m,2.72m,2.02m,2.73m,3.10m},
                new[]{ new[]{60,51,50,68,60,85}, new[]{60,62,73,57,73,78}, new[]{83,80,60,60,67,59}, new[]{50,85,64,32,69,69}, new[]{87,70,60,61}, new[]{85,72,76,61} }),
            new("2365017", "UOS236500017", "Wajahat Bibi", "Khairul Hadi", Gender.Female, 2.83m, new[]{3.35m,2.69m,2.93m,2.76m,2.43m,2.75m},
                new[]{ new[]{76,74,80,67,81,85}, new[]{60,62,66,71,75,80}, new[]{83,71,60,80,81,57}, new[]{60,86,68,67,73,70}, new[]{87,55,57,66}, new[]{85,70,61,61} }),
            new("2365018", "UOS236500018", "Moheed Mian", "Zakir Hussain Mian", Gender.Male, 2.64m, new[]{2.90m,2.49m,2.79m,3.05m,1.80m,2.73m},
                new[]{ new[]{75,81,62,63,69,77}, new[]{85,60,61,57,70,57}, new[]{80,70,68,66,65,68}, new[]{60,86,81,74,72,70}, new[]{89,30,52,60}, new[]{85,65,67,60} }),
            new("2365019", "UOS236500019", "Syed Arif Ullah", "Syed Karim", Gender.Male, 3.27m, new[]{3.37m,3.11m,3.78m,3.36m,2.75m,3.18m},
                new[]{ new[]{85,80,68,70,73,85}, new[]{76,75,80,69,72,72}, new[]{87,86,85,74,93,75}, new[]{72,85,82,77,89,65}, new[]{87,77,56,61}, new[]{85,74,66,72} }),
            new("2365020", "UOS236500020", "Laiba Bibi", "Bacha Khan", Gender.Female, 2.89m, new[]{2.44m,2.66m,2.91m,3.24m,3.18m,3.03m},
                new[]{ new[]{60,57,84,56,59,82}, new[]{68,60,69,65,70,80}, new[]{81,64,66,71,68,74}, new[]{60,85,76,74,85,75}, new[]{88,76,65,72}, new[]{85,72,72,61} }),
            new("2365021", "UOS236500021", "Nazir Wahab", "Bakht Karim", Gender.Male, 2.46m, new[]{2.19m,2.76m,2.87m,2.36m,2.00m,2.58m},
                new[]{ new[]{55,76,53,65,57,75}, new[]{80,62,79,55,74,69}, new[]{81,76,60,63,76,63}, new[]{50,85,69,74,67,53}, new[]{86,60,50,50}, new[]{85,62,60,61} }),
            new("2365022", "UOS236500022", "Idrees Khan", "Said Bashar Khan", Gender.Male, 3.03m, new[]{3.29m,2.74m,3.39m,3.10m,2.70m,2.90m},
                new[]{ new[]{82,72,66,64,92,87}, new[]{61,63,68,73,75,76}, new[]{82,75,67,76,87,80}, new[]{62,86,83,63,85,68}, new[]{87,64,60,65}, new[]{85,77,63,60} }),
            new("2365023", "UOS236500023", "Zehna Habib", "Habibul Karam", Gender.Female, 3.49m, new[]{3.49m,3.13m,3.19m,3.72m,3.48m,4.00m},
                new[]{ new[]{85,85,72,76,75,76}, new[]{61,66,79,84,77,85}, new[]{82,75,75,80,75,63}, new[]{85,85,81,76,85,80}, new[]{90,77,75,79}, new[]{85,85,87,85} }),
            new("2365024", "UOS236500024", "Wasim Khan", "Mohammad Bashir", Gender.Male, 2.77m, new[]{2.63m,3.03m,3.10m,2.69m,2.58m,2.55m},
                new[]{ new[]{63,71,66,65,58,85}, new[]{76,64,72,74,75,72}, new[]{81,72,62,77,78,72}, new[]{52,85,77,69,78,60}, new[]{87,64,53,68}, new[]{85,61,60,61} }),
            new("2365025", "UOS236500025", "Gul Samad", "Sanobar", Gender.Male, 2.33m, new[]{2.47m,2.36m,2.34m,2.22m,2.10m,2.50m},
                new[]{ new[]{60,65,81,61,59,72}, new[]{85,42,65,61,70,63}, new[]{76,65,60,63,66,52}, new[]{50,85,64,60,72,55}, new[]{87,60,54,50}, new[]{86,60,60,60} }),
            new("2365026", "UOS236500026", "Sohni Naeem", "Muhammad Naeem", Gender.Female, 3.16m, new[]{3.68m,2.95m,3.18m,3.12m,2.93m,3.03m},
                new[]{ new[]{85,86,79,68,94,88}, new[]{62,66,78,81,78,72}, new[]{83,79,74,68,80,62}, new[]{60,86,85,64,80,73}, new[]{89,73,63,63}, new[]{90,80,64,62} }),
            new("2365027", "UOS236500027", "Muhammad Tahir", "Zahir Muhammad", Gender.Male, 3.19m, new[]{3.23m,2.62m,3.18m,3.42m,3.28m,3.48m},
                new[]{ new[]{79,77,61,82,78,79}, new[]{50,62,81,74,72,81}, new[]{78,79,63,74,81,73}, new[]{60,85,88,75,86,80}, new[]{90,72,70,76}, new[]{86,81,74,73} }),
            new("2365028", "UOS236500028", "Zia Ullah", "Shamsher Khan", Gender.Male, 3.39m, new[]{3.17m,3.29m,2.92m,3.74m,3.45m,3.88m},
                new[]{ new[]{72,71,64,72,85,83}, new[]{86,62,72,76,80,78}, new[]{80,77,61,67,78,65}, new[]{89,88,85,77,85,74}, new[]{92,72,70,85}, new[]{88,90,80,93} }),
            new("2365029", "UOS236500029", "Spogmai Qayum", "Abdul Qayum", Gender.Female, 3.46m, new[]{3.49m,3.31m,3.33m,3.54m,3.08m,4.00m},
                new[]{ new[]{85,77,72,67,85,86}, new[]{78,60,74,74,85,85}, new[]{82,85,68,73,78,72}, new[]{73,85,85,68,85,82}, new[]{88,70,61,78}, new[]{86,85,85,87} }),
            new("2365030", "UOS236500030", "Najm Uddin", "Habibur Rahman", Gender.Male, 0.00m, new[]{0.00m,0.00m,0.00m,0.00m,0.00m,0.00m},
                new[]{ new[]{0,0,0,0,0,0}, new[]{0,0,0,0,0,0}, new[]{0,0,0,0,0,0}, new[]{0,0,0,0,0,0}, new[]{0,0,0,0}, new[]{0,0,0,0} }),
            new("2365031", "UOS236500031", "Fazeelat Karim", "Abdul Karim", Gender.Female, 0.91m, new[]{2.87m,2.24m,0.00m,0.00m,0.00m,0.00m},
                new[]{ new[]{75,70,61,68,75,75}, new[]{52,55,75,61,77,70}, new[]{0,12,17,13,19,13}, new[]{0,0,0,0,0,0}, new[]{0,0,0,0}, new[]{0,0,0,0} }),
            new("2365032", "UOS236500032", "Jalwa Hussian", "Afzal Hussain", Gender.Female, 2.95m, new[]{2.44m,3.03m,2.67m,2.87m,2.93m,3.93m},
                new[]{ new[]{67,62,52,60,78,76}, new[]{85,67,75,63,75,69}, new[]{80,76,50,62,76,63}, new[]{50,85,80,60,85,73}, new[]{88,80,62,60}, new[]{86,82,85,86} }),
            new("2365033", "UOS236500033", "Fazal Umar", "Hazrat Umar", Gender.Male, 2.79m, new[]{2.46m,2.82m,2.82m,3.05m,2.70m,2.90m},
                new[]{ new[]{69,56,64,60,60,88}, new[]{82,65,76,60,75,62}, new[]{77,64,66,69,76,66}, new[]{52,86,75,62,85,85}, new[]{87,72,54,65}, new[]{85,68,72,60} }),
            new("2365034", "UOS236500034", "Samiullah Khan", "Akbar Hussain", Gender.Male, 2.81m, new[]{2.82m,2.77m,3.01m,2.54m,2.50m,3.25m},
                new[]{ new[]{73,73,56,70,62,85}, new[]{87,50,72,68,74,67}, new[]{80,73,60,72,84,65}, new[]{50,88,70,52,80,75}, new[]{87,70,50,62}, new[]{86,77,72,69} }),
            new("2365035", "UOS236500035", "Rasheed Ullah", "Ajab Khan", Gender.Male, 0.52m, new[]{1.44m,1.46m,0.00m,0.00m,0.00m,0.00m},
                new[]{ new[]{48,50,50,60,59,75}, new[]{48,42,70,51,70,72}, new[]{0,9,8,0,3,4}, new[]{0,0,0,0,0,0}, new[]{0,0,0,0}, new[]{0,0,0,0} }),
            new("2365036", "UOS236500036", "Hussain Ali", "Ali Muhammad", Gender.Male, 2.73m, new[]{3.16m,2.62m,2.43m,2.91m,2.58m,2.65m},
                new[]{ new[]{76,73,72,73,65,90}, new[]{60,54,73,76,74,73}, new[]{81,70,53,62,70,54}, new[]{64,85,69,66,74,72}, new[]{87,51,62,72}, new[]{85,65,62,60} }),
            new("2365037", "UOS236500037", "Saad Khan", "Usman Ali", Gender.Male, 0.90m, new[]{1.70m,1.41m,1.35m,0.70m,0.00m,0.00m},
                new[]{ new[]{54,60,51,55,51,74}, new[]{53,40,52,66,64,50}, new[]{71,6,55,51,60,39}, new[]{32,87,43,23,44,53}, new[]{0,0,0,0}, new[]{0,0,0,0} }),
            new("2365038", "UOS236500038", "Sayed Abubakar", "Riaz Ahmad", Gender.Male, 2.33m, new[]{2.70m,2.01m,2.01m,2.18m,2.38m,2.70m},
                new[]{ new[]{69,67,61,65,66,85}, new[]{53,72,63,53,72,55}, new[]{80,60,53,67,52,52}, new[]{50,85,62,60,60,67}, new[]{86,56,55,64}, new[]{85,70,60,60} }),
            new("2365039", "UOS236500039", "Bashir Ahmad", "Mumtaz Ahmad", Gender.Male, 3.11m, new[]{3.08m,2.81m,3.29m,3.26m,3.15m,3.05m},
                new[]{ new[]{72,85,62,70,67,85}, new[]{51,80,77,73,72,81}, new[]{80,84,70,77,78,70}, new[]{72,86,78,80,80,65}, new[]{88,72,63,77}, new[]{85,77,67,65} }),
            new("2365040", "UOS236500040", "Humma Bibi", "Yousaf Khan", Gender.Female, 2.41m, new[]{2.06m,2.76m,2.17m,2.15m,2.48m,2.93m},
                new[]{ new[]{60,55,57,62,59,73}, new[]{85,63,65,63,70,62}, new[]{78,56,51,55,69,61}, new[]{53,85,69,44,74,63}, new[]{88,53,60,68}, new[]{85,67,74,60} }),
            new("2365041", "UOS236500041", "Samreen Bibi", "Yousaf Khan", Gender.Female, 2.98m, new[]{2.72m,2.93m,2.87m,2.94m,3.23m,3.28m},
                new[]{ new[]{72,72,68,65,61,73}, new[]{85,72,66,60,75,65}, new[]{81,81,56,72,80,57}, new[]{62,85,77,60,78,73}, new[]{88,69,72,75}, new[]{85,72,80,68} }),
            new("2365042", "UOS236500042", "Sunbal Rahim", "Muhammad Rahim", Gender.Female, 2.70m, new[]{2.32m,2.67m,2.68m,2.64m,2.78m,3.20m},
                new[]{ new[]{68,64,67,54,58,73}, new[]{80,61,62,61,75,67}, new[]{82,61,55,82,75,59}, new[]{60,85,74,60,72,61}, new[]{87,64,61,68}, new[]{85,77,79,61} }),
            new("2365043", "UOS236500043", "Mehreen", "Abdar Khan", Gender.Female, 2.92m, new[]{3.22m,2.55m,2.74m,2.94m,2.78m,3.30m},
                new[]{ new[]{72,73,85,66,70,85}, new[]{65,55,76,57,72,82}, new[]{83,72,50,64,80,63}, new[]{72,87,79,55,72,73}, new[]{89,62,66,64}, new[]{87,85,75,60} }),
            new("2365044", "UOS236500044", "Muhammad Numan", "Raham Karam", Gender.Male, 3.11m, new[]{3.65m,2.87m,3.19m,2.98m,2.93m,3.00m},
                new[]{ new[]{89,82,69,78,93,85}, new[]{65,67,75,72,75,74}, new[]{82,83,60,77,77,71}, new[]{72,85,77,65,73,65}, new[]{88,61,64,74}, new[]{85,67,72,67} }),
            new("2365045", "UOS236500045", "Amjad Ali", "Dunya Akbar", Gender.Male, 2.43m, new[]{2.58m,2.33m,2.28m,2.04m,2.65m,2.75m},
                new[]{ new[]{73,66,60,60,57,85}, new[]{85,51,68,51,73,56}, new[]{77,54,57,56,71,62}, new[]{50,85,66,53,60,61}, new[]{86,68,60,60}, new[]{85,61,65,66} }),
            new("2365046", "UOS236500046", "Aziz-Ul-Hassan Mian", "Umar Hassan", Gender.Male, 2.54m, new[]{2.52m,2.88m,2.03m,2.48m,2.35m,3.03m},
                new[]{ new[]{66,61,82,61,52,80}, new[]{75,74,63,66,83,60}, new[]{80,50,50,60,60,62}, new[]{72,85,59,62,67,58}, new[]{86,60,54,60}, new[]{85,73,72,60} }),
            new("2365047", "UOS236500047", "Pir Muhammad", "Asaf Khan", Gender.Male, 3.14m, new[]{2.63m,2.69m,3.09m,3.31m,3.45m,3.83m},
                new[]{ new[]{60,78,64,65,58,90}, new[]{70,63,76,62,75,66}, new[]{78,77,62,72,76,74}, new[]{72,85,76,77,75,76}, new[]{89,72,70,86}, new[]{85,85,76,85} }),
            new("2365048", "UOS236500048", "Sajid Ali", "Muhammad Jamil", Gender.Male, 2.42m, new[]{2.35m,2.01m,2.53m,2.15m,2.63m,2.93m},
                new[]{ new[]{60,70,60,60,62,75}, new[]{60,60,61,54,66,61}, new[]{83,61,60,58,70,60}, new[]{50,85,59,52,62,75}, new[]{86,61,60,64}, new[]{85,74,66,60} }),
            new("2365049", "UOS236500049", "Azlan Khan", "Fazal Rabi", Gender.Male, 0.63m, new[]{2.22m,1.32m,0.00m,0.00m,0.00m,0.00m},
                new[]{ new[]{60,63,67,60,60,68}, new[]{56,50,70,53,33,56}, new[]{0,0,0,0,0,0}, new[]{0,0,0,0,0,0}, new[]{0,0,0,0}, new[]{0,0,0,0} }),
            new("2365050", "UOS236500050", "Muhammad Siraj", "Muhammad Zada", Gender.Male, 2.62m, new[]{2.52m,2.24m,2.74m,2.52m,2.78m,2.98m},
                new[]{ new[]{60,64,82,60,58,78}, new[]{78,50,60,51,75,63}, new[]{79,73,60,64,74,60}, new[]{60,85,60,61,73,64}, new[]{87,60,64,69}, new[]{85,70,68,67} }),
            new("2265025", "UOS226500025", "Tabassum Ali (SR)", "Usman Ali Mian", Gender.Female, 2.25m, new[]{1.68m,1.89m,1.99m,2.61m,2.73m,2.78m},
                new[]{ new[]{51,62,77,52,50,55}, new[]{50,62,57,53,63,73}, new[]{77,56,60,56,56,53}, new[]{60,85,80,51,75,63}, new[]{89,67,64,60}, new[]{85,64,68,61} }),
            new("2265038", "UOS226500038", "Bushra Nawab", "Nawab Zada Khan", Gender.Female, 2.30m, new[]{1.59m,1.83m,2.43m,2.73m,2.40m,2.98m},
                new[]{ new[]{52,61,50,52,67,57}, new[]{54,70,54,50,60,65}, new[]{80,60,60,60,68,60}, new[]{60,85,80,50,79,71}, new[]{87,65,50,62}, new[]{85,66,79,60} }),
        };

        var chemExamIds = semExams.Values.Select(e => e.Id).ToHashSet();
        var chemSubIds = semSubjects.Values.SelectMany(list => list).Select(s => s.Id).ToHashSet();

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
                    DepartmentId = chemDept.Id,
                    CourseId = bschem.Id,
                    SemesterId = sem7.Id,
                    SectionId = sectionA.Id,
                    AcademicSessionId = session2327.Id,
                    AdmissionDate = new DateOnly(2023, 9, 1),
                    Status = PersonStatus.Active,
                    IsLegacyStudent = true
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
                st.DepartmentId = chemDept.Id;
                st.CourseId = bschem.Id;
                st.SemesterId = sem7.Id;
                st.SectionId ??= sectionA.Id;
                st.AcademicSessionId = session2327.Id;
                st.IsLegacyStudent = true;
                await db.SaveChangesAsync();
            }

            var existingMarks = await db.Marks.Where(m => m.StudentId == st.Id && (chemSubIds.Contains(m.SubjectId) || chemExamIds.Contains(m.ExaminationId))).ToListAsync();
            var existingResults = await db.Results.Where(r => r.StudentId == st.Id && chemExamIds.Contains(r.ExaminationId)).ToListAsync();
            if (existingMarks.Count > 0) db.Marks.RemoveRange(existingMarks);
            if (existingResults.Count > 0) db.Results.RemoveRange(existingResults);
            await db.SaveChangesAsync();

            var existingEnrollSubIds = (await db.Enrollments.Where(e => e.StudentId == st.Id).Select(e => e.SubjectId).ToListAsync()).ToHashSet();

            decimal cumQualityPoints = 0m;
            int cumCredits = 0;

            for (int s = 1; s <= 6; s++)
            {
                var subs = semSubjects[s];
                var exam = semExams[s];
                var mArr = tr.Marks[s - 1];
                decimal totalMarks = subs.Count * 100m;
                decimal obtainedMarks = 0;
                int semCredits = subs.Sum(x => Math.Max(1, x.CreditHours));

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
                cumQualityPoints += semGpa * semCredits;
                cumCredits += semCredits;
                var semCgpa = s == 6
                    ? tr.Cgpa
                    : (cumCredits > 0 ? Math.Round(cumQualityPoints / cumCredits, 2) : 0m);
                db.Results.Add(new Result
                {
                    ExaminationId = exam.Id,
                    StudentId = st.Id,
                    TotalMarks = totalMarks,
                    ObtainedMarks = obtainedMarks,
                    Percentage = pct,
                    Gpa = semGpa,
                    Cgpa = semCgpa,
                    Grade = pct < 50 ? "F" : GradeHelper.Grade(pct),
                    IsPass = semGpa > 0 && pct >= 50,
                    IsPublished = true
                });
            }
            await db.SaveChangesAsync();
        }
    }
}
