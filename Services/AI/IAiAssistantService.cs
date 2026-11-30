using System.Diagnostics;
using System.Text.Json;
using CollegeMS.Data;
using CollegeMS.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenAI;
using OpenAI.Chat;

namespace CollegeMS.Services.AI;

public interface IAiAssistantService
{
    Task<AiChatResponseVm> ProcessChatAsync(
        string userMessage,
        string? userId,
        string role,
        int? conversationId,
        AiLanguagePreference preference,
        string? applicantTrackingId = null,
        string? applicantCnic = null);

    Task<List<AiConversationSummaryVm>> GetUserConversationsAsync(string? userId, string role, string? applicantTrackingId);
    Task<List<AiMessage>> GetConversationMessagesAsync(int conversationId, string? userId, string role);
    Task<bool> DeleteConversationAsync(int conversationId, string? userId);
}

public class AiAssistantService : IAiAssistantService
{
    private readonly AppDbContext _db;
    private readonly OpenAiSettings _settings;
    private readonly IAiToolService _toolService;
    private readonly IAiLanguageService _languageService;
    private readonly IAiKnowledgeService _knowledgeService;
    private readonly IAiUsageService _usageService;
    private readonly ILogger<AiAssistantService> _logger;

    public AiAssistantService(
        AppDbContext db,
        IOptions<OpenAiSettings> settings,
        IAiToolService toolService,
        IAiLanguageService languageService,
        IAiKnowledgeService knowledgeService,
        IAiUsageService usageService,
        ILogger<AiAssistantService> logger)
    {
        _db = db;
        _settings = settings.Value;
        _toolService = toolService;
        _languageService = languageService;
        _knowledgeService = knowledgeService;
        _usageService = usageService;
        _logger = logger;
    }

    public async Task<AiChatResponseVm> ProcessChatAsync(
        string userMessage,
        string? userId,
        string role,
        int? conversationId,
        AiLanguagePreference preference,
        string? applicantTrackingId = null,
        string? applicantCnic = null)
    {
        var stopwatch = Stopwatch.StartNew();
        var detectedLang = _languageService.DetectLanguage(userMessage, preference);

        // 1. Resolve or Create Conversation
        AiConversation conversation;
        if (conversationId.HasValue)
        {
            conversation = await _db.AiConversations
                .Include(c => c.Messages)
                .FirstOrDefaultAsync(c => c.Id == conversationId.Value)
                ?? await CreateNewConversationAsync(userId, role, applicantTrackingId, preference, userMessage);
        }
        else
        {
            conversation = await CreateNewConversationAsync(userId, role, applicantTrackingId, preference, userMessage);
        }

        // Save User Message
        var userAiMsg = new AiMessage
        {
            ConversationId = conversation.Id,
            MessageRole = AiMessageRole.User,
            Content = userMessage,
            DetectedLanguage = detectedLang
        };
        _db.AiMessages.Add(userAiMsg);
        await _db.SaveChangesAsync();

        // 2. Resolve server-side entity context (Student / Teacher / HOD Department)
        int? studentId = null;
        int? teacherId = null;
        int? departmentId = null;
        string? userDisplayName = null;

        if (!string.IsNullOrEmpty(userId))
        {
            var user = await _db.Users.FindAsync(userId);
            userDisplayName = user?.FullName ?? user?.UserName;

            if (role == Roles.Student)
            {
                var student = await _db.Students.FirstOrDefaultAsync(s => s.UserId == userId);
                studentId = student?.Id;
                if (string.IsNullOrEmpty(userDisplayName)) userDisplayName = student?.FullName;
            }
            else if (role == Roles.Teacher || role == Roles.HOD)
            {
                var teacher = await _db.Teachers.FirstOrDefaultAsync(t => t.UserId == userId);
                teacherId = teacher?.Id;
                if (string.IsNullOrEmpty(userDisplayName)) userDisplayName = teacher?.FullName;

                if (role == Roles.HOD && teacher != null)
                {
                    departmentId = await _db.Departments
                        .Where(d => d.HodTeacherId == teacher.Id || d.Id == teacher.DepartmentId)
                        .Select(d => d.Id)
                        .FirstOrDefaultAsync();
                }
            }
        }

        // 3. Search Relevant College Documents from Knowledge Base
        var relevantChunks = await _knowledgeService.SearchRelevantChunksAsync(userMessage, limit: 3);
        string? knowledgeContext = null;
        if (relevantChunks.Count > 0)
        {
            knowledgeContext = "OFFICIAL COLLEGE DOCUMENTS CONTEXT:\n" +
                string.Join("\n---\n", relevantChunks.Select(c => $"[{c.Document?.Title}]: {c.Content}"));
        }

        // 4. Check if OpenAI is configured
        if (!_settings.IsConfigured)
        {
            // Graceful internal fallback
            var fallbackResponse = await GenerateFallbackResponseAsync(
                userMessage, role, detectedLang, studentId, teacherId, departmentId, applicantTrackingId, applicantCnic, userDisplayName);

            var fallbackAiMsg = new AiMessage
            {
                ConversationId = conversation.Id,
                MessageRole = AiMessageRole.Assistant,
                Content = fallbackResponse.Message,
                DetectedLanguage = detectedLang,
                ChartJson = fallbackResponse.ChartData != null ? JsonSerializer.Serialize(fallbackResponse.ChartData) : null
            };
            _db.AiMessages.Add(fallbackAiMsg);
            await _db.SaveChangesAsync();

            stopwatch.Stop();
            await _usageService.LogUsageAsync(userId, role, "local-fallback", 0, 0, stopwatch.ElapsedMilliseconds, true, null, "local");

            fallbackResponse.ConversationId = conversation.Id;
            fallbackResponse.DetectedLanguage = detectedLang;
            return fallbackResponse;
        }

        // 5. Build OpenAI Chat Completion using Official OpenAI .NET SDK v2.x
        try
        {
            ChatClient client = new(_settings.Model, _settings.ApiKey);

            var systemPrompt = _languageService.GetRoleSystemPrompt(role, detectedLang, userDisplayName, knowledgeContext);
            var messages = new List<ChatMessage>
            {
                new SystemChatMessage(systemPrompt)
            };

            // Include last 8 conversation messages for context
            var recentHistory = conversation.Messages
                .OrderBy(m => m.CreatedAt)
                .TakeLast(8)
                .ToList();

            foreach (var h in recentHistory)
            {
                if (h.MessageRole == AiMessageRole.User)
                    messages.Add(new UserChatMessage(h.Content));
                else if (h.MessageRole == AiMessageRole.Assistant)
                    messages.Add(new AssistantChatMessage(h.Content));
            }

            // Build allowed tools according to role
            var options = new ChatCompletionOptions
            {
                Temperature = _settings.Temperature,
                MaxOutputTokenCount = _settings.MaxOutputTokens
            };

            RegisterRoleTools(options, role);

            // Execute Chat Loop with Tool Calling
            int maxToolIterations = 4;
            int currentIteration = 0;
            string? usedToolName = null;
            ChatCompletion? finalCompletion = null;

            while (currentIteration < maxToolIterations)
            {
                currentIteration++;
                var response = await client.CompleteChatAsync(messages, options);
                finalCompletion = response.Value;

                if (finalCompletion.FinishReason == ChatFinishReason.ToolCalls)
                {
                    // OpenAI requested a tool call
                    var assistantMsg = new AssistantChatMessage(finalCompletion);
                    messages.Add(assistantMsg);

                    foreach (var toolCall in finalCompletion.ToolCalls)
                    {
                        usedToolName = toolCall.FunctionName;
                        var toolResult = await ExecuteToolAsync(
                            toolCall.FunctionName, toolCall.FunctionArguments.ToString(),
                            role, studentId, teacherId, departmentId, applicantTrackingId, applicantCnic);

                        var toolJson = JsonSerializer.Serialize(toolResult);
                        messages.Add(new ToolChatMessage(toolCall.Id, toolJson));
                    }
                }
                else
                {
                    // Completed with normal answer
                    break;
                }
            }

            var answerText = finalCompletion?.Content?.FirstOrDefault()?.Text ?? "I have processed your request.";
            var promptTokens = finalCompletion?.Usage?.InputTokenCount ?? 0;
            var completionTokens = finalCompletion?.Usage?.OutputTokenCount ?? 0;

            stopwatch.Stop();
            await _usageService.LogUsageAsync(
                userId, role, _settings.Model, promptTokens, completionTokens,
                stopwatch.ElapsedMilliseconds, true, null, usedToolName);

            // Save Assistant Message
            var assistantAiMsg = new AiMessage
            {
                ConversationId = conversation.Id,
                MessageRole = AiMessageRole.Assistant,
                Content = answerText,
                DetectedLanguage = detectedLang,
                PromptTokens = promptTokens,
                CompletionTokens = completionTokens
            };
            _db.AiMessages.Add(assistantAiMsg);
            await _db.SaveChangesAsync();

            return new AiChatResponseVm
            {
                Success = true,
                Message = answerText,
                ConversationId = conversation.Id,
                DetectedLanguage = detectedLang,
                SuggestedFollowUps = GetDefaultFollowUps(role, detectedLang)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "OpenAI Assistant invocation failed. Falling back to local intelligence.");

            stopwatch.Stop();
            await _usageService.LogUsageAsync(
                userId, role, _settings.Model, 0, 0, stopwatch.ElapsedMilliseconds, false, ex.Message);

            // Graceful fallback to avoid leaving the user without an answer
            var fallback = await GenerateFallbackResponseAsync(
                userMessage, role, detectedLang, studentId, teacherId, departmentId, applicantTrackingId, applicantCnic, userDisplayName);

            fallback.ConversationId = conversation.Id;
            fallback.DetectedLanguage = detectedLang;
            fallback.ErrorMessage = role == Roles.Admin ? $"OpenAI API Notice: {ex.Message}" : null;
            return fallback;
        }
    }

    private void RegisterRoleTools(ChatCompletionOptions options, string role)
    {
        if (role == Roles.Student)
        {
            options.Tools.Add(ChatTool.CreateFunctionTool(
                "get_my_profile",
                "Retrieves the student's personal details, department, program, current semester, section, and roll number.",
                BinaryData.FromString("{\"type\":\"object\",\"properties\":{}}")));

            options.Tools.Add(ChatTool.CreateFunctionTool(
                "get_my_attendance",
                "Retrieves the student's subject-wise attendance, total lectures held, classes attended/missed, and percentage.",
                BinaryData.FromString("{\"type\":\"object\",\"properties\":{}}")));

            options.Tools.Add(ChatTool.CreateFunctionTool(
                "get_my_academic_results",
                "Retrieves the student's GPA, CGPA, semester exam results, passed/failed subjects, and marks history.",
                BinaryData.FromString("{\"type\":\"object\",\"properties\":{}}")));

            options.Tools.Add(ChatTool.CreateFunctionTool(
                "get_my_fee_status",
                "Retrieves the student's fee invoices, paid amounts, outstanding balances, and due dates.",
                BinaryData.FromString("{\"type\":\"object\",\"properties\":{}}")));

            options.Tools.Add(ChatTool.CreateFunctionTool(
                "get_my_timetable",
                "Retrieves the student's weekly class schedule, subjects, teachers, and classrooms.",
                BinaryData.FromString("{\"type\":\"object\",\"properties\":{}}")));

            options.Tools.Add(ChatTool.CreateFunctionTool(
                "get_my_upcoming_exams",
                "Retrieves upcoming midterm, final, or quiz examination dates, timings, and classrooms.",
                BinaryData.FromString("{\"type\":\"object\",\"properties\":{}}")));
        }
        else if (role == Roles.Teacher)
        {
            options.Tools.Add(ChatTool.CreateFunctionTool(
                "get_teacher_schedule",
                "Retrieves the teacher's weekly periods, subjects, assigned sections, and classrooms.",
                BinaryData.FromString("{\"type\":\"object\",\"properties\":{}}")));

            options.Tools.Add(ChatTool.CreateFunctionTool(
                "get_assigned_subjects",
                "Retrieves the subjects and courses currently assigned to this teacher.",
                BinaryData.FromString("{\"type\":\"object\",\"properties\":{}}")));

            options.Tools.Add(ChatTool.CreateFunctionTool(
                "get_low_attendance_students",
                "Retrieves students in this teacher's classes whose attendance is below 75% shortage threshold.",
                BinaryData.FromString("{\"type\":\"object\",\"properties\":{\"subjectId\":{\"type\":\"integer\",\"description\":\"Optional subject ID\"}}}")));

            options.Tools.Add(ChatTool.CreateFunctionTool(
                "get_subject_performance",
                "Retrieves pass rates and marks statistics for the teacher's subjects.",
                BinaryData.FromString("{\"type\":\"object\",\"properties\":{\"subjectId\":{\"type\":\"integer\",\"description\":\"Optional subject ID\"}}}")));
        }
        else if (role == Roles.HOD)
        {
            options.Tools.Add(ChatTool.CreateFunctionTool(
                "get_department_summary",
                "Retrieves departmental student strength, faculty members, and active programs.",
                BinaryData.FromString("{\"type\":\"object\",\"properties\":{}}")));

            options.Tools.Add(ChatTool.CreateFunctionTool(
                "get_faculty_workload",
                "Retrieves the faculty members of the department and their weekly class period loads.",
                BinaryData.FromString("{\"type\":\"object\",\"properties\":{}}")));

            options.Tools.Add(ChatTool.CreateFunctionTool(
                "get_department_attendance",
                "Retrieves overall attendance metrics and shortage indicators for the department.",
                BinaryData.FromString("{\"type\":\"object\",\"properties\":{}}")));
        }
        else if (role == Roles.Admin)
        {
            options.Tools.Add(ChatTool.CreateFunctionTool(
                "get_college_overview",
                "Retrieves college-wide counts of students, faculty, departments, programs, and pending admissions.",
                BinaryData.FromString("{\"type\":\"object\",\"properties\":{}}")));

            options.Tools.Add(ChatTool.CreateFunctionTool(
                "get_admission_analytics",
                "Retrieves total admissions, status breakdown (approved, fee pending, enrolled), and top programs.",
                BinaryData.FromString("{\"type\":\"object\",\"properties\":{}}")));

            options.Tools.Add(ChatTool.CreateFunctionTool(
                "get_financial_analytics",
                "Retrieves total fees billed, collected amount, outstanding dues, and collection rate.",
                BinaryData.FromString("{\"type\":\"object\",\"properties\":{}}")));

            options.Tools.Add(ChatTool.CreateFunctionTool(
                "get_attendance_analytics",
                "Retrieves institution-wide attendance rate and summary statistics.",
                BinaryData.FromString("{\"type\":\"object\",\"properties\":{}}")));
        }
        else
        {
            // Applicant & Visitor
            options.Tools.Add(ChatTool.CreateFunctionTool(
                "get_programs_and_eligibility",
                "Retrieves available college programs (BS, HSSC), eligibility criteria, durations, and credit hours.",
                BinaryData.FromString("{\"type\":\"object\",\"properties\":{\"query\":{\"type\":\"string\",\"description\":\"Program name or keyword\"}}}")));

            options.Tools.Add(ChatTool.CreateFunctionTool(
                "track_admission_application",
                "Tracks application status, verification status, and notes using an official Tracking ID.",
                BinaryData.FromString("{\"type\":\"object\",\"properties\":{\"trackingId\":{\"type\":\"string\",\"description\":\"Tracking ID or Application No\"},\"cnic\":{\"type\":\"string\",\"description\":\"Optional CNIC or Phone\"}},\"required\":[\"trackingId\"]}")));

            options.Tools.Add(ChatTool.CreateFunctionTool(
                "get_merit_list_info",
                "Retrieves published merit list rounds, deadlines, and interview dates.",
                BinaryData.FromString("{\"type\":\"object\",\"properties\":{\"program\":{\"type\":\"string\",\"description\":\"Program name\"}}}")));

            options.Tools.Add(ChatTool.CreateFunctionTool(
                "get_required_documents",
                "Retrieves list of mandatory documents for college admission.",
                BinaryData.FromString("{\"type\":\"object\",\"properties\":{}}")));
        }
    }

    private async Task<object> ExecuteToolAsync(
        string functionName,
        string argsJson,
        string role,
        int? studentId,
        int? teacherId,
        int? departmentId,
        string? applicantTrackingId,
        string? applicantCnic)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(argsJson) ? "{}" : argsJson);
            var root = doc.RootElement;

            return functionName switch
            {
                // Student
                "get_my_profile" when studentId.HasValue => await _toolService.GetStudentProfileAsync(studentId.Value),
                "get_my_attendance" when studentId.HasValue => await _toolService.GetStudentAttendanceAsync(studentId.Value),
                "get_my_academic_results" when studentId.HasValue => await _toolService.GetStudentAcademicSummaryAsync(studentId.Value),
                "get_my_fee_status" when studentId.HasValue => await _toolService.GetStudentFeeSummaryAsync(studentId.Value),
                "get_my_timetable" when studentId.HasValue => await _toolService.GetStudentTimetableAsync(studentId.Value),
                "get_my_upcoming_exams" when studentId.HasValue => await _toolService.GetStudentUpcomingExamsAsync(studentId.Value),

                // Teacher
                "get_teacher_schedule" when teacherId.HasValue => await _toolService.GetTeacherScheduleAsync(teacherId.Value),
                "get_assigned_subjects" when teacherId.HasValue => await _toolService.GetTeacherAssignedSubjectsAsync(teacherId.Value),
                "get_low_attendance_students" when teacherId.HasValue =>
                    await _toolService.GetTeacherLowAttendanceStudentsAsync(teacherId.Value, root.TryGetProperty("subjectId", out var sId) ? sId.GetInt32() : null),
                "get_subject_performance" when teacherId.HasValue =>
                    await _toolService.GetTeacherSubjectMarksPerformanceAsync(teacherId.Value, root.TryGetProperty("subjectId", out var sId2) ? sId2.GetInt32() : null),

                // HOD
                "get_department_summary" when departmentId.HasValue => await _toolService.GetDepartmentOverviewAsync(departmentId.Value),
                "get_faculty_workload" when departmentId.HasValue => await _toolService.GetDepartmentFacultyWorkloadAsync(departmentId.Value),
                "get_department_attendance" when departmentId.HasValue => await _toolService.GetDepartmentAttendanceOverviewAsync(departmentId.Value),

                // Admin
                "get_college_overview" => await _toolService.GetCollegeOverviewStatsAsync(),
                "get_admission_analytics" => await _toolService.GetAdmissionAnalyticsAsync(),
                "get_financial_analytics" => await _toolService.GetFinancialOverviewAsync(),
                "get_attendance_analytics" => await _toolService.GetCollegeAttendanceAnalyticsAsync(),

                // Public / Applicant
                "get_programs_and_eligibility" =>
                    await _toolService.GetPublicProgramsAndEligibilityAsync(root.TryGetProperty("query", out var q) ? q.GetString() : null),
                "track_admission_application" =>
                    await _toolService.GetApplicationStatusByTrackingAsync(
                        root.TryGetProperty("trackingId", out var tId) ? tId.GetString() ?? applicantTrackingId ?? "" : applicantTrackingId ?? "",
                        root.TryGetProperty("cnic", out var cnic) ? cnic.GetString() ?? applicantCnic : applicantCnic),
                "get_merit_list_info" =>
                    await _toolService.GetMeritListInformationAsync(root.TryGetProperty("program", out var prog) ? prog.GetString() : null),
                "get_required_documents" => await _toolService.GetRequiredDocumentsInfoAsync(),

                _ => new { error = "Unauthorized tool call or missing required person context." }
            };
        }
        catch (Exception ex)
        {
            return new { error = $"Tool execution error: {ex.Message}" };
        }
    }

    private async Task<AiChatResponseVm> GenerateFallbackResponseAsync(
        string userMessage,
        string role,
        string detectedLang,
        int? studentId,
        int? teacherId,
        int? departmentId,
        string? applicantTrackingId,
        string? applicantCnic,
        string? userDisplayName)
    {
        var lower = userMessage.ToLowerInvariant();
        string answer;
        object? chart = null;

        if (role == Roles.Student && studentId.HasValue)
        {
            if (lower.Contains("attend") || lower.Contains("hazir") || lower.Contains("حاضری"))
            {
                var att = (dynamic)await _toolService.GetStudentAttendanceAsync(studentId.Value);
                answer = detectedLang == "ur"
                    ? $"آپ کی مجموعی حاضری **{att.OverallPercentage}%** ہے۔ کل {att.TotalClassesHeld} کلاسوں میں سے آپ {att.Present} میں حاضر اور {att.Absent} میں غیر حاضر رہے۔ " +
                      (att.HasAttendanceShortage ? "\n⚠️ **تنبیہ:** آپ کی حاضری 75% سے کم ہے۔ امتحانات میں بیٹھنے کے لیے حاضری کا معیار پورا کریں۔" : "✅ آپ کی حاضری تسلی بخش ہے۔")
                    : detectedLang == "ur-roman"
                    ? $"Aap ki total attendance **{att.OverallPercentage}%** hai. Total {att.TotalClassesHeld} classes me se aap {att.Present} me hazir aur {att.Absent} me ghair-hazir rahe. " +
                      (att.HasAttendanceShortage ? "\n⚠️ **Alert:** Aap ki attendance 75% se kam hai. Exams ke liye attendance complete karein." : "✅ Aap ki attendance theek hai.")
                    : $"Your overall attendance is **{att.OverallPercentage}%**. Out of {att.TotalClassesHeld} held classes, you were present in {att.Present} and absent in {att.Absent}. " +
                      (att.HasAttendanceShortage ? "\n⚠️ **Notice:** Your attendance is below the mandatory 75% requirement." : "✅ Your attendance meets the institutional criteria.");
            }
            else if (lower.Contains("fee") || lower.Contains("challan") || lower.Contains("dues") || lower.Contains("فیس"))
            {
                var fee = (dynamic)await _toolService.GetStudentFeeSummaryAsync(studentId.Value);
                answer = detectedLang == "ur"
                    ? $"آپ کے کل واجبات **Rs {fee.TotalBilled:N0}** ہیں، جن میں سے **Rs {fee.TotalPaid:N0}** ادا ہو چکے ہیں۔ بقایا واجبات: **Rs {fee.OutstandingBalance:N0}** ہیں۔"
                    : detectedLang == "ur-roman"
                    ? $"Aap ki total fees **Rs {fee.TotalBilled:N0}** hai, jisme se **Rs {fee.TotalPaid:N0}** paid hai. Baqaya balance: **Rs {fee.OutstandingBalance:N0}** hai."
                    : $"Your total billed fee is **Rs {fee.TotalBilled:N0}**, with **Rs {fee.TotalPaid:N0}** paid. Outstanding balance is **Rs {fee.OutstandingBalance:N0}**.";
            }
            else if (lower.Contains("gpa") || lower.Contains("cgpa") || lower.Contains("result") || lower.Contains("marks") || lower.Contains("نتائج"))
            {
                var res = (dynamic)await _toolService.GetStudentAcademicSummaryAsync(studentId.Value);
                answer = detectedLang == "ur"
                    ? $"آپ کا موجودہ CGPA **{res.CurrentCgpa:0.00}** اور حالیہ سمسٹر کا GPA **{res.LatestGpa:0.00}** (گریڈ: **{res.LatestGrade}**) ہے۔"
                    : detectedLang == "ur-roman"
                    ? $"Aap ka current CGPA **{res.CurrentCgpa:0.00}** aur latest semester ka GPA **{res.LatestGpa:0.00}** (Grade: **{res.LatestGrade}**) hai."
                    : $"Your current cumulative CGPA is **{res.CurrentCgpa:0.00}** and latest semester GPA is **{res.LatestGpa:0.00}** (Grade: **{res.LatestGrade}**).";
            }
            else
            {
                var prof = (dynamic)await _toolService.GetStudentProfileAsync(studentId.Value);
                answer = detectedLang == "ur"
                    ? $"خوش آمدید **{prof.FullName}**! آپ **{prof.Department}** شعبہ کے پروگرام **{prof.Program}** ({prof.CurrentSemester}) کے طالب علم ہیں۔ آپ مجھ سے حاضری، فیس، نتائج اور ٹائم ٹیبل کے بارے میں پوچھ سکتے ہیں۔"
                    : detectedLang == "ur-roman"
                    ? $"Welcome **{prof.FullName}**! Aap Department of **{prof.Department}** ke program **{prof.Program}** ({prof.CurrentSemester}) ke student hain. Aap attendance, fees, results aur timetable pooch sakte hain."
                    : $"Welcome **{prof.FullName}**! You are enrolled in **{prof.Program}** ({prof.CurrentSemester}), Department of **{prof.Department}**. Feel free to ask about your attendance, exam results, timetable, or fees.";
            }
        }
        else if (role == Roles.Admin)
        {
            var stats = (dynamic)await _toolService.GetCollegeOverviewStatsAsync();
            answer = detectedLang == "ur"
                ? $"کالج کا جائزہ:\n- کل فعال طلباء: **{stats.TotalActiveStudents}**\n- کل فیکلٹی ممبران: **{stats.TotalFacultyMembers}**\n- کل فعال شعبہ جات: **{stats.TotalDepartments}**\n- زیر التواء داخلہ درخواستیں: **{stats.PendingAdmissionsCount}**\n\n> [!NOTE]\n> اوپن اے آئی API کی کی ترتیب دینے کے بعد اسسٹنٹ تفصیلی تجزیات اور نوٹسز خودکار ڈرافٹ کر سکے گا۔"
                : detectedLang == "ur-roman"
                ? $"College Overview:\n- Total Active Students: **{stats.TotalActiveStudents}**\n- Total Faculty: **{stats.TotalFacultyMembers}**\n- Total Departments: **{stats.TotalDepartments}**\n- Pending Admissions: **{stats.PendingAdmissionsCount}**\n\n> [!NOTE]\n> OpenAI API key configure karne ke baad advanced analytics aur drafting activate ho jayegi."
                : $"College Operational Status:\n- Total Active Students: **{stats.TotalActiveStudents}**\n- Total Faculty Members: **{stats.TotalFacultyMembers}**\n- Total Departments: **{stats.TotalDepartments}**\n- Pending Admissions: **{stats.PendingAdmissionsCount}**\n\n> [!NOTE]\n> Configure OpenAI API Key in Admin Settings to enable automated notice drafting and deep predictive analytics.";
        }
        else if (!string.IsNullOrEmpty(applicantTrackingId) || lower.Contains("adm-") || lower.Contains("track"))
        {
            var tId = applicantTrackingId ?? ExtractTrackingId(userMessage) ?? "";
            var status = (dynamic)await _toolService.GetApplicationStatusByTrackingAsync(tId, applicantCnic);
            if (status.GetType().GetProperty("error") != null)
            {
                answer = detectedLang == "ur"
                    ? $"درخواست کی معلومات نہیں مل سکیں۔ برائے مہربانی اپنا درست ٹریکنگ آئی ڈی (مثلاً ADM-2026-XXXX) درج کریں۔"
                    : $"Could not find application. Please provide a valid Tracking ID (e.g., ADM-2026-XXXX).";
            }
            else
            {
                answer = detectedLang == "ur"
                    ? $"ٹریکنگ آئی ڈی: **{status.TrackingId}**\nامیدوار: **{status.ApplicantName}** ولد **{status.FatherName}**\nپروگرام: **{status.Program}**\nموجودہ کیفیت: **{status.Status}**\nدستاویزات کی تصدیق: **{status.VerificationStatus}**"
                    : $"Tracking ID: **{status.TrackingId}**\nApplicant: **{status.ApplicantName}** s/o **{status.FatherName}**\nProgram: **{status.Program}**\nApplication Status: **{status.Status}**\nVerification: **{status.VerificationStatus}**";
            }
        }
        else
        {
            var progs = (dynamic)await _toolService.GetPublicProgramsAndEligibilityAsync(null);
            answer = detectedLang == "ur"
                ? "گورنمنٹ ڈگری کالج مدین سوات کے داخلہ پورٹل پر خوش آمدید۔ کالج میں یونیورسٹی آف سوات کے زیر اہتمام بی ایس 4-سالہ اور بی آئی ایس ای سوات کے زیر اہتمام ایف ایس سی / انٹرمیڈیٹ پروگرامز پیش کیے جاتے ہیں۔ آپ کسی بھی پروگرام کی اہلیت، داخلہ فیس، یا اپنی درخواست کی ٹریکنگ کے بارے میں دریافت کر سکتے ہیں۔"
                : detectedLang == "ur-roman"
                ? "Government Degree College Madyan Swat Admission Portal par khush-amdeed. Yahan University of Swat ke affiliated BS 4-Year aur BISE Swat ke HSSC programs offer hote hain. Aap eligibility, required documents ya tracking ID ke baare me pooch sakte hain."
                : "Welcome to Government Degree College Madyan Swat. The college offers BS 4-Year undergraduate programs affiliated with the University of Swat and HSSC programs affiliated with BISE Swat. Feel free to ask about program eligibility, required documents, fee structures, or tracking your application.";
        }

        return new AiChatResponseVm
        {
            Success = true,
            Message = answer,
            ChartData = chart,
            SuggestedFollowUps = GetDefaultFollowUps(role, detectedLang),
            RequiresConfig = !_settings.IsConfigured
        };
    }

    private string? ExtractTrackingId(string text)
    {
        var match = System.Text.RegularExpressions.Regex.Match(text, @"ADM-\d{4}-[A-Z0-9]+", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return match.Success ? match.Value.ToUpperInvariant() : null;
    }

    private async Task<AiConversation> CreateNewConversationAsync(
        string? userId, string role, string? trackingId, AiLanguagePreference preference, string firstMessage)
    {
        var title = firstMessage.Length > 40 ? firstMessage[..40] + "..." : firstMessage;
        if (string.IsNullOrWhiteSpace(title)) title = $"{role} Assistant Session";

        var conv = new AiConversation
        {
            UserId = userId,
            Role = role,
            TrackingId = trackingId,
            LanguagePreference = preference,
            Title = title
        };

        _db.AiConversations.Add(conv);
        await _db.SaveChangesAsync();
        return conv;
    }

    public async Task<List<AiConversationSummaryVm>> GetUserConversationsAsync(string? userId, string role, string? applicantTrackingId)
    {
        var query = _db.AiConversations.AsQueryable();

        if (!string.IsNullOrEmpty(userId))
        {
            query = query.Where(c => c.UserId == userId);
        }
        else if (!string.IsNullOrEmpty(applicantTrackingId))
        {
            query = query.Where(c => c.TrackingId == applicantTrackingId);
        }
        else
        {
            return new List<AiConversationSummaryVm>();
        }

        return await query
            .OrderByDescending(c => c.UpdatedAt ?? c.CreatedAt)
            .Take(20)
            .Select(c => new AiConversationSummaryVm
            {
                Id = c.Id,
                Title = c.Title,
                CreatedAt = c.CreatedAt,
                UpdatedAt = c.UpdatedAt,
                MessageCount = c.Messages.Count
            })
            .ToListAsync();
    }

    public async Task<List<AiMessage>> GetConversationMessagesAsync(int conversationId, string? userId, string role)
    {
        var conv = await _db.AiConversations
            .Include(c => c.Messages)
            .FirstOrDefaultAsync(c => c.Id == conversationId);

        if (conv == null) return new List<AiMessage>();

        // Authorization check
        if (role != Roles.Admin && !string.IsNullOrEmpty(conv.UserId) && conv.UserId != userId)
        {
            return new List<AiMessage>();
        }

        return conv.Messages.OrderBy(m => m.CreatedAt).ToList();
    }

    public async Task<bool> DeleteConversationAsync(int conversationId, string? userId)
    {
        var conv = await _db.AiConversations.FindAsync(conversationId);
        if (conv == null) return false;

        if (!string.IsNullOrEmpty(conv.UserId) && conv.UserId != userId)
        {
            return false;
        }

        _db.AiConversations.Remove(conv);
        await _db.SaveChangesAsync();
        return true;
    }

    private List<string> GetDefaultFollowUps(string role, string language)
    {
        return language switch
        {
            "ur" => role switch
            {
                Roles.Student => new List<string> { "میری حاضری کی تفصیلات دکھائیں", "میرا موجودہ CGPA اور رزلٹ کیا ہے؟", "کیا میری کوئی فیس بقایا ہے؟", "میرا کلاس ٹائم ٹیبل کیا ہے؟" },
                Roles.Teacher => new List<string> { "میری آج کی کلاسز اور ٹائم ٹیبل", "75% سے کم حاضری والے طلباء کی لسٹ", "میرے مضامین کے پاس ہونے کی شرح" },
                Roles.HOD => new List<string> { "شعبہ کے طلباء کی مجموعی تعداد", "فیکلٹی کا ہفتہ وار ورک لوڈ", "شعبہ جاتی حاضری کا جائزہ" },
                Roles.Admin => new List<string> { "کالج کے مجموعی شماریات دکھائیں", "داخلہ درخواستوں کی کیفیت", "فیس ریکوری اور بقایا جات" },
                _ => new List<string> { "کالج میں کون سے بی ایس پروگرامز ہیں؟", "داخلہ کی اہلیت اور شرائط", "لازمی دستاویزات کی فہرست", "میری درخواست ٹریک کریں" }
            },
            "ur-roman" => role switch
            {
                Roles.Student => new List<string> { "Meri attendance percentage kya hai?", "Mera CGPA aur GPA dikhao", "Meri koi fees pending hai?", "Mera timetable kya hai?" },
                Roles.Teacher => new List<string> { "Mera teaching timetable", "Low attendance (<75%) students", "Subject passing rate" },
                Roles.HOD => new List<string> { "Department summary", "Faculty weekly workload", "Department attendance" },
                Roles.Admin => new List<string> { "College overall stats", "Admissions status breakdown", "Fees collection summary" },
                _ => new List<string> { "BS programs eligibility", "Required documents list", "Track my application" }
            },
            _ => role switch
            {
                Roles.Student => new List<string> { "What is my attendance percentage?", "Show my GPA and results", "Do I have any pending fee balance?", "Show my class timetable" },
                Roles.Teacher => new List<string> { "Show my class schedule", "Students with attendance shortage (<75%)", "Subject pass rate" },
                Roles.HOD => new List<string> { "Department student strength", "Faculty workload distribution", "Department attendance report" },
                Roles.Admin => new List<string> { "Show college overview", "Admission analytics", "Fee collection overview" },
                _ => new List<string> { "What BS programs are offered?", "Admission eligibility criteria", "Required documents list", "Track my admission application" }
            }
        };
    }
}
