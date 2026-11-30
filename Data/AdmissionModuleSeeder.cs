using CollegeMS.Models;
using CollegeMS.Services;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Data;

public static class AdmissionModuleSeeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        var ids = new AdmissionIdHelper(db);

        // 1. Seed Admission Settings if missing
        var settingKeys = await db.WebsiteSettings.IgnoreQueryFilters()
            .Select(s => s.Key)
            .ToHashSetAsync(StringComparer.OrdinalIgnoreCase);

        void EnsureSetting(string grp, string key, string val)
        {
            if (!settingKeys.Contains(key))
            {
                db.WebsiteSettings.Add(new WebsiteSetting { Group = grp, Key = key, Value = val });
                settingKeys.Add(key);
            }
        }

        EnsureSetting("Admissions", "AdmissionEmailNotificationsEnabled", "true");
        EnsureSetting("Admissions", "AdmissionWhatsAppNotificationsEnabled", "true");
        EnsureSetting("Admissions", "AdmissionAutoPublishMeritLists", "false");
        EnsureSetting("Admissions", "AdmissionDefaultTotalSeats", "30");
        EnsureSetting("Admissions", "AdmissionApplicationFeeAmount", "500");
        await db.SaveChangesAsync();

        // 2. Ensure core BS Departments exist without altering any existing Department IDs
        var depts = await db.Departments.ToListAsync();
        async Task<Department> EnsureDeptAsync(string name, string code, string desc)
        {
            var found = depts.FirstOrDefault(d =>
                string.Equals(d.Code, code, StringComparison.OrdinalIgnoreCase)
                || string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase));
            if (found != null) return found;

            var d = new Department { Name = name, Code = code, Description = desc, IsActive = true };
            db.Departments.Add(d);
            await db.SaveChangesAsync();
            depts.Add(d);
            return d;
        }

        var csDept = await EnsureDeptAsync("Computer Science", "CS", "Programming, databases, software engineering and networks.");
        var microDept = await EnsureDeptAsync("Microbiology", "MICRO", "Microbial genetics, immunology, medical & environmental microbiology.");
        var chemDept = await EnsureDeptAsync("Chemistry", "CHEM", "Organic, inorganic, analytical and physical chemistry.");
        var engDept = await EnsureDeptAsync("English", "ENG", "English language, literature, linguistics and communication.");
        var zooDept = await EnsureDeptAsync("Zoology", "ZOO", "Animal biology, physiology, ecology and biodiversity.");
        var urduDept = await EnsureDeptAsync("Urdu", "URDU", "Urdu language, classical & modern literature and poetry.");

        // 3. Ensure initial 6 core BS programs exist in DB (never hardcoding in app logic)
        var courses = await db.Courses.ToListAsync();
        async Task<Course> EnsureProgramAsync(string name, string code, int deptId, int order, string elig, string reqs)
        {
            var existing = courses.FirstOrDefault(c =>
                string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase)
                || string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                existing = new Course
                {
                    Name = name,
                    Code = code,
                    DepartmentId = deptId,
                    DurationYears = 4,
                    DegreeLevel = "BS",
                    TotalSemesters = 8,
                    TotalCreditHours = 134,
                    EligibilityCriteria = elig,
                    AdmissionRequirements = reqs,
                    IsAdmissionOpen = true,
                    IsArchived = false,
                    IsActive = true,
                    ShowOnHomepage = true,
                    HomepageOrder = order,
                    Description = $"4-Year Undergraduate Degree Program in {name.Replace("BS ", "")}."
                };
                db.Courses.Add(existing);
                await db.SaveChangesAsync();
                courses.Add(existing);
                return existing;
            }

            bool dirty = false;
            if (string.IsNullOrWhiteSpace(existing.DegreeLevel))
            {
                existing.DegreeLevel = existing.DurationYears <= 2 ? "HSSC / Intermediate" : "BS";
                dirty = true;
            }
            if (existing.TotalSemesters <= 0)
            {
                existing.TotalSemesters = existing.DurationYears * 2;
                dirty = true;
            }
            if (existing.TotalCreditHours <= 0)
            {
                existing.TotalCreditHours = existing.DurationYears == 4 ? 134 : 0;
                dirty = true;
            }
            if (string.IsNullOrWhiteSpace(existing.EligibilityCriteria))
            {
                existing.EligibilityCriteria = elig;
                dirty = true;
            }
            if (string.IsNullOrWhiteSpace(existing.AdmissionRequirements))
            {
                existing.AdmissionRequirements = reqs;
                dirty = true;
            }
            if (dirty) await db.SaveChangesAsync();
            return existing;
        }

        await EnsureProgramAsync("BS Computer Science", "BSCS", csDept.Id, 1,
            "HSSC (Pre-Engineering / ICS / Pre-Medical with Math / General Science) with minimum 45% marks.",
            "CNIC / Form-B, Matric & Intermediate DMCs, Domicile, Passport Photographs.");
        await EnsureProgramAsync("BS Microbiology", "BSMIC", microDept.Id, 2,
            "HSSC (Pre-Medical) with minimum 45% marks.",
            "CNIC / Form-B, Matric & F.Sc Pre-Medical DMCs, Domicile, Character Certificate.");
        await EnsureProgramAsync("BS Chemistry", "BSCHEM", chemDept.Id, 3,
            "HSSC (Pre-Medical / Pre-Engineering) with Chemistry and minimum 45% marks.",
            "CNIC / Form-B, Matric & F.Sc DMCs, Domicile, Character Certificate.");
        await EnsureProgramAsync("BS English", "BSENG", engDept.Id, 4,
            "HSSC / FA / F.Sc or equivalent with minimum 45% marks.",
            "CNIC / Form-B, Matric & Intermediate DMCs, Domicile.");
        await EnsureProgramAsync("BS Zoology", "BSZOO", zooDept.Id, 5,
            "HSSC (Pre-Medical) with Biology and minimum 45% marks.",
            "CNIC / Form-B, Matric & F.Sc Pre-Medical DMCs, Domicile.");
        await EnsureProgramAsync("BS Urdu", "BSURD", urduDept.Id, 6,
            "HSSC / FA / F.Sc or equivalent with minimum 45% marks.",
            "CNIC / Form-B, Matric & Intermediate DMCs, Domicile.");

        // One-time initialization of IsAdmissionOpen = true for all active pre-existing courses (respecting Admin toggles afterward)
        bool initializedOpenFlags = await db.WebsiteSettings.IgnoreQueryFilters().AnyAsync(s => s.Key == "AdmissionProgramsInitialized");
        if (!initializedOpenFlags)
        {
            foreach (var c in courses.Where(x => x.IsActive && !x.IsArchived))
                c.IsAdmissionOpen = true;
            db.WebsiteSettings.Add(new WebsiteSetting { Group = "Admissions", Key = "AdmissionProgramsInitialized", Value = "true" });
            await db.SaveChangesAsync();
        }

        // Populate metadata on any other active courses (e.g. BS Mathematics, BS Physics, F.Sc)
        foreach (var c in courses.Where(x => string.IsNullOrWhiteSpace(x.EligibilityCriteria)))
        {
            c.DegreeLevel = c.DurationYears <= 2 ? "Intermediate" : "BS";
            c.TotalSemesters = c.DurationYears * 2;
            c.TotalCreditHours = c.DurationYears == 4 ? 132 : 0;
            c.EligibilityCriteria = c.DurationYears <= 2
                ? "SSC (Matric Science) with minimum 45% marks."
                : "HSSC / Intermediate or equivalent with minimum 45% marks.";
            c.AdmissionRequirements = "CNIC / Form-B, Academic DMCs, Domicile, Photographs.";
            c.IsAdmissionOpen = c.IsActive && !c.IsArchived;
        }
        await db.SaveChangesAsync();

        // 4. Seed Initial 4 Admission Categories
        if (!await db.AdmissionCategories.AnyAsync())
        {
            db.AdmissionCategories.AddRange(
                new AdmissionCategory
                {
                    Name = "Open Merit",
                    Code = "OPEN",
                    Description = "Open merit seats allocated strictly on merit score across all eligible applicants.",
                    DefaultSeatPercentage = 75m,
                    RequiresDistrictMatch = false,
                    RequiresQuotaDocument = false,
                    IsActive = true,
                    DisplayOrder = 1
                },
                new AdmissionCategory
                {
                    Name = "District Local",
                    Code = "LOCAL",
                    Description = "Reserved seats for verified District Swat domicile holders.",
                    DefaultSeatPercentage = 15m,
                    RequiresDistrictMatch = true,
                    RequiresQuotaDocument = false,
                    IsActive = true,
                    DisplayOrder = 2
                },
                new AdmissionCategory
                {
                    Name = "College Employee",
                    Code = "EMP",
                    Description = "Reserved quota for sons/daughters/wards of College Employees.",
                    DefaultSeatPercentage = 5m,
                    RequiresDistrictMatch = false,
                    RequiresQuotaDocument = true,
                    IsActive = true,
                    DisplayOrder = 3
                },
                new AdmissionCategory
                {
                    Name = "Special Persons / Disabled Quota",
                    Code = "DISABLED",
                    Description = "Reserved quota for differently-abled applicants with verified disability certificate.",
                    DefaultSeatPercentage = 5m,
                    RequiresDistrictMatch = false,
                    RequiresQuotaDocument = true,
                    IsActive = true,
                    DisplayOrder = 4
                }
            );
            await db.SaveChangesAsync();
        }
        var categories = await db.AdmissionCategories.OrderBy(c => c.DisplayOrder).ToListAsync();
        var openCat = categories.FirstOrDefault(c => c.Code == "OPEN") ?? categories.First();

        // 5. Seed Initial Admission Session Cycle (Fall 2026 Admissions linked to incoming 2026-2030 or current batch)
        var cycle = await db.AdmissionSessionCycles.OrderByDescending(c => c.Id).FirstOrDefaultAsync();
        if (cycle == null)
        {
            var intakeAcademicSession = await db.AcademicSessions.FirstOrDefaultAsync(s => s.Name == "2026-2030")
                                     ?? await db.AcademicSessions.FirstOrDefaultAsync(s => s.Name == "2026-2027")
                                     ?? await db.AcademicSessions.FirstOrDefaultAsync(s => s.IsCurrent)
                                     ?? await db.AcademicSessions.FirstOrDefaultAsync();

            cycle = new AdmissionSessionCycle
            {
                Name = "Fall 2026 BS Admissions",
                Code = "FALL-2026",
                AcademicSessionId = intakeAcademicSession?.Id,
                ApplicationStartDate = DateOnly.FromDateTime(DateTime.Today.AddDays(-15)),
                ApplicationEndDate = DateOnly.FromDateTime(DateTime.Today.AddDays(45)),
                AdmissionDeadline = DateOnly.FromDateTime(DateTime.Today.AddDays(60)),
                FeeSubmissionDeadline = DateOnly.FromDateTime(DateTime.Today.AddDays(65)),
                IsApplicationsOpen = true,
                Status = AdmissionSessionStatus.Open,
                Description = "Centralized Fall 2026 Undergraduate Admission Cycle — Government Degree College Madyan, Swat."
            };
            db.AdmissionSessionCycles.Add(cycle);
            await db.SaveChangesAsync();
        }

        // Ensure all active non-archived courses have Session Program + Seat Quotas
        var allActiveCourses = await db.Courses.Where(c => c.IsActive && !c.IsArchived).ToListAsync();
        var existingCycleProgs = await db.AdmissionSessionPrograms
            .Where(p => p.AdmissionSessionCycleId == cycle.Id)
            .Select(p => p.CourseId)
            .ToHashSetAsync();

        var existingQuotas = await db.SeatQuotas
            .Where(q => q.AdmissionSessionCycleId == cycle.Id)
            .Select(q => new { q.CourseId, q.AdmissionCategoryId })
            .ToListAsync();

        foreach (var c in allActiveCourses)
        {
            int defaultSeats = 30;
            if (!existingCycleProgs.Contains(c.Id))
            {
                db.AdmissionSessionPrograms.Add(new AdmissionSessionProgram
                {
                    AdmissionSessionCycleId = cycle.Id,
                    CourseId = c.Id,
                    TotalSeats = defaultSeats,
                    IsEnabled = c.IsAdmissionOpen
                });
            }
            else if (!initializedOpenFlags && c.IsAdmissionOpen)
            {
                var existingCfg = await db.AdmissionSessionPrograms.FirstOrDefaultAsync(p => p.AdmissionSessionCycleId == cycle.Id && p.CourseId == c.Id);
                if (existingCfg != null) existingCfg.IsEnabled = true;
            }

            foreach (var cat in categories)
            {
                if (!existingQuotas.Any(q => q.CourseId == c.Id && q.AdmissionCategoryId == cat.Id))
                {
                    int alloc = cat.Code switch
                    {
                        "OPEN" => 22,
                        "LOCAL" => 5,
                        "EMP" => 2,
                        "DISABLED" => 1,
                        _ => (int)Math.Round(defaultSeats * cat.DefaultSeatPercentage / 100m)
                    };
                    db.SeatQuotas.Add(new SeatQuota
                    {
                        AdmissionSessionCycleId = cycle.Id,
                        CourseId = c.Id,
                        AdmissionCategoryId = cat.Id,
                        AllocatedSeats = alloc,
                        IsVisible = true
                    });
                }
            }
        }
        await db.SaveChangesAsync();

        // 6. Ensure default Session Merit Criterion exists
        if (!await db.MeritCriteria.AnyAsync(m => m.AdmissionSessionCycleId == cycle.Id && m.CourseId == null))
        {
            db.MeritCriteria.Add(new MeritCriterion
            {
                AdmissionSessionCycleId = cycle.Id,
                CourseId = null,
                MatricWeightagePercent = 40m,
                InterWeightagePercent = 60m,
                EntryTestWeightagePercent = 0m,
                MinMatricPercentage = 45m,
                MinInterPercentage = 45m,
                EligibleDistricts = null,
                RequireQuotaDocument = true,
                RequireVerifiedStatus = true,
                TieBreaker1 = TieBreakerRule.InterPercentageDesc,
                TieBreaker2 = TieBreakerRule.MatricPercentageDesc,
                TieBreaker3 = TieBreakerRule.DateOfBirthAsc,
                FormulaDescription = "Default College BS Admission Formula: 40% Matric + 60% Intermediate."
            });
            await db.SaveChangesAsync();
        }

        // 7. Seed Admission Fee Heads in existing FeeStructures if absent
        if (!await db.FeeStructures.AnyAsync(f => f.AdmissionFeeHeadType != null))
        {
            db.FeeStructures.AddRange(
                new FeeStructure
                {
                    Name = "Admission Application Processing Fee",
                    Amount = 500m,
                    Frequency = FeeFrequency.OneTime,
                    AcademicSessionId = cycle.AcademicSessionId,
                    AdmissionFeeHeadType = AdmissionFeeHeadType.ApplicationFee,
                    AdmissionSessionCycleId = cycle.Id,
                    Description = "One-time processing challan for Admission Applications."
                },
                new FeeStructure
                {
                    Name = "BS 1st Semester Admission & Registration Fee",
                    Amount = 8500m,
                    Frequency = FeeFrequency.OneTime,
                    AcademicSessionId = cycle.AcademicSessionId,
                    AdmissionFeeHeadType = AdmissionFeeHeadType.AdmissionFee,
                    AdmissionSessionCycleId = cycle.Id,
                    Description = "Payable upon Merit List Selection Offer to confirm student enrollment."
                }
            );
            await db.SaveChangesAsync();
        }

        // 8. Safely backfill TrackingId & Profile links for pre-existing 10 Admissions (preserving their ApplicationNo if set)
        var legacyAdmissions = await db.Admissions
            .Where(a => string.IsNullOrEmpty(a.TrackingId) || a.ApplicantProfileId == null || a.AdmissionSessionCycleId == null || a.AdmissionCategoryId == null)
            .OrderBy(a => a.Id)
            .ToListAsync();

        if (legacyAdmissions.Count > 0)
        {
            var profileByKey = new Dictionary<string, AdmissionApplicantProfile>(StringComparer.OrdinalIgnoreCase);
            var existingProfiles = await db.AdmissionApplicantProfiles.ToListAsync();
            foreach (var p in existingProfiles)
            {
                if (!string.IsNullOrWhiteSpace(p.NormalizedCnic))
                    profileByKey.TryAdd(p.NormalizedCnic, p);
                profileByKey.TryAdd($"{p.ApplicantName}|{p.Phone}", p);
            }

            foreach (var a in legacyAdmissions)
            {
                var key = !string.IsNullOrWhiteSpace(a.NormalizedCnic)
                    ? a.NormalizedCnic
                    : $"{a.ApplicantName}|{a.Phone}";

                if (!profileByKey.TryGetValue(key, out var prof))
                {
                    prof = new AdmissionApplicantProfile
                    {
                        TrackingId = string.IsNullOrWhiteSpace(a.TrackingId) ? await ids.GenerateTrackingIdAsync() : a.TrackingId,
                        ApplicantName = a.ApplicantName,
                        FatherName = a.FatherName,
                        Gender = a.Gender,
                        DateOfBirth = a.DateOfBirth,
                        Cnic = a.Cnic,
                        NormalizedCnic = a.NormalizedCnic,
                        Phone = a.Phone,
                        GuardianPhone = a.GuardianPhone,
                        Email = a.Email,
                        District = a.District ?? a.Domicile,
                        Domicile = a.Domicile,
                        City = a.City,
                        Address = a.Address
                    };
                    db.AdmissionApplicantProfiles.Add(prof);
                    await db.SaveChangesAsync();
                    profileByKey[key] = prof;
                }

                if (string.IsNullOrWhiteSpace(a.TrackingId))
                    a.TrackingId = prof.TrackingId;
                if (string.IsNullOrWhiteSpace(a.ApplicationNo))
                    a.ApplicationNo = await ids.GenerateApplicationNoAsync();
                a.ApplicantProfileId ??= prof.Id;
                a.AdmissionSessionCycleId ??= cycle.Id;
                a.AdmissionCategoryId ??= openCat.Id;
                if (a.Status == AdmissionStatus.Pending && a.VerificationStatus == ApplicationVerificationStatus.Pending)
                    a.MeritLifecycleStatus = MeritEntryStatus.Applied;
                else if (a.Status == AdmissionStatus.Approved && a.VerificationStatus == ApplicationVerificationStatus.Pending)
                {
                    a.VerificationStatus = ApplicationVerificationStatus.Verified;
                    a.MeritLifecycleStatus = MeritEntryStatus.Verified;
                }
                else if (a.Status == AdmissionStatus.Enrolled)
                {
                    a.VerificationStatus = ApplicationVerificationStatus.Verified;
                    a.MeritLifecycleStatus = MeritEntryStatus.Enrolled;
                }
            }
            await db.SaveChangesAsync();
        }
    }
}
