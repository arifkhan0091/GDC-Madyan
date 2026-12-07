using System.Security.Cryptography;
using System.Text;
using CollegeMS.Data;
using CollegeMS.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CollegeMS.Services;

public class AdmissionService
{
    public const long MaxDocumentBytes = 5 * 1024 * 1024;
    public const int EnrolledRetentionDays = 49; // 7 weeks after enrollment
    public const int CredentialShareMinutes = 10; // WhatsApp / Email credential link valid for 10 minutes only
    private static readonly string[] ImageExtensions = { ".jpg", ".jpeg", ".png", ".webp" };
    private static readonly string[] DocumentExtensions = { ".pdf", ".jpg", ".jpeg", ".png", ".webp" };

    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly NumberService _numbers;
    private readonly AuditService _audit;
    private readonly SiteService _site;
    private readonly EmailService _email;
    private readonly AdmissionIdHelper _ids;
    private readonly AdmissionNotificationService _notif;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<AdmissionService> _logger;

    public AdmissionService(
        AppDbContext db,
        UserManager<ApplicationUser> users,
        NumberService numbers,
        AuditService audit,
        SiteService site,
        EmailService email,
        AdmissionIdHelper ids,
        AdmissionNotificationService notif,
        IWebHostEnvironment env,
        ILogger<AdmissionService> logger)
    {
        _db = db;
        _users = users;
        _numbers = numbers;
        _audit = audit;
        _site = site;
        _email = email;
        _ids = ids;
        _notif = notif;
        _env = env;
        _logger = logger;
    }

    public string DocumentRoot => Path.Combine(_env.ContentRootPath, "App_Data", "admissions-docs");

    public static string? NormalizeCnic(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var digits = new string(raw.Where(char.IsDigit).ToArray());
        return digits.Length == 0 ? null : digits;
    }

    public static string? NormalizePhone(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var digits = new string(raw.Where(char.IsDigit).ToArray());
        return digits.Length == 0 ? null : digits;
    }

    public static bool TokensMatch(string? a, string? b)
    {
        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return false;
        var ba = Encoding.UTF8.GetBytes(a.Trim());
        var bb = Encoding.UTF8.GetBytes(b.Trim());
        return ba.Length == bb.Length && CryptographicOperations.FixedTimeEquals(ba, bb);
    }

    public static string StatusBadgeClass(AdmissionStatus status) => status switch
    {
        AdmissionStatus.Pending => "text-bg-primary",
        AdmissionStatus.UnderReview => "text-bg-info",
        AdmissionStatus.CorrectionRequested => "text-bg-warning",
        AdmissionStatus.Approved => "text-bg-success",
        AdmissionStatus.Enrolled => "bg-success-subtle text-success border border-success",
        AdmissionStatus.Rejected => "text-bg-danger",
        _ => "text-bg-secondary"
    };

    public static string StatusLabel(AdmissionStatus status) => status switch
    {
        AdmissionStatus.Pending => "New",
        AdmissionStatus.UnderReview => "Under Review",
        AdmissionStatus.CorrectionRequested => "Correction Requested",
        AdmissionStatus.Approved => "Approved",
        AdmissionStatus.Rejected => "Rejected",
        AdmissionStatus.Enrolled => "Enrolled",
        _ => status.ToString()
    };

    private static string GenerateTrackingToken() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();

    public static string GenerateSecureTemporaryPassword()
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string lower = "abcdefghijkmnopqrstuvwxyz";
        const string digits = "23456789";
        const string symbols = "@#$!";
        var all = upper + lower + digits + symbols;
        var chars = new char[12];
        chars[0] = upper[RandomNumberGenerator.GetInt32(upper.Length)];
        chars[1] = lower[RandomNumberGenerator.GetInt32(lower.Length)];
        chars[2] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
        chars[3] = symbols[RandomNumberGenerator.GetInt32(symbols.Length)];
        for (int i = 4; i < chars.Length; i++)
            chars[i] = all[RandomNumberGenerator.GetInt32(all.Length)];
        for (int i = chars.Length - 1; i > 0; i--)
        {
            int j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }
        return new string(chars);
    }

    private static async Task<string?> ValidateUploadAsync(IFormFile file, AdmissionDocumentType docType)
    {
        if (file.Length <= 0) return $"Uploaded file '{file.FileName}' is empty.";
        if (file.Length > MaxDocumentBytes) return $"File '{file.FileName}' exceeds the 5 MB upload limit.";
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var allowed = docType == AdmissionDocumentType.Photo ? ImageExtensions : DocumentExtensions;
        if (!allowed.Contains(ext))
            return docType == AdmissionDocumentType.Photo
                ? $"Photograph '{file.FileName}' must be JPG, PNG, or WEBP."
                : $"Document '{file.FileName}' has unsupported type '{ext}'. Allowed: PDF, JPG, PNG, WEBP.";

        var header = new byte[12];
        await using var stream = file.OpenReadStream();
        var read = await stream.ReadAsync(header);
        if (read < 4) return $"File '{file.FileName}' appears corrupted or incomplete.";

        bool isJpg = header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
        bool isPng = header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47;
        bool isWebp = read >= 12 && header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46
                      && header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50;
        bool isPdf = read >= 5 && header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46 && header[4] == 0x2D;

        if (ext is ".jpg" or ".jpeg" && !isJpg) return $"File '{file.FileName}' is not a valid JPEG image.";
        if (ext == ".png" && !isPng) return $"File '{file.FileName}' is not a valid PNG image.";
        if (ext == ".webp" && !isWebp) return $"File '{file.FileName}' is not a valid WEBP image.";
        if (ext == ".pdf" && !isPdf) return $"File '{file.FileName}' is not a valid PDF document.";
        return null;
    }

    private static string ResolveSafeContentType(string ext) => ext switch
    {
        ".pdf" => "application/pdf",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".webp" => "image/webp",
        _ => "application/octet-stream"
    };

    private static List<(AdmissionDocumentType DocType, IFormFile File)> CollectUploads(
        IFormFile? photo,
        IFormFile? cnicDoc,
        IFormFile? resultCard,
        IFormFile? domicile,
        IFormFile? other)
    {
        var list = new List<(AdmissionDocumentType, IFormFile)>();
        if (photo is { Length: > 0 }) list.Add((AdmissionDocumentType.Photo, photo));
        if (cnicDoc is { Length: > 0 }) list.Add((AdmissionDocumentType.CnicOrFormB, cnicDoc));
        if (resultCard is { Length: > 0 }) list.Add((AdmissionDocumentType.ResultCardDmc, resultCard));
        if (domicile is { Length: > 0 }) list.Add((AdmissionDocumentType.Domicile, domicile));
        if (other is { Length: > 0 }) list.Add((AdmissionDocumentType.Other, other));
        return list;
    }

    private async Task<string?> SavePhysicalDocumentAsync(int admissionId, AdmissionDocumentType docType, IFormFile file, List<string> createdFiles)
    {
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var folder = Path.Combine(DocumentRoot, admissionId.ToString());
        Directory.CreateDirectory(folder);
        var stored = $"{docType.ToString().ToLowerInvariant()}_{Guid.NewGuid():N}{ext}";
        var physicalPath = Path.Combine(folder, stored);
        await using (var fs = new FileStream(physicalPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            await file.CopyToAsync(fs);
        }
        createdFiles.Add(physicalPath);

        var relativePath = Path.Combine(admissionId.ToString(), stored).Replace('\\', '/');
        _db.AdmissionDocuments.Add(new AdmissionDocument
        {
            AdmissionId = admissionId,
            DocumentType = docType,
            OriginalFileName = Path.GetFileName(file.FileName),
            StoredFileName = stored,
            RelativeStoragePath = relativePath,
            ContentType = ResolveSafeContentType(ext),
            FileSize = file.Length
        });
        return relativePath;
    }

    private static void CleanupCreatedFiles(IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path);
            }
            catch
            {
                // Best effort cleanup on rollback
            }
        }
    }

    public async Task<string?> CheckDuplicatesAsync(
        string? normalizedCnic,
        string? email,
        string applicantName,
        string fatherName,
        DateOnly dob,
        int departmentId,
        int? sessionId,
        int? excludeAdmissionId = null)
    {
        var cleanEmail = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
        var cleanName = applicantName.Trim().ToLowerInvariant();
        var cleanFather = fatherName.Trim().ToLowerInvariant();

        if (!string.IsNullOrEmpty(normalizedCnic))
        {
            var dupApp = await _db.Admissions.AsNoTracking()
                .Where(a => a.Id != excludeAdmissionId
                            && !a.IsDeleted
                            && a.NormalizedCnic == normalizedCnic
                            && (a.DepartmentId == departmentId || (a.Course != null && a.Course.DepartmentId == departmentId))
                            && (sessionId == null || a.AcademicSessionId == sessionId)
                            && a.Status != AdmissionStatus.Rejected
                            && a.Status != AdmissionStatus.AdmissionCancelled
                            && a.MeritLifecycleStatus != MeritEntryStatus.AdmissionCancelled)
                .Select(a => new { a.ApplicationNo, a.Status, a.Department!.Name })
                .FirstOrDefaultAsync();
            if (dupApp != null)
                return $"Duplicate application prevented: an active application ({dupApp.ApplicationNo}, status: {StatusLabel(dupApp.Status)}) already exists for this CNIC in the selected department and session.";

            var studentWithCnic = await _db.Students.AsNoTracking()
                .Where(s => !s.IsDeleted && s.DepartmentId == departmentId && s.Cnic != null && s.Cnic != "")
                .Select(s => new { s.RegistrationNo, s.FullName, s.Cnic })
                .ToListAsync();
            var matchedStudent = studentWithCnic.FirstOrDefault(s => NormalizeCnic(s.Cnic) == normalizedCnic);
            if (matchedStudent != null)
                return $"A registered student record ({matchedStudent.RegistrationNo} — {matchedStudent.FullName}) already exists for this CNIC in this department.";
        }

        if (!string.IsNullOrEmpty(cleanEmail))
        {
            var dupEmailApp = await _db.Admissions.AsNoTracking()
                .Where(a => a.Id != excludeAdmissionId
                            && !a.IsDeleted
                            && a.Email != null
                            && a.Email.ToLower() == cleanEmail
                            && (a.DepartmentId == departmentId || (a.Course != null && a.Course.DepartmentId == departmentId))
                            && (sessionId == null || a.AcademicSessionId == sessionId)
                            && a.Status != AdmissionStatus.Rejected
                            && a.Status != AdmissionStatus.AdmissionCancelled
                            && a.MeritLifecycleStatus != MeritEntryStatus.AdmissionCancelled)
                .Select(a => a.ApplicationNo)
                .FirstOrDefaultAsync();
            if (dupEmailApp != null)
                return $"An active application ({dupEmailApp}) with this email already exists for the selected department and session.";

            var dupStudentEmail = await _db.Students.AsNoTracking()
                .Where(s => !s.IsDeleted && s.Email != null && s.Email.ToLower() == cleanEmail && s.FullName.ToLower() == cleanName && s.DepartmentId == departmentId)
                .Select(s => s.RegistrationNo)
                .FirstOrDefaultAsync();
            if (dupStudentEmail != null)
                return $"A student ({dupStudentEmail}) with this name and email is already registered in this department.";
        }

        var dupIdentity = await _db.Admissions.AsNoTracking()
            .Where(a => a.Id != excludeAdmissionId
                        && !a.IsDeleted
                        && a.ApplicantName.ToLower() == cleanName
                        && a.FatherName.ToLower() == cleanFather
                        && a.DateOfBirth == dob
                        && (a.DepartmentId == departmentId || (a.Course != null && a.Course.DepartmentId == departmentId))
                        && (sessionId == null || a.AcademicSessionId == sessionId)
                        && a.Status != AdmissionStatus.Rejected
                        && a.Status != AdmissionStatus.AdmissionCancelled
                        && a.MeritLifecycleStatus != MeritEntryStatus.AdmissionCancelled)
            .Select(a => a.ApplicationNo)
            .FirstOrDefaultAsync();
        if (dupIdentity != null)
            return $"An active application ({dupIdentity}) with the same applicant name, father name, and date of birth already exists for this department and session.";

        return null;
    }

    public async Task<AdmissionServiceResult> SubmitApplicationAsync(
        PublicAdmissionInputVm vm,
        string actorName,
        string actorRole,
        string? actorUserId = null)
    {
        if (string.Equals(actorRole, "Applicant", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(_site.Get("AdmissionsOpen", "true"), "true", StringComparison.OrdinalIgnoreCase))
        {
            return new AdmissionServiceResult(false, "Online admissions are currently closed by the college administration.");
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        if (vm.DateOfBirth > today.AddYears(-12) || vm.DateOfBirth < new DateOnly(1950, 1, 1))
            return new AdmissionServiceResult(false, "Please enter a valid date of birth (applicant must be at least 12 years old).");

        var normCnic = NormalizeCnic(vm.Cnic);
        if (normCnic == null || normCnic.Length != 13)
            return new AdmissionServiceResult(false, "CNIC / Form-B must contain exactly 13 digits (e.g., 15602-1234567-1).");

        // Phone Number Uniqueness Validation across distinct individuals (different CNIC)
        var cleanPhone = new string((vm.Phone ?? "").Where(char.IsDigit).ToArray());
        if (cleanPhone.Length < 10)
            return new AdmissionServiceResult(false, "Please provide a valid active phone number (at least 10 digits).");

        var localPhone = cleanPhone.StartsWith("92") ? "0" + cleanPhone[2..] : (cleanPhone.StartsWith("0") ? cleanPhone : "0" + cleanPhone);
        var e164Phone = cleanPhone.StartsWith("92") ? "+" + cleanPhone : (cleanPhone.StartsWith("0") ? "+92" + cleanPhone[1..] : "+92" + cleanPhone);

        // Check if phone number is registered to a DIFFERENT person in Admissions
        var otherPersonApp = await _db.Admissions.AsNoTracking()
            .Where(a => !a.IsDeleted && a.NormalizedCnic != null && a.NormalizedCnic != normCnic &&
                        (a.Phone == localPhone || a.Phone == e164Phone || a.Phone == cleanPhone || a.Phone == vm.Phone))
            .Select(a => new { a.ApplicationNo, a.ApplicantName })
            .FirstOrDefaultAsync();
        if (otherPersonApp != null)
        {
            return new AdmissionServiceResult(false, "Phone Number Already Registered! The phone number you entered is already registered to another person in our system. Please use your own active phone number or provide another valid phone number.");
        }

        // Check if phone number is registered to a DIFFERENT person in enrolled Students
        var otherPersonStudent = (await _db.Students.AsNoTracking()
            .Where(s => !s.IsDeleted && s.Cnic != null && s.Cnic != "" &&
                        (s.Phone == localPhone || s.Phone == e164Phone || s.Phone == cleanPhone || s.Phone == vm.Phone))
            .Select(s => new { s.Cnic, s.FullName })
            .ToListAsync())
            .FirstOrDefault(s => NormalizeCnic(s.Cnic) != normCnic);
        if (otherPersonStudent != null)
        {
            return new AdmissionServiceResult(false, "Phone Number Already Registered! The phone number you entered is already registered to another person in our system. Please use your own active phone number or provide another valid phone number.");
        }

        // Resolve Admission Session Cycle
        AdmissionSessionCycle? cycle = null;
        if (vm.AdmissionSessionCycleId.HasValue)
        {
            cycle = await _db.AdmissionSessionCycles.FirstOrDefaultAsync(c => c.Id == vm.AdmissionSessionCycleId.Value);
            if (cycle == null)
                return new AdmissionServiceResult(false, "Selected Admission Session was not found.");
        }
        else
        {
            cycle = await _db.AdmissionSessionCycles
                .Where(c => c.Status == AdmissionSessionStatus.Open && c.IsApplicationsOpen)
                .OrderByDescending(c => c.Id)
                .FirstOrDefaultAsync()
                ?? await _db.AdmissionSessionCycles.OrderByDescending(c => c.Id).FirstOrDefaultAsync();
        }
        if (string.Equals(actorRole, "Applicant", StringComparison.OrdinalIgnoreCase)
            && cycle != null && !cycle.IsApplicationsOpen)
        {
            return new AdmissionServiceResult(false, $"Applications for {cycle.Name} are currently closed.");
        }

        // Resolve target program(s) — supports multi-program selection under 1 centralized Tracking ID
        var disabledCycleCourseIds = cycle != null
            ? (await _db.AdmissionSessionPrograms.AsNoTracking()
                .Where(p => p.AdmissionSessionCycleId == cycle.Id && !p.IsEnabled)
                .Select(p => p.CourseId)
                .ToListAsync()).ToHashSet()
            : new HashSet<int>();

        var targetCourses = new List<Course>();
        var selectedIds = vm.SelectedCourseIds?.Where(x => x > 0).Distinct().ToList() ?? new List<int>();
        if (selectedIds.Count > 0)
        {
            var requestedCourses = await _db.Courses
                .Include(c => c.Department)
                .Where(c => selectedIds.Contains(c.Id))
                .ToListAsync();
            if (requestedCourses.Count != selectedIds.Count || requestedCourses.Any(c => !c.IsActive || c.IsArchived || c.Department == null || !c.Department.IsActive))
                return new AdmissionServiceResult(false, "One or more selected programs are unavailable or inactive.");

            var closedCourse = requestedCourses.FirstOrDefault(c => !c.IsAdmissionOpen || !c.Department!.IsAdmissionOpen || disabledCycleCourseIds.Contains(c.Id));
            if (closedCourse != null)
                return new AdmissionServiceResult(false, $"Admissions for '{closedCourse.Name}' ({closedCourse.Department?.Name}) are currently closed.");

            targetCourses = requestedCourses;
        }
        else if (vm.CourseId.HasValue)
        {
            var c = await _db.Courses.Include(x => x.Department).FirstOrDefaultAsync(x => x.Id == vm.CourseId.Value);
            if (c == null || !c.IsActive || c.IsArchived || c.Department == null || !c.Department.IsActive)
                return new AdmissionServiceResult(false, "Selected program is unavailable or inactive.");
            if (!c.IsAdmissionOpen || !c.Department.IsAdmissionOpen || disabledCycleCourseIds.Contains(c.Id))
                return new AdmissionServiceResult(false, $"Admissions for '{c.Name}' ({c.Department.Name}) are currently closed.");
            targetCourses.Add(c);
        }

        var deptId = vm.DepartmentId;
        if (deptId <= 0 && targetCourses.Count > 0)
            deptId = targetCourses[0].DepartmentId;

        var dept = await _db.Departments.FirstOrDefaultAsync(d => d.Id == deptId && d.IsActive);
        if (dept == null)
            return new AdmissionServiceResult(false, "Selected department was not found or is inactive.");
        if (!dept.IsAdmissionOpen)
            return new AdmissionServiceResult(false, $"Admissions for the {dept.Name} department are currently closed.");

        if (targetCourses.Count == 0)
        {
            var deptCourses = await _db.Courses
                .Include(c => c.Department)
                .Where(c => c.DepartmentId == dept.Id && c.IsActive && !c.IsArchived)
                .OrderByDescending(c => c.DurationYears)
                .ThenBy(c => c.Id)
                .ToListAsync();
            var openFallback = deptCourses.FirstOrDefault(c => c.IsAdmissionOpen && !disabledCycleCourseIds.Contains(c.Id));
            if (openFallback == null)
                return new AdmissionServiceResult(false, $"Admissions for {dept.Name} are currently closed. No open programs are accepting applications.");
            targetCourses.Add(openFallback);
        }

        // Resolve AcademicSession (Batch)
        int? sessionId = vm.AcademicSessionId ?? cycle?.AcademicSessionId;
        if (sessionId.HasValue)
        {
            if (!await _db.AcademicSessions.AnyAsync(s => s.Id == sessionId.Value))
                return new AdmissionServiceResult(false, "Selected academic session is invalid.");
        }
        else
        {
            sessionId = await _db.AcademicSessions.Where(s => s.IsCurrent).Select(s => (int?)s.Id).FirstOrDefaultAsync()
                        ?? await _db.AcademicSessions.OrderByDescending(s => s.StartDate).Select(s => (int?)s.Id).FirstOrDefaultAsync();
        }

        // Resolve Admission Category (defaults to Open Merit)
        var category = vm.AdmissionCategoryId.HasValue
            ? await _db.AdmissionCategories.FirstOrDefaultAsync(c => c.Id == vm.AdmissionCategoryId.Value && c.IsActive)
            : null;
        category ??= await _db.AdmissionCategories.FirstOrDefaultAsync(c => c.Code == "OPEN" && c.IsActive)
                  ?? await _db.AdmissionCategories.Where(c => c.IsActive).OrderBy(c => c.DisplayOrder).FirstOrDefaultAsync();

        // Compute Matric & Intermediate percentages cleanly while remaining compatible with PreviousPercentage
        decimal? matricPct = vm.MatricPercentage;
        if (vm.MatricTotalMarks is > 0 && vm.MatricObtainedMarks is >= 0)
        {
            if (vm.MatricObtainedMarks.Value > vm.MatricTotalMarks.Value)
                return new AdmissionServiceResult(false, "Matric obtained marks cannot exceed Matric total marks.");
            matricPct = Math.Round(vm.MatricObtainedMarks.Value / vm.MatricTotalMarks.Value * 100m, 2);
        }

        decimal computedPct = vm.InterPercentage ?? vm.PreviousPercentage;
        decimal? effTotalMarks = vm.InterTotalMarks ?? vm.TotalMarks;
        decimal? effObtainedMarks = vm.InterObtainedMarks ?? vm.ObtainedMarks;
        if (effTotalMarks.HasValue || effObtainedMarks.HasValue)
        {
            if (!effTotalMarks.HasValue || effTotalMarks.Value <= 0 || !effObtainedMarks.HasValue)
                return new AdmissionServiceResult(false, "Provide both Total Marks and Obtained Marks (or leave both blank and enter Percentage).");
            if (effObtainedMarks.Value < 0 || effObtainedMarks.Value > effTotalMarks.Value)
                return new AdmissionServiceResult(false, "Obtained Marks must be between 0 and Total Marks.");
            computedPct = Math.Round(effObtainedMarks.Value / effTotalMarks.Value * 100m, 2);
        }
        if (computedPct < 0 || computedPct > 100)
            return new AdmissionServiceResult(false, "Academic percentage must be between 0 and 100.");

        var uploads = CollectUploads(vm.PhotoFile, vm.CnicDocumentFile, vm.ResultCardFile, vm.DomicileFile, vm.OtherDocumentFile);
        foreach (var (docType, file) in uploads)
        {
            var fileErr = await ValidateUploadAsync(file, docType);
            if (fileErr != null) return new AdmissionServiceResult(false, fileErr);
        }

        // Duplicate checks per target program
        if (targetCourses.Count > 0)
        {
            foreach (var tc in targetCourses)
            {
                var dupCourseApp = await _db.Admissions.AsNoTracking()
                    .Where(a => !a.IsDeleted
                                && a.NormalizedCnic == normCnic
                                && a.CourseId == tc.Id
                                && (cycle == null || a.AdmissionSessionCycleId == cycle.Id || a.AcademicSessionId == sessionId)
                                && a.Status != AdmissionStatus.Rejected
                                && a.Status != AdmissionStatus.AdmissionCancelled
                                && a.MeritLifecycleStatus != MeritEntryStatus.AdmissionCancelled)
                    .Select(a => a.ApplicationNo)
                    .FirstOrDefaultAsync();
                if (dupCourseApp != null)
                {
                    await _audit.LogAsync("AdmissionDuplicateBlocked", "Admission", $"{vm.ApplicantName} ({normCnic}) blocked for {tc.Code}: already {dupCourseApp}", actorName);
                    return new AdmissionServiceResult(false, $"Duplicate prevented: an active application ({dupCourseApp}) already exists for CNIC {vm.Cnic} in {tc.Name} ({(cycle?.Name ?? "current session")}).");
                }
            }
        }
        else
        {
            var dupErr = await CheckDuplicatesAsync(normCnic, vm.Email, vm.ApplicantName, vm.FatherName, vm.DateOfBirth, dept.Id, sessionId);
            if (dupErr != null)
            {
                try { await _audit.LogAsync("AdmissionDuplicateBlocked", "Admission", $"{vm.ApplicantName} ({normCnic}) blocked: {dupErr}", actorName); } catch { }
                return new AdmissionServiceResult(false, dupErr);
            }
        }

        var createdFiles = new List<string>();
        var createdAdmissions = new List<Admission>();
        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            // Find existing centralized applicant profile or create 1 profile with permanent cryptographic TrackingId
            var profile = await _db.AdmissionApplicantProfiles
                .FirstOrDefaultAsync(p => p.NormalizedCnic == normCnic);
            if (profile == null)
            {
                profile = new AdmissionApplicantProfile
                {
                    TrackingId = await _ids.GenerateTrackingIdAsync(),
                    ApplicantName = vm.ApplicantName.Trim(),
                    FatherName = vm.FatherName.Trim(),
                    Gender = vm.Gender,
                    DateOfBirth = vm.DateOfBirth,
                    Cnic = vm.Cnic.Trim(),
                    NormalizedCnic = normCnic,
                    Phone = vm.Phone.Trim(),
                    GuardianPhone = vm.GuardianPhone?.Trim(),
                    Email = vm.Email.Trim().ToLowerInvariant(),
                    District = string.IsNullOrWhiteSpace(vm.District) ? vm.Domicile?.Trim() : vm.District.Trim(),
                    Domicile = string.IsNullOrWhiteSpace(vm.Domicile) ? vm.District?.Trim() : vm.Domicile.Trim(),
                    City = vm.City?.Trim(),
                    Address = vm.Address.Trim()
                };
                _db.AdmissionApplicantProfiles.Add(profile);
                await _db.SaveChangesAsync();
            }

            // Create 1 application per chosen program (sharing TrackingId, distinct random ApplicationNo)
            var programSlots = targetCourses.Count > 0 ? targetCourses : new List<Course?> { null }!;
            foreach (var tc in programSlots)
            {
                var effDeptId = tc?.DepartmentId ?? dept.Id;
                var effDeptName = tc?.Department?.Name ?? dept.Name;
                var appNo = await _ids.GenerateApplicationNoAsync();
                var token = GenerateTrackingToken();

                var admission = new Admission
                {
                    TrackingId = profile.TrackingId,
                    ApplicationNo = appNo,
                    ApplicantProfileId = profile.Id,
                    AdmissionSessionCycleId = cycle?.Id,
                    AdmissionCategoryId = category?.Id,
                    ApplicantName = vm.ApplicantName.Trim(),
                    FatherName = vm.FatherName.Trim(),
                    Gender = vm.Gender,
                    DateOfBirth = vm.DateOfBirth,
                    Phone = vm.Phone.Trim(),
                    GuardianPhone = vm.GuardianPhone?.Trim(),
                    Email = vm.Email.Trim().ToLowerInvariant(),
                    Cnic = vm.Cnic.Trim(),
                    NormalizedCnic = normCnic,
                    City = vm.City?.Trim(),
                    District = string.IsNullOrWhiteSpace(vm.District) ? vm.Domicile?.Trim() : vm.District.Trim(),
                    Domicile = string.IsNullOrWhiteSpace(vm.Domicile) ? vm.District?.Trim() : vm.Domicile.Trim(),
                    Address = vm.Address.Trim(),
                    DepartmentId = effDeptId,
                    CourseId = tc?.Id,
                    AcademicSessionId = sessionId,
                    PreviousQualification = vm.PreviousQualification.Trim(),
                    PreviousInstitution = vm.PreviousInstitution.Trim(),
                    BoardOrUniversity = vm.BoardOrUniversity.Trim(),
                    PassingYear = vm.InterPassingYear ?? vm.PassingYear,
                    PreviousRollNo = vm.PreviousRollNo?.Trim(),
                    TotalMarks = effTotalMarks,
                    ObtainedMarks = effObtainedMarks,
                    PreviousPercentage = computedPct,
                    MatricTotalMarks = vm.MatricTotalMarks,
                    MatricObtainedMarks = vm.MatricObtainedMarks,
                    MatricPercentage = matricPct,
                    MatricPassingYear = vm.MatricPassingYear,
                    InterTotalMarks = effTotalMarks,
                    InterObtainedMarks = effObtainedMarks,
                    InterPercentage = computedPct,
                    InterPassingYear = vm.InterPassingYear ?? vm.PassingYear,
                    Remarks = vm.Remarks?.Trim(),
                    IsWalkIn = string.Equals(actorRole, Roles.Admin, StringComparison.OrdinalIgnoreCase),
                    Status = AdmissionStatus.Pending,
                    VerificationStatus = ApplicationVerificationStatus.Pending,
                    MeritLifecycleStatus = MeritEntryStatus.Applied,
                    AppliedOn = today,
                    TrackingToken = token
                };

                _db.Admissions.Add(admission);
                await _db.SaveChangesAsync();

                foreach (var (docType, file) in uploads)
                    await SavePhysicalDocumentAsync(admission.Id, docType, file, createdFiles);

                var targetLabel = tc != null ? $"{effDeptName} — {tc.Name}" : effDeptName;
                _db.AdmissionStatusHistories.Add(new AdmissionStatusHistory
                {
                    AdmissionId = admission.Id,
                    FromStatus = null,
                    ToStatus = AdmissionStatus.Pending,
                    Action = "Submitted",
                    Notes = $"Application {appNo} (Tracking: {profile.TrackingId}) submitted for {targetLabel} [{category?.Name ?? "Open Merit"}].",
                    ChangedByUserId = actorUserId,
                    ChangedByName = actorName,
                    ChangedByRole = actorRole,
                    ChangedAt = DateTime.UtcNow
                });

                _db.AdmissionAuditLogs.Add(new AdmissionAuditLog
                {
                    EntityType = "Admission",
                    EntityId = admission.Id,
                    TrackingId = profile.TrackingId,
                    ApplicationNo = appNo,
                    Action = "ApplicationSubmitted",
                    UpdatedValue = $"{targetLabel} | Category={category?.Code ?? "OPEN"} | Score={computedPct:0.##}%",
                    PerformedByUserId = actorUserId,
                    PerformedByName = actorName
                });

                if (!string.Equals(actorRole, Roles.Admin, StringComparison.OrdinalIgnoreCase))
                {
                    _db.Notifications.Add(new Notification
                    {
                        Role = Roles.Admin,
                        Category = "Admissions",
                        Title = $"New Application: {appNo} ({profile.TrackingId})",
                        Message = $"{admission.ApplicantName} applied for {targetLabel} ({computedPct:0.##}%).",
                        Url = $"/Admin/Admissions/Details/{admission.Id}"
                    });
                }

                var hodUserId = await _db.Departments
                    .Where(d => d.Id == effDeptId && d.HodTeacher != null && d.HodTeacher.UserId != null)
                    .Select(d => d.HodTeacher!.UserId)
                    .FirstOrDefaultAsync();
                if (!string.IsNullOrEmpty(hodUserId) && hodUserId != actorUserId)
                {
                    _db.Notifications.Add(new Notification
                    {
                        UserId = hodUserId,
                        Category = "Admissions",
                        Title = $"Department Application: {appNo}",
                        Message = $"{admission.ApplicantName} applied for {targetLabel}.",
                        Url = $"/HOD/Admissions/Details/{admission.Id}"
                    });
                }

                createdAdmissions.Add(admission);
            }

            _db.AuditLogs.Add(new AuditLog
            {
                UserName = actorName,
                Action = "AdmissionSubmitted",
                Entity = "Admission",
                Details = $"Tracking={profile.TrackingId}, Apps={string.Join(", ", createdAdmissions.Select(x => x.ApplicationNo))}, Applicant={vm.ApplicantName}"
            });

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            // Trigger Email & WhatsApp Application Submitted confirmation after commit
            var firstAdm = createdAdmissions[0];
            try
            {
                var appsListText = string.Join(", ", createdAdmissions.Select(a => $"{a.ApplicationNo} ({a.Course?.Name ?? a.Department?.Name})"));
                await _notif.DispatchAsync(
                    "ApplicationSubmitted",
                    firstAdm,
                    $"Admission Application Received — Tracking ID: {profile.TrackingId}",
                    $"Dear {firstAdm.ApplicantName},\n\nThank you for applying to {cycle?.Name ?? "Admissions"}.\nTracking ID: {profile.TrackingId}\nApplication ID(s): {appsListText}\nCategory: {category?.Name ?? "Open Merit"}\n\nTrack your application & merit list status online at /Admissions/Track using your Tracking ID.\n\nRegards,\nAdmissions Office — GDC Madyan, Swat",
                    $"*GDC Madyan Admissions*\nDear {firstAdm.ApplicantName}, your application has been received!\nTracking ID: *{profile.TrackingId}*\nApplications: {appsListText}\nTrack status online using your Tracking ID.");
            }
            catch { }

            var loaded = await GetDetailsByIdAsync(firstAdm.Id);
            return new AdmissionServiceResult(true, null, loaded ?? firstAdm, null, createdAdmissions);
        }
        catch (DbUpdateException ex)
        {
            await tx.RollbackAsync();
            _db.ChangeTracker.Clear();
            CleanupCreatedFiles(createdFiles);
            _logger.LogError(ex, "Database error submitting admission application for {Applicant}", vm.ApplicantName);
            var msg = ex.InnerException?.Message?.Contains("23505") == true || ex.InnerException?.Message?.Contains("duplicate key", StringComparison.OrdinalIgnoreCase) == true
                ? "Duplicate application detected by database constraint. Please track your existing application instead of submitting again."
                : "Database rejected the admission submission. Please check your entered values and try again.";
            return new AdmissionServiceResult(false, msg);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            _db.ChangeTracker.Clear();
            CleanupCreatedFiles(createdFiles);
            _logger.LogError(ex, "Error submitting admission application for {Applicant}", vm.ApplicantName);
            return new AdmissionServiceResult(false, "Unable to save application to PostgreSQL right now. No changes were saved; please try again.");
        }
    }

    public async Task<Admission?> GetDetailsByIdAsync(int id, bool includeDeleted = false)
    {
        IQueryable<Admission> q = _db.Admissions;
        if (includeDeleted) q = q.IgnoreQueryFilters();
        return await q
            .Include(a => a.Department)
            .Include(a => a.Course!).ThenInclude(c => c.Department)
            .Include(a => a.AcademicSession)
            .Include(a => a.AdmissionSessionCycle)
            .Include(a => a.AdmissionCategory)
            .Include(a => a.ApplicantProfile)
            .Include(a => a.Semester)
            .Include(a => a.Section)
            .Include(a => a.Student!).ThenInclude(s => s.Department)
            .Include(a => a.Student!).ThenInclude(s => s.Course)
            .Include(a => a.Student!).ThenInclude(s => s.Semester)
            .Include(a => a.Student!).ThenInclude(s => s.Section)
            .Include(a => a.Documents.OrderBy(d => d.DocumentType).ThenBy(d => d.Id))
            .Include(a => a.StatusHistory.OrderByDescending(h => h.ChangedAt).ThenByDescending(h => h.Id))
            .FirstOrDefaultAsync(a => a.Id == id);
    }

    /// <summary>Historical admission records & permanent Tracking/Application/Student IDs are never deleted.</summary>
    public Task<int> ExpireEnrolledApplicationsAsync() => Task.FromResult(0);

    public async Task<Admission?> LookupByTokenAsync(string applicationNo, string token)
    {
        if (string.IsNullOrWhiteSpace(applicationNo) || string.IsNullOrWhiteSpace(token)) return null;
        var appNo = applicationNo.Trim().ToUpperInvariant();
        var app = await _db.Admissions
            .AsNoTracking()
            .Include(a => a.Department)
            .Include(a => a.Course!).ThenInclude(c => c.Department)
            .Include(a => a.AcademicSession)
            .Include(a => a.AdmissionSessionCycle)
            .Include(a => a.AdmissionCategory)
            .Include(a => a.Semester)
            .Include(a => a.Section)
            .Include(a => a.Student)
            .Include(a => a.Documents.OrderBy(d => d.DocumentType).ThenBy(d => d.Id))
            .Include(a => a.StatusHistory.OrderByDescending(h => h.ChangedAt).ThenByDescending(h => h.Id))
            .FirstOrDefaultAsync(a => a.ApplicationNo.ToUpper() == appNo || (a.TrackingId != null && a.TrackingId.ToUpper() == appNo));
        if (app == null || !TokensMatch(app.TrackingToken, token)) return null;
        return app;
    }

    public async Task<(Admission? Application, string? Error)> LookupForTrackingAsync(string? applicationNo, string? verificationValue, string? token = null)
    {
        if (string.IsNullOrWhiteSpace(applicationNo))
            return (null, "Please enter your Tracking ID (e.g., TRK-XXXX-XXXX-XX) or Application ID (e.g., APP-XXXXX-XXXX).");

        var appNo = applicationNo.Trim().ToUpperInvariant();
        var appCnic = NormalizeCnic(appNo);
        var app = await _db.Admissions
            .AsNoTracking()
            .Include(a => a.Department)
            .Include(a => a.Course!).ThenInclude(c => c.Department)
            .Include(a => a.AcademicSession)
            .Include(a => a.AdmissionSessionCycle)
            .Include(a => a.AdmissionCategory)
            .Include(a => a.Semester)
            .Include(a => a.Section)
            .Include(a => a.Student)
            .Include(a => a.Documents.OrderBy(d => d.DocumentType).ThenBy(d => d.Id))
            .Include(a => a.StatusHistory.OrderByDescending(h => h.ChangedAt).ThenByDescending(h => h.Id))
            .OrderByDescending(a => a.Id)
            .FirstOrDefaultAsync(a => a.ApplicationNo.ToUpper() == appNo ||
                                      (a.TrackingId != null && a.TrackingId.ToUpper() == appNo) ||
                                      (appCnic != null && a.NormalizedCnic == appCnic));

        if (app == null)
        {
            return (null, "No matching application found for the provided Tracking/Application ID or CNIC and verification details.");
        }

        if (!string.IsNullOrWhiteSpace(token) && TokensMatch(app.TrackingToken, token))
            return (app, null);

        if (string.IsNullOrWhiteSpace(verificationValue))
            return (null, "Please enter your CNIC / Form-B, Phone, or Email for verification.");

        var verRaw = verificationValue.Trim();
        var verDigits = NormalizeCnic(verRaw);
        var verEmail = verRaw.ToLowerInvariant();

        bool cnicOk = verDigits != null && app.NormalizedCnic != null && verDigits == app.NormalizedCnic;
        bool phoneOk = verDigits != null && NormalizePhone(app.Phone) == verDigits;
        bool emailOk = !string.IsNullOrEmpty(app.Email) && app.Email.Trim().ToLowerInvariant() == verEmail;

        if (!cnicOk && !phoneOk && !emailOk)
            return (null, "Verification details do not match the application record. Please verify your CNIC, Phone, or Email.");

        return (app, null);
    }

    public async Task<AdmissionServiceResult> SubmitCorrectionAsync(CorrectionResubmitVm vm)
    {
        var uploads = CollectUploads(vm.PhotoFile, vm.CnicDocumentFile, vm.ResultCardFile, vm.DomicileFile, vm.OtherDocumentFile);
        foreach (var (docType, file) in uploads)
        {
            var err = await ValidateUploadAsync(file, docType);
            if (err != null) return new AdmissionServiceResult(false, err);
        }

        decimal computedPct = vm.PreviousPercentage;
        if (vm.TotalMarks.HasValue || vm.ObtainedMarks.HasValue)
        {
            if (!vm.TotalMarks.HasValue || vm.TotalMarks.Value <= 0 || !vm.ObtainedMarks.HasValue)
                return new AdmissionServiceResult(false, "Provide both Total Marks and Obtained Marks.");
            if (vm.ObtainedMarks.Value < 0 || vm.ObtainedMarks.Value > vm.TotalMarks.Value)
                return new AdmissionServiceResult(false, "Obtained Marks must be between 0 and Total Marks.");
            computedPct = Math.Round(vm.ObtainedMarks.Value / vm.TotalMarks.Value * 100m, 2);
        }

        var createdFiles = new List<string>();
        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var appNo = vm.ApplicationNo.Trim().ToUpperInvariant();
            var a = await _db.Admissions.Include(x => x.Documents).FirstOrDefaultAsync(x => x.ApplicationNo.ToUpper() == appNo);
            if (a == null || !TokensMatch(a.TrackingToken, vm.Token))
                return new AdmissionServiceResult(false, "Invalid application verification token.");
            if (a.Status != AdmissionStatus.CorrectionRequested)
                return new AdmissionServiceResult(false, $"Corrections cannot be submitted while application status is {StatusLabel(a.Status)}.");

            a.ApplicantName = vm.ApplicantName.Trim();
            a.FatherName = vm.FatherName.Trim();
            a.Gender = vm.Gender;
            if (vm.DateOfBirth > new DateOnly(1950, 1, 1)) a.DateOfBirth = vm.DateOfBirth;
            if (!string.IsNullOrWhiteSpace(vm.Cnic))
            {
                a.Cnic = vm.Cnic.Trim();
                a.NormalizedCnic = NormalizeCnic(vm.Cnic);
            }
            a.Phone = vm.Phone.Trim();
            a.GuardianPhone = vm.GuardianPhone?.Trim();
            if (!string.IsNullOrWhiteSpace(vm.Email)) a.Email = vm.Email.Trim().ToLowerInvariant();
            a.City = vm.City?.Trim();
            a.Domicile = vm.Domicile?.Trim();
            if (!string.IsNullOrWhiteSpace(vm.Address)) a.Address = vm.Address.Trim();
            a.PreviousQualification = vm.PreviousQualification?.Trim();
            a.PreviousInstitution = vm.PreviousInstitution?.Trim();
            a.BoardOrUniversity = vm.BoardOrUniversity?.Trim();
            a.PassingYear = vm.PassingYear;
            a.PreviousRollNo = vm.PreviousRollNo?.Trim();
            a.TotalMarks = vm.TotalMarks;
            a.ObtainedMarks = vm.ObtainedMarks;
            a.PreviousPercentage = computedPct;

            foreach (var (docType, file) in uploads)
            {
                if (docType != AdmissionDocumentType.Other)
                {
                    foreach (var oldDoc in a.Documents.Where(d => d.DocumentType == docType))
                        oldDoc.IsDeleted = true;
                }
                await SavePhysicalDocumentAsync(a.Id, docType, file, createdFiles);
            }

            var prevStatus = a.Status;
            a.Status = AdmissionStatus.UnderReview;
            a.CorrectionSubmittedAt = DateTime.UtcNow;

            _db.AdmissionStatusHistories.Add(new AdmissionStatusHistory
            {
                AdmissionId = a.Id,
                FromStatus = prevStatus,
                ToStatus = AdmissionStatus.UnderReview,
                Action = "CorrectionResubmitted",
                Notes = string.IsNullOrWhiteSpace(vm.ApplicantNote)
                    ? $"Applicant submitted corrections with {uploads.Count} updated document(s)."
                    : vm.ApplicantNote.Trim(),
                ChangedByName = a.ApplicantName,
                ChangedByRole = "Applicant",
                ChangedAt = DateTime.UtcNow
            });

            _db.Notifications.Add(new Notification
            {
                Role = Roles.Admin,
                Title = $"Corrections Submitted: {a.ApplicationNo}",
                Message = $"{a.ApplicantName} resubmitted corrected admission details/documents for review.",
                Url = $"/Admin/Admissions/Details/{a.Id}"
            });

            _db.AuditLogs.Add(new AuditLog
            {
                UserName = a.ApplicantName,
                Action = "AdmissionCorrectionResubmitted",
                Entity = "Admission",
                Details = $"{a.ApplicationNo} resubmitted after correction request ({uploads.Count} updated docs)"
            });

            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return new AdmissionServiceResult(true, null, await GetDetailsByIdAsync(a.Id));
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            _db.ChangeTracker.Clear();
            CleanupCreatedFiles(createdFiles);
            _logger.LogError(ex, "Failed submitting corrections for {AppNo}", vm.ApplicationNo);
            return new AdmissionServiceResult(false, "Could not save your corrections. Please try again.");
        }
    }

    public async Task<AdmissionServiceResult> MarkUnderReviewAsync(int id, string? notes, string userId, string userName)
    {
        var a = await _db.Admissions.FindAsync(id);
        if (a == null) return new AdmissionServiceResult(false, "Application not found.");
        if (a.Status is AdmissionStatus.Approved or AdmissionStatus.Enrolled)
            return new AdmissionServiceResult(false, $"Cannot move an {StatusLabel(a.Status)} application back to Under Review.");

        var prev = a.Status;
        a.Status = AdmissionStatus.UnderReview;
        a.ReviewedByUserId = userId;
        a.ReviewedByName = userName;
        a.ReviewedAt = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(notes)) a.AdminNotes = notes.Trim();
        if (prev == AdmissionStatus.Rejected) a.RejectionReason = null;

        _db.AdmissionStatusHistories.Add(new AdmissionStatusHistory
        {
            AdmissionId = a.Id,
            FromStatus = prev,
            ToStatus = AdmissionStatus.UnderReview,
            Action = prev == AdmissionStatus.Rejected ? "ReopenedForReview" : "MarkedUnderReview",
            Notes = string.IsNullOrWhiteSpace(notes) ? "Application moved to Under Review." : notes.Trim(),
            ChangedByUserId = userId,
            ChangedByName = userName,
            ChangedByRole = Roles.Admin,
            ChangedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        await _audit.LogAsync("AdmissionUnderReview", "Admission", $"{a.ApplicationNo}: {prev} -> UnderReview", userName);
        return new AdmissionServiceResult(true, null, a);
    }

    public async Task<AdmissionServiceResult> RequestCorrectionsAsync(int id, string correctionNotes, string userId, string userName)
    {
        if (string.IsNullOrWhiteSpace(correctionNotes))
            return new AdmissionServiceResult(false, "Please specify what corrections or missing documents are required.");

        var a = await _db.Admissions.FindAsync(id);
        if (a == null) return new AdmissionServiceResult(false, "Application not found.");
        if (a.Status is AdmissionStatus.Approved or AdmissionStatus.Enrolled or AdmissionStatus.Rejected)
            return new AdmissionServiceResult(false, $"Cannot request corrections when application is {StatusLabel(a.Status)}.");

        var prev = a.Status;
        a.Status = AdmissionStatus.CorrectionRequested;
        a.CorrectionNotes = correctionNotes.Trim();
        a.Remarks = correctionNotes.Trim();
        a.ReviewedByUserId = userId;
        a.ReviewedByName = userName;
        a.ReviewedAt = DateTime.UtcNow;

        _db.AdmissionStatusHistories.Add(new AdmissionStatusHistory
        {
            AdmissionId = a.Id,
            FromStatus = prev,
            ToStatus = AdmissionStatus.CorrectionRequested,
            Action = "CorrectionRequested",
            Notes = a.CorrectionNotes,
            ChangedByUserId = userId,
            ChangedByName = userName,
            ChangedByRole = Roles.Admin,
            ChangedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        await _audit.LogAsync("AdmissionCorrectionRequested", "Admission", $"{a.ApplicationNo}: {a.CorrectionNotes}", userName);
        return new AdmissionServiceResult(true, null, a);
    }

    public async Task<AdmissionServiceResult> ApproveOnlyAsync(int id, string? adminNotes, string userId, string userName)
    {
        var a = await _db.Admissions.Include(x => x.Course).FirstOrDefaultAsync(x => x.Id == id);
        if (a == null) return new AdmissionServiceResult(false, "Application not found.");
        if (a.Status is not (AdmissionStatus.Pending or AdmissionStatus.UnderReview or AdmissionStatus.CorrectionRequested))
            return new AdmissionServiceResult(false, $"Only Pending, Under Review, or Correction Requested applications can be approved (current: {StatusLabel(a.Status)}).");
        if (a.StudentId != null)
            return new AdmissionServiceResult(false, "This application is already linked to a student record.");

        var deptIdForDup = a.DepartmentId ?? a.Course?.DepartmentId ?? 0;
        var dupErr = await CheckDuplicatesAsync(a.NormalizedCnic, a.Email, a.ApplicantName, a.FatherName, a.DateOfBirth, deptIdForDup, a.AcademicSessionId, a.Id);
        if (dupErr != null)
            return new AdmissionServiceResult(false, dupErr);

        var prev = a.Status;
        a.Status = AdmissionStatus.Approved;
        a.VerificationStatus = ApplicationVerificationStatus.Verified;
        if (a.MeritLifecycleStatus is MeritEntryStatus.Applied or MeritEntryStatus.UnderVerification)
            a.MeritLifecycleStatus = MeritEntryStatus.Verified;
        a.ApprovedByUserId = userId;
        a.ApprovedByName = userName;
        a.ApprovedAt = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(adminNotes)) a.AdminNotes = adminNotes.Trim();

        _db.AdmissionStatusHistories.Add(new AdmissionStatusHistory
        {
            AdmissionId = a.Id,
            FromStatus = prev,
            ToStatus = AdmissionStatus.Approved,
            Action = "Approved",
            Notes = string.IsNullOrWhiteSpace(adminNotes) ? "Application approved and cleared for student enrollment." : adminNotes.Trim(),
            ChangedByUserId = userId,
            ChangedByName = userName,
            ChangedByRole = Roles.Admin,
            ChangedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        await _audit.LogAsync("AdmissionApproved", "Admission", $"{a.ApplicationNo} ({a.ApplicantName}) approved by {userName}", userName);

        if (!string.IsNullOrWhiteSpace(a.Email))
        {
            try
            {
                var trackLink = $"/Admissions/Track?appNo={a.ApplicationNo}&token={a.TrackingId}";
                var emailBody =
                    $"Dear {a.ApplicantName},\n\n" +
                    $"We are pleased to inform you that your admission application ({a.ApplicationNo}) has been APPROVED by Government Degree College Madyan, Swat.\n\n" +
                    $"Program: {a.Course?.Name ?? "Selected Program"}\n" +
                    $"Application ID: {a.ApplicationNo}\n" +
                    $"Tracking ID: {a.TrackingId}\n\n" +
                    $"You can track your application status at any time here:\n{trackLink}\n\n" +
                    $"Regards,\nAdmissions Committee — GDC Madyan, Swat";
                var waBody = $"*GDC Madyan Admissions*\nDear {a.ApplicantName}, your application *{a.ApplicationNo}* has been APPROVED! Track status: {a.TrackingId}";
                await _notif.DispatchAsync("AdmissionApproved", a, $"Admission Application Approved — {a.ApplicationNo}", emailBody, waBody);
            }
            catch { }
        }

        return new AdmissionServiceResult(true, null, a);
    }

    public async Task<AdmissionServiceResult> VerifyApplicationStatusAsync(int id, ApplicationVerificationStatus verificationStatus, string? notes, string userId, string userName)
    {
        var a = await _db.Admissions.Include(x => x.Course).Include(x => x.Department).FirstOrDefaultAsync(x => x.Id == id);
        if (a == null) return new AdmissionServiceResult(false, "Application not found.");
        if (a.Status == AdmissionStatus.Enrolled)
            return new AdmissionServiceResult(false, "Enrolled applications cannot change verification status.");

        var prevVer = a.VerificationStatus;
        var prevStatus = a.Status;
        a.VerificationStatus = verificationStatus;
        a.ReviewedByUserId = userId;
        a.ReviewedByName = userName;
        a.ReviewedAt = DateTime.UtcNow;

        if (verificationStatus == ApplicationVerificationStatus.Verified)
        {
            a.IsIncomplete = false;
            if (a.MeritLifecycleStatus is MeritEntryStatus.Applied or MeritEntryStatus.UnderVerification)
                a.MeritLifecycleStatus = MeritEntryStatus.Verified;
            if (a.Status is AdmissionStatus.Pending or AdmissionStatus.CorrectionRequested or AdmissionStatus.UnderReview)
                a.Status = AdmissionStatus.UnderReview;
        }
        else if (verificationStatus == ApplicationVerificationStatus.UnderVerification)
        {
            a.IsIncomplete = false;
            a.MeritLifecycleStatus = MeritEntryStatus.UnderVerification;
            if (a.Status == AdmissionStatus.Pending) a.Status = AdmissionStatus.UnderReview;
        }
        else if (verificationStatus == ApplicationVerificationStatus.Incomplete)
        {
            a.IsIncomplete = true;
            a.CorrectionNotes = string.IsNullOrWhiteSpace(notes) ? "Missing or unclear required documents. Please upload via the tracking portal." : notes.Trim();
            a.Status = AdmissionStatus.CorrectionRequested;
        }
        else if (verificationStatus == ApplicationVerificationStatus.Rejected)
        {
            a.Status = AdmissionStatus.Rejected;
            a.MeritLifecycleStatus = MeritEntryStatus.Rejected;
            a.RejectionReason = string.IsNullOrWhiteSpace(notes) ? "Rejected during application verification." : notes.Trim();
            a.IsDeleted = true;
            a.DeletedAt = DateTime.UtcNow;
        }

        _db.AdmissionStatusHistories.Add(new AdmissionStatusHistory
        {
            AdmissionId = a.Id,
            FromStatus = prevStatus,
            ToStatus = a.Status,
            Action = $"Verification: {verificationStatus}",
            Notes = notes?.Trim(),
            ChangedByUserId = userId,
            ChangedByName = userName,
            ChangedByRole = Roles.Admin,
            ChangedAt = DateTime.UtcNow
        });

        _db.AdmissionAuditLogs.Add(new AdmissionAuditLog
        {
            EntityType = "Admission",
            EntityId = a.Id,
            TrackingId = a.TrackingId,
            ApplicationNo = a.ApplicationNo,
            Action = "VerificationUpdated",
            PreviousValue = prevVer.ToString(),
            UpdatedValue = verificationStatus.ToString(),
            PerformedByUserId = userId,
            PerformedByName = userName,
            Details = notes?.Trim()
        });

        await _db.SaveChangesAsync();

        try
        {
            if (verificationStatus == ApplicationVerificationStatus.Verified)
            {
                await _notif.DispatchAsync("ApplicationVerified", a,
                    $"Application Verified — {a.ApplicationNo}",
                    $"Dear {a.ApplicantName},\n\nYour application {a.ApplicationNo} (Tracking: {a.TrackingId}) for {a.Course?.Name ?? a.Department?.Name} has been VERIFIED and is eligible for merit list consideration.\n\nRegards,\nAdmissions Office — GDC Madyan",
                    $"*GDC Madyan Admissions*\nDear {a.ApplicantName}, your application *{a.ApplicationNo}* (Tracking: *{a.TrackingId}*) has been *VERIFIED* for Merit List processing.");
            }
            else if (verificationStatus == ApplicationVerificationStatus.Incomplete)
            {
                await _notif.DispatchAsync("MissingDocuments", a,
                    $"Action Required: Missing Documents — {a.ApplicationNo}",
                    $"Dear {a.ApplicantName},\n\nYour application {a.ApplicationNo} (Tracking: {a.TrackingId}) requires document updates:\n{a.CorrectionNotes}\n\nPlease upload the required documents at /Admissions/Track.\n\nRegards,\nAdmissions Office — GDC Madyan",
                    $"*GDC Madyan Admissions*\nDear {a.ApplicantName}, documents missing/incomplete for *{a.ApplicationNo}*:\n{a.CorrectionNotes}\nUpload updates via /Admissions/Track.");
            }
            else if (verificationStatus == ApplicationVerificationStatus.Rejected)
            {
                await _notif.DispatchAsync("ApplicationRejected", a,
                    $"Admission Application Status — {a.ApplicationNo}",
                    $"Dear {a.ApplicantName},\n\nWe regret to inform you that your application {a.ApplicationNo} was not accepted.\nReason: {a.RejectionReason}\n\nRegards,\nAdmissions Office — GDC Madyan",
                    $"*GDC Madyan Admissions*\nApplication *{a.ApplicationNo}* status: Rejected. Reason: {a.RejectionReason}");
            }
        }
        catch { }

        return new AdmissionServiceResult(true, null, a);
    }

    public async Task<AdmissionServiceResult> RejectAsync(int id, string rejectionReason, string userId, string userName)
    {
        if (string.IsNullOrWhiteSpace(rejectionReason))
            return new AdmissionServiceResult(false, "Please provide a reason for rejecting this application.");

        var a = await _db.Admissions.FindAsync(id);
        if (a == null) return new AdmissionServiceResult(false, "Application not found.");
        if (a.Status == AdmissionStatus.Enrolled || a.StudentId != null)
            return new AdmissionServiceResult(false, "An enrolled application with a registered student record cannot be rejected.");
        if (a.Status == AdmissionStatus.Rejected)
            return new AdmissionServiceResult(false, "Application is already rejected.");

        var prev = a.Status;
        a.Status = AdmissionStatus.Rejected;
        a.MeritLifecycleStatus = MeritEntryStatus.Rejected;
        a.RejectionReason = rejectionReason.Trim();
        a.Remarks = rejectionReason.Trim();
        a.ReviewedByUserId = userId;
        a.ReviewedByName = userName;
        a.ReviewedAt = DateTime.UtcNow;
        a.IsDeleted = true;
        a.DeletedAt = DateTime.UtcNow;

        _db.AdmissionStatusHistories.Add(new AdmissionStatusHistory
        {
            AdmissionId = a.Id,
            FromStatus = prev,
            ToStatus = AdmissionStatus.Rejected,
            Action = "Rejected",
            Notes = a.RejectionReason,
            ChangedByUserId = userId,
            ChangedByName = userName,
            ChangedByRole = Roles.Admin,
            ChangedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        await _audit.LogAsync("AdmissionRejected", "Admission", $"{a.ApplicationNo} ({a.ApplicantName}) rejected: {a.RejectionReason}", userName);

        try
        {
            await _notif.DispatchAsync("ApplicationRejected", a,
                $"Admission Application Status — {a.ApplicationNo}",
                $"Dear {a.ApplicantName},\n\nWe regret to inform you that your application {a.ApplicationNo} was not accepted.\nReason: {a.RejectionReason}\n\nRegards,\nAdmissions Office — GDC Madyan",
                $"*GDC Madyan Admissions*\nApplication *{a.ApplicationNo}* status: Rejected. Reason: {a.RejectionReason}");
        }
        catch { }

        return new AdmissionServiceResult(true, null, a);
    }

    public async Task<AdmissionServiceResult> ToggleDocumentVerifiedAsync(int admissionId, int documentId, bool verified, string? note, string userName)
    {
        var doc = await _db.AdmissionDocuments.Include(d => d.Admission).FirstOrDefaultAsync(d => d.Id == documentId && d.AdmissionId == admissionId);
        if (doc == null) return new AdmissionServiceResult(false, "Document not found.");
        doc.IsVerified = verified;
        doc.VerifiedByName = verified ? userName : null;
        doc.VerifiedAt = verified ? DateTime.UtcNow : null;
        if (note != null) doc.ReviewNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        await _db.SaveChangesAsync();
        await _audit.LogAsync("AdmissionDocumentReviewed", "AdmissionDocument", $"{doc.Admission?.ApplicationNo} {doc.DocumentType} Verified={verified}", userName);
        return new AdmissionServiceResult(true);
    }

    public async Task<AdmissionServiceResult> EnrollApprovedApplicationAsync(AdminEnrollInputVm input, string adminUserId, string adminUserName)
    {
        var preCheck = await _db.Admissions.AsNoTracking().FirstOrDefaultAsync(a => a.Id == input.AdmissionId);
        if (preCheck == null)
            return new AdmissionServiceResult(false, "Admission application not found.");
        if (preCheck.StudentId != null || preCheck.Status == AdmissionStatus.Enrolled)
            return new AdmissionServiceResult(false, "A registered student record already exists for this application.");

        // Guard: One person = One department enrollment per admission session policy
        var appCnic = preCheck.NormalizedCnic;
        var appTrk = preCheck.TrackingId;
        var alreadyEnrolledInSession = await _db.Admissions.AsNoTracking()
            .Include(x => x.Department)
            .Include(x => x.Course)
            .FirstOrDefaultAsync(other =>
                other.Id != preCheck.Id &&
                other.Status == AdmissionStatus.Enrolled &&
                ((!string.IsNullOrEmpty(appCnic) && other.NormalizedCnic == appCnic) ||
                 (!string.IsNullOrEmpty(appTrk) && other.TrackingId == appTrk)) &&
                (preCheck.AdmissionSessionCycleId != null ? other.AdmissionSessionCycleId == preCheck.AdmissionSessionCycleId : other.AcademicSessionId == preCheck.AcademicSessionId));

        if (alreadyEnrolledInSession != null)
        {
            var enrolledDeptName = alreadyEnrolledInSession.Department?.Name ?? alreadyEnrolledInSession.Course?.Name ?? "another department";
            return new AdmissionServiceResult(false, $"This applicant is already enrolled in {enrolledDeptName} (Application: {alreadyEnrolledInSession.ApplicationNo}) for this admission session. Under College Admission Policy, an applicant can only be enrolled in one department per session.");
        }

        if (!input.ApproveAndEnroll)
        {
            if (preCheck.Status != AdmissionStatus.Approved)
                return new AdmissionServiceResult(false, $"Only approved applications can be converted into registered students (current status: {StatusLabel(preCheck.Status)}).");
        }
        else if (preCheck.Status is not (AdmissionStatus.Pending or AdmissionStatus.UnderReview or AdmissionStatus.CorrectionRequested or AdmissionStatus.Approved))
        {
            return new AdmissionServiceResult(false, $"Application in status '{StatusLabel(preCheck.Status)}' cannot be approved and enrolled.");
        }

        if (!string.IsNullOrWhiteSpace(input.CustomPassword))
        {
            var pw = input.CustomPassword;
            if (pw.Length < 8 || !pw.Any(char.IsUpper) || !pw.Any(char.IsLower) || !pw.Any(char.IsDigit))
                return new AdmissionServiceResult(false, "Custom password must be at least 8 characters and include uppercase, lowercase, and a digit.");
        }

        string? copiedPublicPhotoDiskPath = null;
        ApplicationUser? newlyCreatedUser = null;
        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var a = await _db.Admissions
                .Include(x => x.Department)
                .Include(x => x.Course!).ThenInclude(c => c.Department)
                .Include(x => x.Documents)
                .FirstOrDefaultAsync(x => x.Id == input.AdmissionId);
            if (a == null)
            {
                await tx.RollbackAsync();
                return new AdmissionServiceResult(false, "Application not found.");
            }
            if (a.StudentId != null || a.Status == AdmissionStatus.Enrolled)
            {
                await tx.RollbackAsync();
                return new AdmissionServiceResult(false, "A registered student record already exists for this application.");
            }
            if (!input.ApproveAndEnroll && a.Status != AdmissionStatus.Approved)
            {
                await tx.RollbackAsync();
                return new AdmissionServiceResult(false, "Only approved applications can be converted into registered students.");
            }

            var deptId = a.DepartmentId ?? a.Course?.DepartmentId ?? 0;
            var dept = await _db.Departments.FirstOrDefaultAsync(d => d.Id == deptId);
            if (dept == null)
            {
                await tx.RollbackAsync();
                return new AdmissionServiceResult(false, "Application department was not found.");
            }

            Course? course = null;
            if (input.CourseId.HasValue)
            {
                course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == input.CourseId.Value && c.DepartmentId == dept.Id);
                if (course == null)
                {
                    await tx.RollbackAsync();
                    return new AdmissionServiceResult(false, "Selected program does not belong to the applicant's department.");
                }
            }
            else if (a.CourseId.HasValue)
            {
                course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == a.CourseId.Value && c.DepartmentId == dept.Id);
            }
            course ??= await _db.Courses
                .Where(c => c.DepartmentId == dept.Id)
                .OrderByDescending(c => c.DurationYears)
                .ThenBy(c => c.Id)
                .FirstOrDefaultAsync();
            if (course == null)
            {
                var cleanCode = new string(dept.Code.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
                if (string.IsNullOrEmpty(cleanCode)) cleanCode = $"D{dept.Id}";
                var baseCode = ("BS" + cleanCode);
                if (baseCode.Length > 16) baseCode = baseCode[..16];
                var candidateCode = baseCode;
                int suffix = 1;
                while (await _db.Courses.IgnoreQueryFilters().AnyAsync(c => c.Code == candidateCode))
                {
                    candidateCode = $"{baseCode[..Math.Min(baseCode.Length, 14)]}{suffix++}";
                }
                course = new Course
                {
                    Name = $"BS {dept.Name}",
                    Code = candidateCode,
                    DepartmentId = dept.Id,
                    DurationYears = 4,
                    Description = $"Default academic program for Department of {dept.Name}."
                };
                _db.Courses.Add(course);
                await _db.SaveChangesAsync();
            }
            var semester = await _db.Semesters.FirstOrDefaultAsync(s => s.Id == input.SemesterId);
            if (semester == null)
            {
                await tx.RollbackAsync();
                return new AdmissionServiceResult(false, "Selected semester was not found.");
            }
            var session = await _db.AcademicSessions.FirstOrDefaultAsync(s => s.Id == input.AcademicSessionId);
            if (session == null)
            {
                await tx.RollbackAsync();
                return new AdmissionServiceResult(false, "Selected academic session was not found.");
            }
            Section? section = null;
            if (input.SectionId.HasValue)
            {
                section = await _db.Sections.FirstOrDefaultAsync(s => s.Id == input.SectionId.Value && s.DepartmentId == deptId);
                if (section == null)
                {
                    await tx.RollbackAsync();
                    return new AdmissionServiceResult(false, "Selected section does not belong to the program's department.");
                }
            }

            // Guard: One person = One department enrollment per admission session policy
            var applicantCnic = a.NormalizedCnic;
            var applicantTrackingId = a.TrackingId;
            var txAlreadyEnrolledInSession = await _db.Admissions
                .Include(x => x.Department)
                .Include(x => x.Course)
                .FirstOrDefaultAsync(other =>
                    other.Id != a.Id &&
                    other.Status == AdmissionStatus.Enrolled &&
                    ((!string.IsNullOrEmpty(applicantCnic) && other.NormalizedCnic == applicantCnic) ||
                     (!string.IsNullOrEmpty(applicantTrackingId) && other.TrackingId == applicantTrackingId)) &&
                    (a.AdmissionSessionCycleId != null ? other.AdmissionSessionCycleId == a.AdmissionSessionCycleId : other.AcademicSessionId == a.AcademicSessionId));

            if (txAlreadyEnrolledInSession != null)
            {
                await tx.RollbackAsync();
                var enrolledDeptName = txAlreadyEnrolledInSession.Department?.Name ?? txAlreadyEnrolledInSession.Course?.Name ?? "another department";
                return new AdmissionServiceResult(false, $"This applicant is already enrolled in {enrolledDeptName} (Application: {txAlreadyEnrolledInSession.ApplicationNo}) for this admission session. Under College Admission Policy, an applicant can only be enrolled in one department per session.");
            }

            // 1. Identify applicant by CNIC or RegistrationNo to check if an enrolled Student record already exists
            Student? existingStudent = null;
            if (!string.IsNullOrEmpty(a.NormalizedCnic))
            {
                var candidates = await _db.Students
                    .Include(s => s.User)
                    .Where(s => !s.IsDeleted && s.Cnic != null && s.Cnic != "")
                    .ToListAsync();
                existingStudent = candidates.FirstOrDefault(s => NormalizeCnic(s.Cnic) == a.NormalizedCnic);
            }
            if (existingStudent == null && !string.IsNullOrWhiteSpace(a.RegistrationNo))
            {
                existingStudent = await _db.Students
                    .Include(s => s.User)
                    .FirstOrDefaultAsync(s => !s.IsDeleted && s.RegistrationNo == a.RegistrationNo.Trim());
            }

            var validAdminUserId = !string.IsNullOrWhiteSpace(adminUserId) && await _db.Users.AnyAsync(u => u.Id == adminUserId) ? adminUserId : null;
            Student student;
            string regNo;
            string studentUniqueId;
            ApplicationUser appUser;
            string? initialPassword;

            if (existingStudent != null)
            {
                // Applicant is ALREADY an enrolled student in the college (Multi-Department or re-admission)
                // Check if they are already enrolled in the exact same department & program
                if (existingStudent.DepartmentId == dept.Id && existingStudent.CourseId == course.Id)
                {
                    var alreadyEnrolledSame = await _db.Admissions.AnyAsync(other =>
                        other.Id != a.Id && other.StudentId == existingStudent.Id && other.DepartmentId == dept.Id && other.CourseId == course.Id && other.Status == AdmissionStatus.Enrolled);
                    if (alreadyEnrolledSame)
                    {
                        await tx.RollbackAsync();
                        return new AdmissionServiceResult(false, $"Duplicate student prevented: {existingStudent.RegistrationNo} ({existingStudent.FullName}) is already enrolled in {dept.Name} - {course.Name}.");
                    }
                }

                student = existingStudent;
                regNo = student.RegistrationNo!;
                studentUniqueId = student.StudentUniqueId ?? student.RegistrationNo!;

                // Locate existing Identity user for this student
                var fetchedUser = existingStudent.User ?? (existingStudent.UserId != null ? await _users.FindByIdAsync(existingStudent.UserId) : null);
                if (fetchedUser == null)
                {
                    // Existing student was somehow missing an Identity user; provision one for this student
                    initialPassword = string.IsNullOrWhiteSpace(input.CustomPassword) ? GenerateSecureTemporaryPassword() : input.CustomPassword.Trim();
                    var desiredEmail = string.IsNullOrWhiteSpace(a.Email) ? $"{regNo.ToLowerInvariant()}@gdcmadyan.edu.pk" : a.Email.Trim().ToLowerInvariant();
                    var normEmail = desiredEmail.ToUpperInvariant();
                    if (await _db.Users.AnyAsync(u => u.NormalizedEmail == normEmail))
                        desiredEmail = $"{regNo.ToLowerInvariant()}@student.gdcmadyan.edu.pk";

                    appUser = new ApplicationUser
                    {
                        UserName = regNo,
                        Email = desiredEmail,
                        FullName = student.FullName,
                        PhoneNumber = student.Phone ?? a.Phone,
                        EmailConfirmed = true,
                        PhoneNumberConfirmed = true,
                        IsActive = true,
                        IsApproved = true,
                        RequestedRole = Roles.Student,
                        ApprovedAt = DateTime.UtcNow,
                        ApprovedByUserId = validAdminUserId,
                        CreatedAt = DateTime.UtcNow
                    };
                    var userResult = await _users.CreateAsync(appUser, initialPassword);
                    if (!userResult.Succeeded)
                        throw new InvalidOperationException("Student login account creation failed: " + string.Join("; ", userResult.Errors.Select(e => e.Description)));

                    var roleResult = await _users.AddToRoleAsync(appUser, Roles.Student);
                    if (!roleResult.Succeeded)
                        throw new InvalidOperationException("Student role assignment failed: " + string.Join("; ", roleResult.Errors.Select(e => e.Description)));

                    newlyCreatedUser = appUser;
                    student.UserId = appUser.Id;
                    await _db.SaveChangesAsync();
                }
                else
                {
                    appUser = fetchedUser;
                    if (!string.IsNullOrWhiteSpace(input.CustomPassword))
                    {
                        initialPassword = input.CustomPassword.Trim();
                        var resetToken = await _users.GeneratePasswordResetTokenAsync(appUser);
                        await _users.ResetPasswordAsync(appUser, resetToken, initialPassword);
                    }
                    else
                    {
                        initialPassword = null;
                    }

                    if (!await _users.IsInRoleAsync(appUser, Roles.Student))
                    {
                        await _users.AddToRoleAsync(appUser, Roles.Student);
                    }
                }
            }
            else
            {
                // New Student Person: Must receive their own unique Identity user and their own unique Student record.
                var rollNo = string.IsNullOrWhiteSpace(input.RollNo) ? null : input.RollNo.Trim();
                if (rollNo != null && await _db.Students.AnyAsync(s => s.RollNo == rollNo))
                {
                    await tx.RollbackAsync();
                    return new AdmissionServiceResult(false, $"Roll No '{rollNo}' is already assigned to another student.");
                }

                regNo = await _numbers.NextRegistrationNoAsync();
                while (await _users.FindByNameAsync(regNo) != null || await _db.Students.AnyAsync(s => s.RegistrationNo == regNo))
                {
                    var suffix = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
                    regNo = $"{regNo}-{suffix}";
                }

                studentUniqueId = await _ids.GenerateStudentUniqueIdAsync();
                while (await _db.Students.AnyAsync(s => s.StudentUniqueId == studentUniqueId))
                {
                    studentUniqueId = await _ids.GenerateStudentUniqueIdAsync();
                }

                string? publicPhotoUrl = null;
                var photoDoc = a.Documents.OrderByDescending(d => d.Id).FirstOrDefault(d => d.DocumentType == AdmissionDocumentType.Photo);
                if (photoDoc != null)
                {
                    var srcPath = ResolvePhysicalPath(photoDoc.RelativeStoragePath);
                    if (srcPath != null && File.Exists(srcPath))
                    {
                        var ext = Path.GetExtension(photoDoc.StoredFileName).ToLowerInvariant();
                        var dstDir = Path.Combine(_env.WebRootPath, "uploads", "student");
                        Directory.CreateDirectory(dstDir);
                        var dstName = $"{Guid.NewGuid():N}{ext}";
                        copiedPublicPhotoDiskPath = Path.Combine(dstDir, dstName);
                        File.Copy(srcPath, copiedPublicPhotoDiskPath, overwrite: false);
                        publicPhotoUrl = $"/uploads/student/{dstName}";
                    }
                }
                var firstOtherDoc = a.Documents.OrderBy(d => d.Id).FirstOrDefault(d => d.DocumentType != AdmissionDocumentType.Photo);

                initialPassword = string.IsNullOrWhiteSpace(input.CustomPassword) ? GenerateSecureTemporaryPassword() : input.CustomPassword.Trim();

                var desiredEmail = string.IsNullOrWhiteSpace(a.Email) ? $"{regNo.ToLowerInvariant()}@gdcmadyan.edu.pk" : a.Email.Trim().ToLowerInvariant();
                var normEmail = desiredEmail.ToUpperInvariant();
                if (await _db.Users.AnyAsync(u => u.NormalizedEmail == normEmail))
                    desiredEmail = $"{regNo.ToLowerInvariant()}@student.gdcmadyan.edu.pk";

                appUser = new ApplicationUser
                {
                    UserName = regNo,
                    Email = desiredEmail,
                    FullName = a.ApplicantName,
                    PhoneNumber = a.Phone,
                    EmailConfirmed = true,
                    PhoneNumberConfirmed = true,
                    IsActive = true,
                    IsApproved = true,
                    RequestedRole = Roles.Student,
                    ApprovedAt = DateTime.UtcNow,
                    ApprovedByUserId = validAdminUserId,
                    CreatedAt = DateTime.UtcNow
                };
                var userResult = await _users.CreateAsync(appUser, initialPassword);
                if (!userResult.Succeeded)
                    throw new InvalidOperationException("Student login account creation failed: " + string.Join("; ", userResult.Errors.Select(e => e.Description)));

                var roleResult = await _users.AddToRoleAsync(appUser, Roles.Student);
                if (!roleResult.Succeeded)
                    throw new InvalidOperationException("Student role assignment failed: " + string.Join("; ", roleResult.Errors.Select(e => e.Description)));

                newlyCreatedUser = appUser;

                student = new Student
                {
                    UserId = appUser.Id,
                    StudentUniqueId = studentUniqueId,
                    AdmissionTrackingId = a.TrackingId,
                    RegistrationNo = regNo,
                    AdmissionRefNo = a.ApplicationNo,
                    RollNo = rollNo,
                    FullName = a.ApplicantName,
                    FatherName = a.FatherName,
                    Gender = a.Gender,
                    DateOfBirth = a.DateOfBirth,
                    Cnic = a.Cnic,
                    Phone = a.Phone,
                    Email = a.Email,
                    Address = a.Address,
                    DepartmentId = dept.Id,
                    CourseId = course.Id,
                    SemesterId = semester.Id,
                    SectionId = section?.Id,
                    AcademicSessionId = session.Id,
                    AdmissionDate = DateOnly.FromDateTime(DateTime.Today),
                    Status = PersonStatus.Active,
                    IsLegacyStudent = false,
                    Photo = publicPhotoUrl,
                    DocumentPath = firstOtherDoc != null ? $"/Admissions/Document/{firstOtherDoc.Id}" : null
                };
                _db.Students.Add(student);
                await _db.SaveChangesAsync();
            }

            var prevStatus = a.Status;
            if (input.ApproveAndEnroll && prevStatus != AdmissionStatus.Approved)
            {
                a.ApprovedByUserId = validAdminUserId;
                a.ApprovedByName = adminUserName;
                a.ApprovedAt = DateTime.UtcNow;
                _db.AdmissionStatusHistories.Add(new AdmissionStatusHistory
                {
                    AdmissionId = a.Id,
                    FromStatus = prevStatus,
                    ToStatus = AdmissionStatus.Approved,
                    Action = "Approved",
                    Notes = "Approved during direct enrollment.",
                    ChangedByUserId = validAdminUserId,
                    ChangedByName = adminUserName,
                    ChangedByRole = Roles.Admin,
                    ChangedAt = DateTime.UtcNow
                });
                prevStatus = AdmissionStatus.Approved;
            }

            a.DepartmentId = dept.Id;
            a.CourseId = course.Id;
            a.SemesterId = semester.Id;
            a.SectionId = section?.Id;
            a.AcademicSessionId = session.Id;
            a.StudentId = student.Id;
            a.RegistrationNo = regNo;
            a.InitialPortalPassword = initialPassword;
            a.CredentialsIssuedAt = string.IsNullOrEmpty(initialPassword) ? null : DateTime.UtcNow;
            a.CredentialShareToken = string.IsNullOrEmpty(initialPassword) ? null : GenerateTrackingToken();
            a.CredentialShareExpiresAt = string.IsNullOrEmpty(initialPassword) ? null : DateTime.UtcNow.AddMinutes(CredentialShareMinutes);
            a.Status = AdmissionStatus.Enrolled;
            a.VerificationStatus = ApplicationVerificationStatus.Verified;
            a.MeritLifecycleStatus = MeritEntryStatus.Enrolled;
            a.EnrolledAt = DateTime.UtcNow;
            if (!string.IsNullOrWhiteSpace(input.AdminNotes)) a.AdminNotes = input.AdminNotes.Trim();

            _db.AdmissionStatusHistories.Add(new AdmissionStatusHistory
            {
                AdmissionId = a.Id,
                FromStatus = prevStatus,
                ToStatus = AdmissionStatus.Enrolled,
                Action = "StudentEnrolled",
                Notes = $"Successfully enrolled. Student ID: {studentUniqueId}, Registration No: {regNo}. Portal account activated.",
                ChangedByUserId = validAdminUserId,
                ChangedByName = adminUserName,
                ChangedByRole = Roles.Admin,
                ChangedAt = DateTime.UtcNow
            });

            // Auto-close all other active/pending applications for this applicant in the same admission session
            var activeStatuses = new[]
            {
                AdmissionStatus.Pending,
                AdmissionStatus.UnderReview,
                AdmissionStatus.CorrectionRequested,
                AdmissionStatus.Approved
            };

            var siblingAppsToClose = await _db.Admissions
                .Include(s => s.Department)
                .Include(s => s.Course)
                .Where(s => s.Id != a.Id
                    && ((!string.IsNullOrEmpty(applicantCnic) && s.NormalizedCnic == applicantCnic) ||
                        (!string.IsNullOrEmpty(applicantTrackingId) && s.TrackingId == applicantTrackingId))
                    && (a.AdmissionSessionCycleId != null ? s.AdmissionSessionCycleId == a.AdmissionSessionCycleId : s.AcademicSessionId == a.AcademicSessionId)
                    && activeStatuses.Contains(s.Status))
                .ToListAsync();

            foreach (var sib in siblingAppsToClose)
            {
                var sibPrevStatus = sib.Status;
                sib.Status = AdmissionStatus.Rejected;
                sib.RejectionReason = "Already Enrolled in Another Department";
                sib.AdminNotes = $"Automatically closed: Applicant was enrolled in {dept.Name} - {course.Name} (Application: {a.ApplicationNo}).";
                sib.ReviewedAt = DateTime.UtcNow;
                sib.ReviewedByUserId = validAdminUserId;
                sib.ReviewedByName = adminUserName;

                _db.AdmissionStatusHistories.Add(new AdmissionStatusHistory
                {
                    AdmissionId = sib.Id,
                    FromStatus = sibPrevStatus,
                    ToStatus = AdmissionStatus.Rejected,
                    Action = "AutoClosedEnrolledElsewhere",
                    Notes = $"Application closed automatically: Applicant enrolled in {dept.Name} - {course.Name} (Application ID: {a.ApplicationNo}).",
                    ChangedByUserId = validAdminUserId,
                    ChangedByName = adminUserName,
                    ChangedByRole = Roles.Admin,
                    ChangedAt = DateTime.UtcNow
                });

                var sibMerits = await _db.MeritListEntries
                    .Where(m => m.AdmissionId == sib.Id && m.SelectionStatus != MeritEntryStatus.AdmissionCancelled)
                    .ToListAsync();
                foreach (var me in sibMerits)
                {
                    me.SelectionStatus = MeritEntryStatus.AdmissionCancelled;
                }

                var sibOffers = await _db.AdmissionOffers
                    .Where(o => o.AdmissionId == sib.Id && o.Status != AdmissionOfferStatus.Cancelled)
                    .ToListAsync();
                foreach (var ofr in sibOffers)
                {
                    ofr.Status = AdmissionOfferStatus.Cancelled;
                }
            }

            // Link any pre-enrollment Admission Fee Invoices to the newly created Student record
            var preInvoices = await _db.StudentFees.Where(f => f.AdmissionId == a.Id && f.StudentId == null).ToListAsync();
            foreach (var inv in preInvoices)
                inv.StudentId = student.Id;

            // Update any merit entries & offers for this application
            var entries = await _db.MeritListEntries.Where(m => m.AdmissionId == a.Id && m.SelectionStatus != MeritEntryStatus.AdmissionCancelled).ToListAsync();
            foreach (var me in entries) me.SelectionStatus = MeritEntryStatus.Enrolled;
            var offers = await _db.AdmissionOffers.Where(o => o.AdmissionId == a.Id && o.Status != AdmissionOfferStatus.Cancelled).ToListAsync();
            foreach (var ofr in offers)
                ofr.Status = AdmissionOfferStatus.Enrolled;
            _db.AdmissionAuditLogs.Add(new AdmissionAuditLog
            {
                EntityType = "Student",
                EntityId = student.Id,
                TrackingId = a.TrackingId,
                ApplicationNo = a.ApplicationNo,
                Action = "StudentEnrolled",
                UpdatedValue = $"StudentId={studentUniqueId}, RegNo={regNo}, Course={course.Code}, Dept={dept.Code}",
                PerformedByUserId = adminUserId,
                PerformedByName = adminUserName
            });

            // Auto-enroll into matching Course + Semester subjects
            int enrolledSubjectsCount = 0;
            if (input.AutoEnrollSubjects)
            {
                var subjects = await _db.Subjects
                    .Where(sub => sub.CourseId == course.Id && (sub.SemesterId == null || sub.SemesterId == semester.Id))
                    .ToListAsync();
                foreach (var sub in subjects)
                {
                    var already = await _db.Enrollments.AnyAsync(e =>
                        e.StudentId == student.Id && e.SubjectId == sub.Id && e.AcademicSessionId == session.Id);
                    if (!already)
                    {
                        _db.Enrollments.Add(new Enrollment
                        {
                            StudentId = student.Id,
                            SubjectId = sub.Id,
                            AcademicSessionId = session.Id,
                            EnrolledOn = DateOnly.FromDateTime(DateTime.Today)
                        });
                        enrolledSubjectsCount++;
                    }
                }
            }

            // Generate selected Fee Invoices
            int generatedInvoicesCount = 0;
            if (input.FeeStructureIds.Count > 0)
            {
                var feeIds = input.FeeStructureIds.Distinct().ToList();
                var feeStructures = await _db.FeeStructures.Where(fs => feeIds.Contains(fs.Id)).ToListAsync();
                var dueDate = DateOnly.FromDateTime(DateTime.Today.AddDays(30));
                foreach (var fs in feeStructures)
                {
                    var invNo = await _numbers.NextInvoiceNoAsync();
                    _db.StudentFees.Add(new StudentFee
                    {
                        InvoiceNo = invNo,
                        StudentId = student.Id,
                        FeeStructureId = fs.Id,
                        Amount = fs.Amount,
                        Discount = 0,
                        DueDate = dueDate,
                        Status = fs.Amount == 0 ? FeeStatus.Paid : FeeStatus.Unpaid,
                        Remarks = $"Admission fee ({a.ApplicationNo})"
                    });
                    await _db.SaveChangesAsync();
                    generatedInvoicesCount++;
                }
            }

            _db.AdmissionStatusHistories.Add(new AdmissionStatusHistory
            {
                AdmissionId = a.Id,
                FromStatus = prevStatus,
                ToStatus = AdmissionStatus.Enrolled,
                Action = "Enrolled",
                Notes = $"Registered as {regNo} in {dept.Name} / {course.Name} ({semester.Name}{(section != null ? ", " + section.Name : "")}). {enrolledSubjectsCount} subject(s) enrolled, {generatedInvoicesCount} fee invoice(s) generated.",
                ChangedByUserId = validAdminUserId,
                ChangedByName = adminUserName,
                ChangedByRole = Roles.Admin,
                ChangedAt = DateTime.UtcNow
            });

            _db.Notifications.Add(new Notification
            {
                UserId = appUser.Id,
                Category = "Admissions",
                Title = $"Welcome to {course.Name} ({regNo})",
                Message = $"Your admission ({a.ApplicationNo}) is complete. Registration No: {regNo}. Please change your temporary password from the top-right account menu.",
                Url = "/Student/Dashboard"
            });

            if (generatedInvoicesCount > 0)
            {
                _db.Notifications.Add(new Notification
                {
                    UserId = appUser.Id,
                    Category = "Fees",
                    Title = "Admission Fee Challan Issued",
                    Message = $"{generatedInvoicesCount} fee invoice(s) have been issued for your enrollment. View details in Fee Status.",
                    Url = "/Student/Fees"
                });
                _db.Notifications.Add(new Notification
                {
                    Role = Roles.Accountant,
                    Category = "Fees",
                    Title = $"New Student Fee Invoice: {regNo}",
                    Message = $"{student.FullName} ({regNo}) enrolled in {course.Name} with {generatedInvoicesCount} fee invoice(s).",
                    Url = $"/Accountant/StudentFees?StudentId={student.Id}"
                });
            }

            var hodUid = await _db.Departments
                .Where(d => d.Id == dept.Id && d.HodTeacher != null && d.HodTeacher.UserId != null)
                .Select(d => d.HodTeacher!.UserId)
                .FirstOrDefaultAsync();
            if (!string.IsNullOrEmpty(hodUid))
            {
                _db.Notifications.Add(new Notification
                {
                    UserId = hodUid,
                    Category = "Admissions",
                    Title = $"New Student Enrolled: {regNo}",
                    Message = $"{student.FullName} enrolled in {course.Name} ({semester.Name}) via Admission {a.ApplicationNo}.",
                    Url = "/HOD/Students"
                });
            }

            _db.AuditLogs.Add(new AuditLog
            {
                UserName = adminUserName,
                Action = "AdmissionStudentEnrolled",
                Entity = "Admission",
                Details = $"{a.ApplicationNo} -> Student #{student.Id} ({regNo}), Dept={dept.Code}, Course={course.Code}, Sem={semester.Name}, Subjects={enrolledSubjectsCount}, Invoices={generatedInvoicesCount}"
            });

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            if (!string.IsNullOrWhiteSpace(a.Email) || !string.IsNullOrWhiteSpace(a.Phone))
            {
                try
                {
                    var credPath = $"/Admissions/PortalCredentials?token={a.CredentialShareToken}";
                    var activatePath = $"/Account/ActivateAccount?token={a.CredentialShareToken}";
                    var emailBody =
                        $"Dear {student.FullName},\n\n" +
                        $"Congratulations! Your admission application ({a.ApplicationNo}, Tracking ID: {a.TrackingId}) at Government Degree College Madyan, Swat has been officially enrolled.\n\n" +
                        $"=== STUDENT PORTAL ACCOUNT ACTIVATION ===\n" +
                        $"Student ID: {student.StudentUniqueId}\n" +
                        $"Registered Email: {a.Email}\n" +
                        $"Registration No: {regNo}\n" +
                        $"Single-Use Account Activation Link: {activatePath}\n" +
                        $"(Click this link to create your password and activate your student portal account.)\n\n" +
                        $"Department: {dept.Name}\n" +
                        $"Academic Program: {course.Name}\n" +
                        $"Semester: {semester.Name}\n\n" +
                        $"Regards,\nAdmissions Office — GDC Madyan, Swat";
                    var waBody =
                        $"*GDC Madyan Admissions*\nCongratulations {student.FullName}! Your enrollment in *{course.Name}* ({semester.Name}) is CONFIRMED.\n" +
                        $"Student ID: *{student.StudentUniqueId}*\nReg No: *{regNo}*\nTracking ID: {a.TrackingId}\nApp ID: {a.ApplicationNo}";
                    await _notif.DispatchAsync("EnrollmentConfirmed", a,
                        $"Enrollment Confirmed & Portal Credentials — {regNo} ({a.ApplicationNo})",
                        emailBody, waBody);
                }
                catch { }
            }

            var credentials = new EnrolledCredentialsFlashVm
            {
                ApplicationNo = a.ApplicationNo,
                RegistrationNo = regNo,
                UserName = appUser.UserName ?? regNo,
                TemporaryPassword = initialPassword ?? "(Existing Student Account Active)",
                FullName = student.FullName,
                DepartmentName = dept.Name,
                CourseName = course.Name,
                SemesterName = semester.Name,
                EnrolledSubjectsCount = enrolledSubjectsCount,
                GeneratedInvoicesCount = generatedInvoicesCount
            };
            return new AdmissionServiceResult(true, null, await GetDetailsByIdAsync(a.Id), credentials);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            _db.ChangeTracker.Clear();
            if (newlyCreatedUser != null)
            {
                try
                {
                    await _users.DeleteAsync(newlyCreatedUser);
                }
                catch (Exception delEx)
                {
                    _logger.LogWarning(delEx, "Failed to clean up newly created Identity user {UserId} after enrollment failure", newlyCreatedUser.Id);
                }
            }
            if (copiedPublicPhotoDiskPath != null)
                CleanupCreatedFiles(new[] { copiedPublicPhotoDiskPath });
            _logger.LogError(ex, "Transaction rolled back while enrolling Admission {AdmissionId}", input.AdmissionId);
            try
            {
                await _audit.LogAsync("AdmissionEnrollmentFailed", "Admission", $"Admission #{input.AdmissionId} failed & rolled back: {ex.InnerException?.Message ?? ex.Message}", adminUserName);
            }
            catch { }
            return new AdmissionServiceResult(false, "Enrollment failed and all database changes were rolled back cleanly so you can retry: " + (ex.InnerException?.Message ?? ex.Message));
        }
    }

    public string? ResolvePhysicalPath(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return null;
        var rootFull = Path.GetFullPath(DocumentRoot);
        var target = Path.GetFullPath(Path.Combine(rootFull, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        if (!target.StartsWith(rootFull + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return null;
        return target;
    }

    /// <summary>Generates a fresh 10-minute credential share link for WhatsApp or Email delivery.</summary>
    public async Task<(bool Ok, string? Token, DateTime? ExpiresAt, Admission? Admission, string? Error)> IssueCredentialShareLinkAsync(int admissionId, string channel, string adminName)
    {
        var a = await _db.Admissions
            .Include(x => x.Student).ThenInclude(s => s!.Department)
            .Include(x => x.Student).ThenInclude(s => s!.Course)
            .FirstOrDefaultAsync(x => x.Id == admissionId);
        if (a == null) return (false, null, null, null, "Admission record not found.");
        if (a.Status != AdmissionStatus.Enrolled || a.Student == null)
            return (false, null, null, null, "Credentials can only be sent after the applicant is enrolled.");
        if (a.FirstPortalLoginAt != null || string.IsNullOrEmpty(a.InitialPortalPassword))
            return (false, null, null, null, "Student has already logged in or changed their password. Initial credentials are no longer available.");

        var now = DateTime.UtcNow;
        a.CredentialShareToken = GenerateTrackingToken();
        a.CredentialsIssuedAt = now;
        a.CredentialShareExpiresAt = now.AddMinutes(CredentialShareMinutes);
        a.UpdatedAt = now;
        await _db.SaveChangesAsync();

        await _audit.LogAsync("SendCredentialsLink", "Admission", $"{a.ApplicationNo} ({a.RegistrationNo}) 10-min credential link issued via {channel}", adminName);
        return (true, a.CredentialShareToken, a.CredentialShareExpiresAt, a, null);
    }

    /// <summary>Validates a 10-minute WhatsApp/Email credential link.</summary>
    public async Task<(Admission? Application, string State, string Message)> LookupCredentialShareAsync(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return (null, "invalid", "Invalid credential link.");

        var clean = token.Trim();
        var app = await _db.Admissions.AsNoTracking()
            .Include(a => a.Department)
            .Include(a => a.Course)
            .Include(a => a.Semester)
            .Include(a => a.Student)
            .FirstOrDefaultAsync(a => a.CredentialShareToken == clean);

        if (app == null)
            return (null, "invalid", "This credential link is invalid or has already been removed after login.");

        if (app.FirstPortalLoginAt != null || string.IsNullOrEmpty(app.InitialPortalPassword))
            return (app, "used", "You have already signed in to the Student Portal. For your security, these temporary credentials have been permanently removed.");

        if (app.CredentialShareExpiresAt == null || DateTime.UtcNow > app.CredentialShareExpiresAt.Value)
            return (app, "expired", "This WhatsApp/Email credential link has expired (valid for 10 minutes only). You can still view your credentials on the Applicant Status Tracker before your first login, or ask the Admission Office to send a new 10-minute link.");

        return (app, "valid", "Valid temporary credentials.");
    }

    public async Task<AdmissionStatsVm> GetStatsAsync(int? departmentId = null, int? sessionId = null, DateOnly? from = null, DateOnly? to = null)
    {
        await ExpireEnrolledApplicationsAsync();
        var q = _db.Admissions.AsNoTracking().AsQueryable();
        if (departmentId.HasValue) q = q.Where(a => a.DepartmentId == departmentId.Value || (a.Course != null && a.Course.DepartmentId == departmentId.Value));
        if (sessionId.HasValue) q = q.Where(a => a.AcademicSessionId == sessionId.Value);
        if (from.HasValue) q = q.Where(a => a.AppliedOn >= from.Value);
        if (to.HasValue) q = q.Where(a => a.AppliedOn <= to.Value);

        var counts = await q.GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync();

        int Get(AdmissionStatus s) => counts.FirstOrDefault(x => x.Status == s)?.Count ?? 0;
        var walkInCount = await q.CountAsync(a => a.IsWalkIn);
        var stats = new AdmissionStatsVm
        {
            Total = counts.Sum(x => x.Count),
            NewApplications = Get(AdmissionStatus.Pending),
            UnderReview = Get(AdmissionStatus.UnderReview),
            CorrectionRequested = Get(AdmissionStatus.CorrectionRequested),
            Approved = Get(AdmissionStatus.Approved),
            Rejected = await _db.Admissions.IgnoreQueryFilters().AsNoTracking()
                .CountAsync(a => a.Status == AdmissionStatus.Rejected
                    && (!departmentId.HasValue || a.DepartmentId == departmentId.Value || (a.Course != null && a.Course.DepartmentId == departmentId.Value))
                    && (!sessionId.HasValue || a.AcademicSessionId == sessionId.Value)
                    && (!from.HasValue || a.AppliedOn >= from.Value)
                    && (!to.HasValue || a.AppliedOn <= to.Value)),
            Enrolled = Get(AdmissionStatus.Enrolled),
            WalkInCount = walkInCount,
            OnlineCount = counts.Sum(x => x.Count) - walkInCount
        };
        return stats;
    }

    public async Task<int> GetRecycleBinCountAsync(int? forcedDepartmentId = null)
    {
        var q = _db.Admissions.IgnoreQueryFilters().AsNoTracking().Where(a => a.IsDeleted);
        if (forcedDepartmentId.HasValue)
            q = q.Where(a => a.DepartmentId == forcedDepartmentId.Value || (a.Course != null && a.Course.DepartmentId == forcedDepartmentId.Value));
        return await q.CountAsync();
    }

    public async Task<(List<Admission> Items, int TotalFiltered)> QueryAsync(AdminAdmissionFilterVm filter, int? forcedDepartmentId = null, int pageSize = 20)
    {
        await ExpireEnrolledApplicationsAsync();
        IQueryable<Admission> baseQ = filter.RecycleBin
            ? _db.Admissions.IgnoreQueryFilters().AsNoTracking().Where(a => a.IsDeleted)
            : _db.Admissions.AsNoTracking();
        var q = baseQ
            .Include(a => a.Department)
            .Include(a => a.Course!).ThenInclude(c => c.Department)
            .Include(a => a.AcademicSession)
            .Include(a => a.AdmissionSessionCycle)
            .Include(a => a.AdmissionCategory)
            .Include(a => a.Semester)
            .Include(a => a.Student)
            .AsQueryable();

        if (forcedDepartmentId.HasValue)
            q = q.Where(a => a.DepartmentId == forcedDepartmentId.Value || (a.Course != null && a.Course.DepartmentId == forcedDepartmentId.Value));
        else if (filter.DepartmentId.HasValue)
            q = q.Where(a => a.DepartmentId == filter.DepartmentId.Value || (a.Course != null && a.Course.DepartmentId == filter.DepartmentId.Value));

        if (filter.Status.HasValue) q = q.Where(a => a.Status == filter.Status.Value);
        if (filter.VerificationStatus.HasValue) q = q.Where(a => a.VerificationStatus == filter.VerificationStatus.Value);
        if (filter.AdmissionCategoryId.HasValue) q = q.Where(a => a.AdmissionCategoryId == filter.AdmissionCategoryId.Value);
        if (filter.AdmissionSessionCycleId.HasValue) q = q.Where(a => a.AdmissionSessionCycleId == filter.AdmissionSessionCycleId.Value);
        if (!string.IsNullOrWhiteSpace(filter.Category))
        {
            if (string.Equals(filter.Category, "walkin", StringComparison.OrdinalIgnoreCase))
                q = q.Where(a => a.IsWalkIn);
            else if (string.Equals(filter.Category, "online", StringComparison.OrdinalIgnoreCase))
                q = q.Where(a => !a.IsWalkIn);
        }
        if (filter.CourseId.HasValue) q = q.Where(a => a.CourseId == filter.CourseId.Value);
        if (filter.SessionId.HasValue) q = q.Where(a => a.AcademicSessionId == filter.SessionId.Value);
        if (filter.From.HasValue) q = q.Where(a => a.AppliedOn >= filter.From.Value);
        if (filter.To.HasValue) q = q.Where(a => a.AppliedOn <= filter.To.Value);

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            var term = filter.Q.Trim();
            var norm = NormalizeCnic(term);
            q = q.Where(a =>
                EF.Functions.ILike(a.ApplicationNo, $"%{term}%") ||
                (a.TrackingId != null && EF.Functions.ILike(a.TrackingId, $"%{term}%")) ||
                EF.Functions.ILike(a.ApplicantName, $"%{term}%") ||
                EF.Functions.ILike(a.FatherName, $"%{term}%") ||
                EF.Functions.ILike(a.Phone, $"%{term}%") ||
                (a.Email != null && EF.Functions.ILike(a.Email, $"%{term}%")) ||
                (a.Cnic != null && EF.Functions.ILike(a.Cnic, $"%{term}%")) ||
                (norm != null && a.NormalizedCnic != null && a.NormalizedCnic.Contains(norm)) ||
                (a.RegistrationNo != null && EF.Functions.ILike(a.RegistrationNo, $"%{term}%")));
        }

        var total = await q.CountAsync();
        var ordered = filter.RecycleBin
            ? q.OrderByDescending(a => a.DeletedAt ?? a.UpdatedAt ?? a.CreatedAt).ThenByDescending(a => a.Id)
            : q.OrderByDescending(a => a.Id);
        var items = await ordered
            .Skip((Math.Max(1, filter.Page) - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return (items, total);
    }

    public async Task<StudentIntegrationSummaryVm?> GetStudentSummaryAsync(int? studentId)
    {
        if (!studentId.HasValue) return null;
        var student = await _db.Students.AsNoTracking()
            .Include(s => s.Department)
            .Include(s => s.Course)
            .Include(s => s.Semester)
            .Include(s => s.Section)
            .Include(s => s.AcademicSession)
            .FirstOrDefaultAsync(s => s.Id == studentId.Value);
        if (student == null) return null;

        var user = student.UserId == null ? null : await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == student.UserId);
        var fees = await _db.StudentFees.AsNoTracking().Include(f => f.Payments).Where(f => f.StudentId == student.Id).ToListAsync();

        return new StudentIntegrationSummaryVm
        {
            Student = student,
            User = user,
            EnrollmentCount = await _db.Enrollments.CountAsync(e => e.StudentId == student.Id),
            FeeInvoiceCount = fees.Count,
            FeeBalance = fees.Sum(f => f.Balance),
            AttendanceCount = await _db.Attendances.CountAsync(a => a.StudentId == student.Id),
            ResultCount = await _db.Results.CountAsync(r => r.StudentId == student.Id)
        };
    }

    public async Task<AdmissionServiceResult> SoftDeletePendingAsync(int id, string userName)
    {
        var a = await _db.Admissions.FindAsync(id);
        if (a == null) return new AdmissionServiceResult(false, "Application not found.");
        if (a.Status == AdmissionStatus.Enrolled || a.StudentId != null)
            return new AdmissionServiceResult(false, "Enrolled applications linked to a student record cannot be deleted.");
        a.IsDeleted = true;
        a.DeletedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Delete", "Admission", $"{a.ApplicationNo} ({a.ApplicantName}) moved to Recycle Bin", userName);
        return new AdmissionServiceResult(true);
    }

    public async Task<AdmissionServiceResult> RestoreFromRecycleBinAsync(int id, string userId, string userName)
    {
        var a = await _db.Admissions.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == id);
        if (a == null || !a.IsDeleted) return new AdmissionServiceResult(false, "Application was not found in the Recycle Bin.");
        var prevStatus = a.Status;
        a.IsDeleted = false;
        a.DeletedAt = null;
        if (a.Status == AdmissionStatus.Rejected)
        {
            a.Status = AdmissionStatus.UnderReview;
            a.RejectionReason = null;
            if (a.MeritLifecycleStatus == MeritEntryStatus.Rejected)
                a.MeritLifecycleStatus = MeritEntryStatus.UnderVerification;
        }
        a.UpdatedAt = DateTime.UtcNow;
        _db.AdmissionStatusHistories.Add(new AdmissionStatusHistory
        {
            AdmissionId = a.Id,
            FromStatus = prevStatus,
            ToStatus = a.Status,
            Action = "Restored",
            Notes = "Restored from Admin Recycle Bin.",
            ChangedByUserId = userId,
            ChangedByName = userName,
            ChangedByRole = Roles.Admin,
            ChangedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Restore", "Admission", $"{a.ApplicationNo} ({a.ApplicantName}) restored from Recycle Bin", userName);
        return new AdmissionServiceResult(true, null, a);
    }

    public async Task<Student360Vm?> BuildStudent360Async(int studentId, string areaName, bool canEdit, int? forcedDepartmentId = null)
    {
        var q = _db.Students.AsNoTracking()
            .Include(s => s.Department)
            .Include(s => s.Course)
            .Include(s => s.Semester)
            .Include(s => s.Section)
            .Include(s => s.AcademicSession)
            .Where(s => s.Id == studentId);
        if (forcedDepartmentId.HasValue)
            q = q.Where(s => s.DepartmentId == forcedDepartmentId.Value);

        var student = await q.FirstOrDefaultAsync();
        if (student == null) return null;

        var user = student.UserId == null ? null : await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == student.UserId);
        var linkedAdmission = await _db.Admissions.AsNoTracking()
            .FirstOrDefaultAsync(a => a.StudentId == student.Id || (student.AdmissionRefNo != null && a.ApplicationNo == student.AdmissionRefNo));

        var enrollments = await _db.Enrollments.AsNoTracking()
            .Include(e => e.Subject)
            .Include(e => e.AcademicSession)
            .Where(e => e.StudentId == student.Id)
            .OrderBy(e => e.Subject!.Code)
            .ToListAsync();

        var attRows = await _db.Attendances.AsNoTracking()
            .Include(a => a.Subject)
            .Where(a => a.StudentId == student.Id)
            .GroupBy(a => new { Code = a.Subject!.Code, Name = a.Subject.Name })
            .Select(g => new StudentSubjectAttendanceRow
            {
                SubjectCode = g.Key.Code,
                SubjectName = g.Key.Name,
                Present = g.Count(x => x.Status == AttendanceStatus.Present),
                Absent = g.Count(x => x.Status == AttendanceStatus.Absent),
                Leave = g.Count(x => x.Status == AttendanceStatus.Leave)
            })
            .OrderBy(x => x.SubjectCode)
            .ToListAsync();

        var results = await _db.Results.AsNoTracking()
            .Include(r => r.Examination)
            .Where(r => r.StudentId == student.Id)
            .OrderByDescending(r => r.Examination!.StartDate)
            .ToListAsync();

        var marks = await _db.Marks.AsNoTracking()
            .Include(m => m.Examination)
            .Include(m => m.Subject)
            .Where(m => m.StudentId == student.Id)
            .OrderByDescending(m => m.Examination!.StartDate)
            .ThenBy(m => m.Subject!.Code)
            .ToListAsync();

        var invoices = await _db.StudentFees.AsNoTracking()
            .Include(f => f.FeeStructure)
            .Include(f => f.Payments)
            .Where(f => f.StudentId == student.Id)
            .OrderByDescending(f => f.DueDate)
            .ToListAsync();

        var payments = invoices.SelectMany(i => i.Payments).Where(p => !p.IsDeleted).OrderByDescending(p => p.PaidOn).ToList();

        var statusHistories = await _db.StudentStatusHistories.AsNoTracking()
            .Where(h => h.StudentId == student.Id)
            .OrderByDescending(h => h.ChangedAt)
            .ThenByDescending(h => h.Id)
            .ToListAsync();

        return new Student360Vm
        {
            Student = student,
            User = user,
            LinkedAdmission = linkedAdmission,
            Enrollments = enrollments,
            AttendanceBySubject = attRows,
            Results = results,
            Marks = marks,
            Invoices = invoices,
            Payments = payments,
            StatusHistories = statusHistories,
            AreaName = areaName,
            CanEdit = canEdit
        };
    }
}
