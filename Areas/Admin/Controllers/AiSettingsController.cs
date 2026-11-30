using System.Security.Claims;
using CollegeMS.Data;
using CollegeMS.Models;
using CollegeMS.Services.AI;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenAI.Chat;

namespace CollegeMS.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = Roles.Admin)]
public class AiSettingsController : Controller
{
    private readonly IAiUsageService _usageService;
    private readonly IAiKnowledgeService _knowledgeService;
    private readonly OpenAiSettings _settings;
    private readonly AppDbContext _db;

    public AiSettingsController(
        IAiUsageService usageService,
        IAiKnowledgeService knowledgeService,
        IOptions<OpenAiSettings> settings,
        AppDbContext db)
    {
        _usageService = usageService;
        _knowledgeService = knowledgeService;
        _settings = settings.Value;
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var vm = await _usageService.GetManagementSummaryAsync(_settings);
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadDocument(IFormFile? file, string title, string category)
    {
        if (file == null || file.Length == 0)
        {
            TempData["Error"] = "Please select a valid PDF file.";
            return RedirectToAction(nameof(Index));
        }

        if (!file.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            TempData["Error"] = "Only PDF files are supported for the AI Knowledge Base.";
            return RedirectToAction(nameof(Index));
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        using var stream = file.OpenReadStream();
        var result = await _knowledgeService.ProcessAndIndexPdfAsync(stream, file.FileName, title, category, userId);

        if (result.Success)
            TempData["Success"] = result.Message;
        else
            TempData["Error"] = result.Message;

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteDocument(int id)
    {
        var deleted = await _knowledgeService.DeleteDocumentAsync(id);
        if (deleted)
            TempData["Success"] = "Knowledge base document and its text chunks removed.";
        else
            TempData["Error"] = "Document not found or could not be removed.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TestConnection()
    {
        if (!_settings.IsConfigured)
        {
            TempData["Error"] = "OpenAI API Key is not configured in appsettings.json. Please add your key to 'OpenAISettings:ApiKey'.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            ChatClient client = new(_settings.Model, _settings.ApiKey);
            var res = await client.CompleteChatAsync(new[]
            {
                new UserChatMessage("Respond with 'OK: GDC Madyan AI Connection Verified'")
            });

            var text = res.Value.Content.FirstOrDefault()?.Text ?? "Success";
            TempData["Success"] = $"API Connection Verified! Response: {text}";
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"API Connection Failed: {ex.Message}";
        }

        return RedirectToAction(nameof(Index));
    }
}
