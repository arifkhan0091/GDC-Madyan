using System.Security.Claims;
using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services.AI;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CollegeMS.Controllers;

public class AiAssistantController : Controller
{
    private readonly IAiAssistantService _aiAssistantService;
    private readonly IAiUsageService _usageService;
    private readonly IAiLanguageService _languageService;
    private readonly IAiKnowledgeService _knowledgeService;
    private readonly AppDbContext _db;
    private readonly OpenAiSettings _settings;
    private readonly UserManager<ApplicationUser> _userManager;

    public AiAssistantController(
        IAiAssistantService aiAssistantService,
        IAiUsageService usageService,
        IAiLanguageService languageService,
        IAiKnowledgeService knowledgeService,
        AppDbContext db,
        IOptions<OpenAiSettings> settings,
        UserManager<ApplicationUser> userManager)
    {
        _aiAssistantService = aiAssistantService;
        _usageService = usageService;
        _languageService = languageService;
        _knowledgeService = knowledgeService;
        _db = db;
        _settings = settings.Value;
        _userManager = userManager;
    }

    [HttpPost]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> Chat([FromBody] AiChatRequestVm req)
    {
        if (req == null || string.IsNullOrWhiteSpace(req.Message))
        {
            return Json(new AiChatResponseVm { Success = false, ErrorMessage = "Please enter a message." });
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var effectiveRole = ResolveUserRole();

        // Rate limit check
        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var clientKey = userId ?? $"guest_{clientIp}";
        if (!_usageService.CheckRateLimit(clientKey, _settings.RateLimitPerMinute))
        {
            return Json(new AiChatResponseVm
            {
                Success = false,
                ErrorMessage = "Rate limit reached. Please wait a moment before sending another message."
            });
        }

        // Check if user has saved language preference
        var pref = req.LanguagePreference;
        if (pref == AiLanguagePreference.Auto && !string.IsNullOrEmpty(userId))
        {
            var userPref = await _db.AiUserPreferences.FirstOrDefaultAsync(p => p.UserId == userId);
            if (userPref != null) pref = userPref.PreferredLanguage;
        }

        var response = await _aiAssistantService.ProcessChatAsync(
            req.Message,
            userId,
            effectiveRole,
            req.ConversationId,
            pref,
            req.ApplicantTrackingId,
            req.ApplicantCnic);

        return Json(response);
    }

    [HttpGet]
    public async Task<IActionResult> InitialGreeting([FromQuery] AiLanguagePreference preference = AiLanguagePreference.Auto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var role = ResolveUserRole();

        string? displayName = null;
        if (!string.IsNullOrEmpty(userId))
        {
            var user = await _userManager.FindByIdAsync(userId);
            displayName = user?.FullName ?? user?.UserName;

            var userPref = await _db.AiUserPreferences.FirstOrDefaultAsync(p => p.UserId == userId);
            if (userPref != null && preference == AiLanguagePreference.Auto)
            {
                preference = userPref.PreferredLanguage;
            }
        }

        var detectedLang = preference switch
        {
            AiLanguagePreference.Urdu => "ur",
            AiLanguagePreference.RomanUrdu => "ur-roman",
            _ => "en"
        };

        var greeting = _languageService.GetLocalizedGreeting(role, detectedLang, displayName);

        return Json(new
        {
            role,
            displayName,
            greeting,
            detectedLanguage = detectedLang,
            isConfigured = _settings.IsConfigured
        });
    }

    [HttpGet]
    public async Task<IActionResult> Conversations([FromQuery] string? trackingId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var role = ResolveUserRole();

        var list = await _aiAssistantService.GetUserConversationsAsync(userId, role, trackingId);
        return Json(list);
    }

    [HttpGet]
    public async Task<IActionResult> Messages([FromQuery] int conversationId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var role = ResolveUserRole();

        var messages = await _aiAssistantService.GetConversationMessagesAsync(conversationId, userId, role);
        return Json(messages.Select(m => new
        {
            m.Id,
            role = m.MessageRole == AiMessageRole.User ? "user" : "assistant",
            m.Content,
            m.DetectedLanguage,
            m.ChartJson,
            createdAt = m.CreatedAt.ToString("g")
        }));
    }

    [HttpPost]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> SetLanguagePreference([FromBody] AiUserPreference pref)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Json(new { success = false, message = "Not authenticated" });
        }

        var existing = await _db.AiUserPreferences.FirstOrDefaultAsync(p => p.UserId == userId);
        if (existing == null)
        {
            _db.AiUserPreferences.Add(new AiUserPreference
            {
                UserId = userId,
                PreferredLanguage = pref.PreferredLanguage
            });
        }
        else
        {
            existing.PreferredLanguage = pref.PreferredLanguage;
        }

        await _db.SaveChangesAsync();
        return Json(new { success = true });
    }

    [HttpPost]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> DeleteConversation([FromQuery] int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var success = await _aiAssistantService.DeleteConversationAsync(id, userId);
        return Json(new { success });
    }

    private string ResolveUserRole()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            if (User.IsInRole(Roles.Admin)) return Roles.Admin;
            if (User.IsInRole(Roles.HOD)) return Roles.HOD;
            if (User.IsInRole(Roles.Teacher)) return Roles.Teacher;
            if (User.IsInRole(Roles.Student)) return Roles.Student;
            if (User.IsInRole(Roles.Accountant)) return Roles.Accountant;
        }
        return "Applicant";
    }
}
