using CollegeMS.Data;
using CollegeMS.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CollegeMS.Services.AI;

public interface IAiUsageService
{
    Task LogUsageAsync(string? userId, string? role, string model, int promptTokens, int completionTokens, long durationMs, bool success, string? errorMessage = null, string? toolUsed = null);
    bool CheckRateLimit(string clientIdentifier, int maxRequestsPerMinute);
    Task<AiManagementVm> GetManagementSummaryAsync(OpenAiSettings settings);
}

public class AiUsageService : IAiUsageService
{
    private readonly AppDbContext _db;
    private readonly IMemoryCache _cache;

    // Pricing per 1M tokens (e.g. gpt-4o-mini is ~$0.15 / 1M prompt, $0.60 / 1M completion)
    private const decimal PromptTokenCostPer1M = 0.15m;
    private const decimal CompletionTokenCostPer1M = 0.60m;

    public AiUsageService(AppDbContext db, IMemoryCache cache)
    {
        _db = db;
        _cache = cache;
    }

    public async Task LogUsageAsync(string? userId, string? role, string model, int promptTokens, int completionTokens, long durationMs, bool success, string? errorMessage = null, string? toolUsed = null)
    {
        try
        {
            var totalTokens = promptTokens + completionTokens;
            var promptCost = (promptTokens / 1_000_000m) * PromptTokenCostPer1M;
            var completionCost = (completionTokens / 1_000_000m) * CompletionTokenCostPer1M;
            var estimatedCost = promptCost + completionCost;

            var log = new AiUsageLog
            {
                UserId = userId,
                Role = role ?? "Guest",
                Model = model,
                PromptTokens = promptTokens,
                CompletionTokens = completionTokens,
                TotalTokens = totalTokens,
                EstimatedCostUsd = Math.Round(estimatedCost, 6),
                DurationMs = durationMs,
                Success = success,
                ErrorMessage = errorMessage,
                ToolUsed = toolUsed
            };

            _db.AiUsageLogs.Add(log);
            await _db.SaveChangesAsync();
        }
        catch
        {
            // Fail silently on logging to protect main execution
        }
    }

    public bool CheckRateLimit(string clientIdentifier, int maxRequestsPerMinute)
    {
        if (maxRequestsPerMinute <= 0) return true;

        var cacheKey = $"ai_ratelimit_{clientIdentifier}_{DateTime.UtcNow:yyyyMMddHHmm}";
        var count = _cache.GetOrCreate(cacheKey, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2);
            return 0;
        });

        if (count >= maxRequestsPerMinute)
        {
            return false;
        }

        _cache.Set(cacheKey, count + 1, TimeSpan.FromMinutes(2));
        return true;
    }

    public async Task<AiManagementVm> GetManagementSummaryAsync(OpenAiSettings settings)
    {
        var totalConvs = await _db.AiConversations.CountAsync();
        var totalMsgs = await _db.AiMessages.CountAsync();
        var totalTokens = await _db.AiUsageLogs.SumAsync(l => (int?)l.TotalTokens) ?? 0;
        var totalCost = await _db.AiUsageLogs.SumAsync(l => (decimal?)l.EstimatedCostUsd) ?? 0m;
        var recentLogs = await _db.AiUsageLogs.OrderByDescending(l => l.CreatedAt).Take(50).ToListAsync();
        var docs = await _db.AiKnowledgeDocuments.OrderByDescending(d => d.CreatedAt).ToListAsync();

        return new AiManagementVm
        {
            Settings = settings,
            TotalConversations = totalConvs,
            TotalMessages = totalMsgs,
            TotalTokensUsed = totalTokens,
            TotalCostEstimate = totalCost,
            RecentLogs = recentLogs,
            Documents = docs,
            IsApiReachable = settings.IsConfigured
        };
    }
}
