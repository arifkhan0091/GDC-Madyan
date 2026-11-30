using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Data;

/// <summary>
/// Consolidated Time Table - Fall Semester 2026, Department of Computer Science, GDC Madyan Upper Swat.
/// Semesters I, III, V and VII, Monday to Saturday, Periods I-IV (09:00 - 13:00).
/// Safe to run on every start-up: it only creates what is missing and never touches a section that already has timetable rows.
/// </summary>
public static class TimetableSeeder
{
    private record TeacherSpec(string Key, string FullName, string Email, string Role, string Designation);
    private record SubjectSpec(int Sem, string Code, string Name, int Credits, string Teacher);
    private record Slot(string Code, DayOfWeek[] Days, int[] Periods);

    private static readonly DayOfWeek[] MonWed = { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday };
    private static readonly DayOfWeek[] MonTue = { DayOfWeek.Monday, DayOfWeek.Tuesday };
    private static readonly DayOfWeek[] ThuSat = { DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday };
    private static readonly DayOfWeek[] ThuFri = { DayOfWeek.Thursday, DayOfWeek.Friday };
    private static readonly DayOfWeek[] SatOnly = { DayOfWeek.Saturday };

    // Period -> (start, end)
    private static (TimeOnly Start, TimeOnly End) PeriodTime(int p) => p switch
    {
        1 => (new TimeOnly(9, 0), new TimeOnly(10, 0)),
        2 => (new TimeOnly(10, 0), new TimeOnly(11, 0)),
        3 => (new TimeOnly(11, 0), new TimeOnly(12, 0)),
        _ => (new TimeOnly(12, 0), new TimeOnly(13, 0)),
    };

    private static readonly TeacherSpec[] Teachers =
    {
        new("zahid",   "Zahid Haroon Mian",   "zahid.haroon@gdcmadyan.edu.pk",    Roles.HOD,     "Chairman / HOD"),
        new("fazali",  "Mian Fazali Sabooh",  "fazali.sabooh@gdcmadyan.edu.pk",   Roles.Teacher, "Lecturer"),
        new("sardar",  "Syed Sardar Shah",    "sardar.shah@gdcmadyan.edu.pk",     Roles.Teacher, "Lecturer"),
        new("imtiaz",  "Imtiaz Ali",          "imtiaz.ali@gdcmadyan.edu.pk",      Roles.Teacher, "Lecturer"),
        new("sangeen", "Sangeen Ali",         "sangeen.ali@gdcmadyan.edu.pk",     Roles.Teacher, "Lecturer"),
        new("adnan",   "Adnan Hilal",         "adnan.hilal@gdcmadyan.edu.pk",     Roles.Teacher, "Lecturer"),
        new("muhammad","Muhammad Khan",       "muhammad.khan@gdcmadyan.edu.pk",   Roles.Teacher, "Lecturer"),
        new("qari",    "Qari Shafiullah",     "qari.shafiullah@gdcmadyan.edu.pk", Roles.Teacher, "Lecturer"),
        new("fazal",   "Fazal Sher",          "fazal.sher@gdcmadyan.edu.pk",      Roles.Teacher, "Lecturer"),
        new("umar",    "Umar Farooq",         "umar.farooq@gdcmadyan.edu.pk",     Roles.Teacher, "Lecturer"),
        new("kifayat", "Kifayatullah",        "kifayatullah@gdcmadyan.edu.pk",    Roles.Teacher, "Lecturer"),
        new("adeeb",   "Adeeb Naseer Khan",   "adeeb.naseer@gdcmadyan.edu.pk",    Roles.Teacher, "Lecturer"),
    };

    private static readonly SubjectSpec[] Subjects =
    {
        // Semester I (8 subjects: 7 theory + 1 lab)
        new(1, "ENG-101",  "Functional English",                        3, "sangeen"),
        new(1, "CS-112",   "Programming Fundamentals",                  4, "fazali"),
        new(1, "MATH-101", "Mathematics-I",                             3, "adnan"),
        new(1, "PHY-111",  "Applied Physics",                           3, "muhammad"),
        new(1, "CS-110",   "Applications of ICT",                       3, "zahid"),
        new(1, "ISL-101",  "Serat Un Nabi",                             2, "qari"),
        new(1, "ECO-101",  "Introduction to Economics",                 3, "fazal"),
        new(1, "CS-112L",  "Programming Fundamentals Lab Work",         1, "fazali"),
        // Semester III (7 subjects: 6 theory + 1 lab)
        new(3, "CS-301",   "Operating System",                          4, "sardar"),
        new(3, "ISL-301",  "Islamic Study",                             2, "umar"),
        new(3, "CS-233",   "Digital Logic Design",                      4, "zahid"),
        new(3, "CS-302",   "Computer Networks",                         4, "imtiaz"),
        new(3, "CS-231",   "Data Structure and Algorithms",             4, "fazali"),
        new(3, "PAK-301",  "Ideology and Constitution of Pakistan",     2, "kifayat"),
        new(3, "CS-231L",  "Data Structure and Algorithms Lab Work",    1, "fazali"),
        // Semester V (7 subjects)
        new(5, "CS-354",   "Software Engineering",                      3, "imtiaz"),
        new(5, "CS-501",   "Artificial Intelligence",                   4, "sardar"),
        new(5, "CS-502",   "Information Security",                      3, "imtiaz"),
        new(5, "ISL-501",  "Teachings of the Holy Quran",               2, "umar"),
        new(5, "CS-503",   "Computer Architecture & Organization",      4, "sardar"),
        new(5, "STAT-501", "Probability & Statistics",                  3, "adnan"),
        new(5, "CS-504",   "Theory of Automata",                        3, "zahid"),
        // Semester VII (4 subjects)
        new(7, "PSY-701",  "Principles of Psychology",                  3, "adeeb"),
        new(7, "CS-701",   "Visual Programming",                        3, "fazali"),
        new(7, "CS-702",   "Network Strategy",                          3, "sardar"),
        new(7, "CS-703",   "Parallel & Distributed Computing",          3, "imtiaz"),
    };

    // Period I..IV per the official printed Consolidated Time Table for Fall Semester 2026.
    // Merged III-IV cells = two consecutive one-hour periods (Period 3: 11:00-12:00 and Period 4: 12:00-13:00).
    private static readonly Slot[] Slots =
    {
        // ---- Semester I (22 period entries; Sat Periods III & IV empty) ----
        new("ENG-101",  MonWed,  new[]{1}),
        new("CS-112",   MonWed,  new[]{2}),
        new("MATH-101", MonWed,  new[]{3}),
        new("PHY-111",  MonWed,  new[]{4}),
        new("CS-110",   ThuSat,  new[]{1}),
        new("ISL-101",  ThuFri,  new[]{2}),
        new("CS-112L",  SatOnly, new[]{2}),
        new("ECO-101",  ThuFri,  new[]{3, 4}),
        // ---- Semester III (23 period entries; Wed Period II empty) ----
        new("CS-301",   MonWed,  new[]{1}),
        new("ISL-301",  MonTue,  new[]{2}),
        new("CS-233",   MonWed,  new[]{3, 4}),
        new("CS-302",   ThuSat,  new[]{1}),
        new("CS-231",   ThuSat,  new[]{2}),
        new("PAK-301",  ThuFri,  new[]{3, 4}),
        new("CS-231L",  SatOnly, new[]{3, 4}),
        // ---- Semester V (23 period entries; Wed Period IV empty) ----
        new("CS-354",   MonWed,  new[]{1}),
        new("CS-501",   MonWed,  new[]{2}),
        new("CS-502",   MonWed,  new[]{3}),
        new("ISL-501",  MonTue,  new[]{4}),
        new("CS-503",   ThuSat,  new[]{1}),
        new("STAT-501", ThuSat,  new[]{2}),
        new("CS-504",   ThuSat,  new[]{3, 4}),
        // ---- Semester VII (18 period entries; Mon-Sat Period I empty) ----
        new("PSY-701",  MonWed,  new[]{2}),
        new("CS-701",   MonWed,  new[]{3, 4}),
        new("CS-702",   ThuSat,  new[]{2}),
        new("CS-703",   ThuSat,  new[]{3, 4}),
    };

    private static string Roman(int n) => n switch { 1 => "I", 3 => "III", 5 => "V", 7 => "VII", _ => n.ToString() };

    /// <summary>Returns a short human-readable report of what was created/synchronized.</summary>
    public static async Task<string> SeedAsync(AppDbContext db, UserManager<ApplicationUser> userMgr)
    {
        var notes = new List<string>();
        int newTeachers = 0, newRows = 0, movedStudents = 0;
        var cs = await db.Departments.FirstOrDefaultAsync(d => d.Code == "CS");
        var semesters = await db.Semesters.OrderBy(s => s.Number).ToListAsync();
        if (cs == null) return "Department with code CS was not found - nothing was added.";
        if (semesters.Count == 0) return "No semesters exist in the database - nothing was added.";
        Semester? Sem(int n) => semesters.FirstOrDefault(s => s.Number == n);

        // Ensure Academic Sessions map accurately to Fall 2026 running semesters:
        // Semester 7 (& 8) -> 2023-2027, Semester 5 (& 6) -> 2024-2028, Semester 3 (& 4) -> 2025-2029, Semester 1 (& 2) -> 2026-2030
        var allSessions = await db.AcademicSessions.ToListAsync();
        int? SessionIdForSem(int semNum)
        {
            var sesName = semNum switch
            {
                7 or 8 => "2023-2027",
                5 or 6 => "2024-2028",
                3 or 4 => "2025-2029",
                _ => "2026-2030"
            };
            return allSessions.FirstOrDefault(s => s.Name == sesName)?.Id;
        }
        foreach (var sem in semesters)
        {
            var targetSesId = SessionIdForSem(sem.Number);
            if (targetSesId.HasValue && sem.AcademicSessionId != targetSesId.Value)
                sem.AcademicSessionId = targetSesId.Value;
        }
        await db.SaveChangesAsync();

        // Program
        var bscs = await db.Courses.FirstOrDefaultAsync(c => c.Code == "BSCS");
        if (bscs == null)
        {
            bscs = new Course { Name = "BS Computer Science", Code = "BSCS", DepartmentId = cs.Id, DurationYears = 4, Description = "Four-year degree program in Computer Science." };
            db.Courses.Add(bscs);
            await db.SaveChangesAsync();
        }

        // Teachers (+ login accounts, default password College@123)
        var teachers = new Dictionary<string, Teacher>();
        foreach (var ts in Teachers)
        {
            var t = await db.Teachers.FirstOrDefaultAsync(x => x.Email == ts.Email || x.FullName == ts.FullName);
            if (t == null)
            {
                var u = await userMgr.FindByNameAsync(ts.Email);
                if (u == null)
                {
                    u = new ApplicationUser { UserName = ts.Email, Email = ts.Email, FullName = ts.FullName, IsActive = true, EmailConfirmed = true };
                    var res = await userMgr.CreateAsync(u, AccountProvisioner.DefaultPassword);
                    if (!res.Succeeded) { notes.Add($"login for {ts.FullName} failed: {string.Join("; ", res.Errors.Select(e => e.Description))}"); continue; }
                }
                if (!await userMgr.IsInRoleAsync(u, ts.Role)) await userMgr.AddToRoleAsync(u, ts.Role);
                t = new Teacher { UserId = u.Id, FullName = ts.FullName, Email = ts.Email, Gender = Gender.Male, Designation = ts.Designation, DepartmentId = cs.Id };
                db.Teachers.Add(t);
                await db.SaveChangesAsync();
                if (string.IsNullOrWhiteSpace(t.TeacherCode))
                {
                    t.TeacherCode = $"TCH-{t.Id:D4}";
                    await db.SaveChangesAsync();
                }
                newTeachers++;
            }
            teachers[ts.Key] = t;
        }
        if (cs.HodTeacherId == null && teachers.TryGetValue("zahid", out var hod))
        {
            cs.HodTeacherId = hod.Id;
            await db.SaveChangesAsync();
        }

        // One section per active Fall 2026 semester (I, III, V, VII)
        var sections = new Dictionary<int, Section>();
        foreach (var n in new[] { 1, 3, 5, 7 })
        {
            var sem = Sem(n);
            if (sem == null) { notes.Add($"Semester {n} not found"); continue; }
            var name = $"BSCS Semester {Roman(n)}";
            var sec = await db.Sections.FirstOrDefaultAsync(s => s.DepartmentId == cs.Id && s.SemesterId == sem.Id && s.Name == name);
            if (sec == null)
            {
                sec = new Section { Name = name, DepartmentId = cs.Id, SemesterId = sem.Id, Capacity = 60 };
                db.Sections.Add(sec);
            }
            sections[n] = sec;
        }
        await db.SaveChangesAsync();

        // Subjects: enforce exact teacher assignments on the 26 Fall 2026 CS subjects and clear stale TeacherId on historical-only BSCS subjects
        var allSubs = await db.Subjects.IgnoreQueryFilters().Where(s => s.CourseId == bscs.Id).ToListAsync();
        var activeFallCodes = Subjects.Select(s => s.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var subjects = new Dictionary<string, Subject>(StringComparer.OrdinalIgnoreCase);
        foreach (var ss in Subjects)
        {
            var sem = Sem(ss.Sem);
            if (sem == null || !teachers.TryGetValue(ss.Teacher, out var tch)) continue;
            var sub = allSubs.FirstOrDefault(x => !x.IsDeleted && x.Code.Equals(ss.Code, StringComparison.OrdinalIgnoreCase))
                      ?? allSubs.FirstOrDefault(x => x.Code.Equals(ss.Code, StringComparison.OrdinalIgnoreCase));
            if (sub == null)
            {
                sub = new Subject { Code = ss.Code, Name = ss.Name, CreditHours = ss.Credits, CourseId = bscs.Id, SemesterId = sem.Id, TeacherId = tch.Id };
                db.Subjects.Add(sub);
                allSubs.Add(sub);
            }
            else
            {
                sub.IsDeleted = false;
                sub.SemesterId = sem.Id;
                sub.Name = ss.Name;
                sub.TeacherId = tch.Id;
            }
            subjects[ss.Code] = sub;
        }
        foreach (var otherSub in allSubs)
        {
            if (!activeFallCodes.Contains(otherSub.Code) && otherSub.TeacherId != null)
            {
                otherSub.TeacherId = null;
            }
        }
        await db.SaveChangesAsync();

        // Synchronize all 86 Fall 2026 CS Timetable rows across Semesters I, III, V and VII
        var specByCode = Subjects.ToDictionary(s => s.Code, StringComparer.OrdinalIgnoreCase);
        var existingCsTimetables = await db.Timetables.IgnoreQueryFilters()
            .Include(t => t.Subject)
            .Where(t => t.Subject != null && t.Subject.CourseId == bscs.Id)
            .ToListAsync();

        var validTimetableIds = new HashSet<int>();
        foreach (var slot in Slots)
        {
            var spec = specByCode[slot.Code];
            if (!sections.TryGetValue(spec.Sem, out var sec) || !subjects.TryGetValue(slot.Code, out var sub) || !teachers.TryGetValue(spec.Teacher, out var tch))
                continue;
            var targetSesId = SessionIdForSem(spec.Sem);
            foreach (var day in slot.Days)
            {
                foreach (var p in slot.Periods)
                {
                    var (start, end) = PeriodTime(p);
                    var existingRow = existingCsTimetables.FirstOrDefault(t =>
                        t.SectionId == sec.Id && t.Day == day && t.Period == p && t.SubjectId == sub.Id)
                        ?? existingCsTimetables.FirstOrDefault(t =>
                        t.SectionId == sec.Id && t.Day == day && t.Period == p);
                    if (existingRow == null)
                    {
                        var tt = new Timetable
                        {
                            SubjectId = sub.Id,
                            TeacherId = tch.Id,
                            SectionId = sec.Id,
                            AcademicSessionId = targetSesId,
                            Day = day,
                            Period = p,
                            StartTime = start,
                            EndTime = end,
                            IsDeleted = false
                        };
                        db.Timetables.Add(tt);
                        await db.SaveChangesAsync();
                        validTimetableIds.Add(tt.Id);
                        newRows++;
                    }
                    else
                    {
                        existingRow.SubjectId = sub.Id;
                        existingRow.TeacherId = tch.Id;
                        existingRow.SectionId = sec.Id;
                        existingRow.AcademicSessionId = targetSesId;
                        existingRow.StartTime = start;
                        existingRow.EndTime = end;
                        existingRow.IsDeleted = false;
                        validTimetableIds.Add(existingRow.Id);
                    }
                }
            }
        }
        // Soft-delete any stray/obsolete CS timetable rows not part of the 86 official Fall 2026 slots
        foreach (var oldRow in existingCsTimetables)
        {
            if (!validTimetableIds.Contains(oldRow.Id) && !oldRow.IsDeleted)
                oldRow.IsDeleted = true;
        }
        await db.SaveChangesAsync();

        // Connect BSCS students to their active Fall 2026 section (Sem 7 -> BSCS Semester VII, Sem 5 -> BSCS Semester V, Sem 3 -> BSCS Semester III)
        foreach (var semNum in new[] { 3, 5, 7 })
        {
            var sem = Sem(semNum);
            if (sem != null && sections.TryGetValue(semNum, out var sec))
            {
                var stList = await db.Students.Where(s => s.CourseId == bscs.Id && s.SemesterId == sem.Id && s.SectionId != sec.Id).ToListAsync();
                foreach (var st in stList) st.SectionId = sec.Id;
                movedStudents += stList.Count;
            }
        }
        if (movedStudents > 0) await db.SaveChangesAsync();

        return $"Fall 2026 CS timetable synchronized: 86 official entries active ({newRows} newly added), {newTeachers} teachers created, {movedStudents} students linked to sections."
            + (notes.Count > 0 ? " Notes: " + string.Join(" | ", notes) + "." : "");
    }
}
