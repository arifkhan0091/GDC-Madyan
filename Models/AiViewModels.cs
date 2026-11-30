namespace CollegeMS.Models;

public class OpenAiSettings
{
    public const string SectionName = "OpenAISettings";

    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "gpt-4o-mini";
    public string? Endpoint { get; set; }
    public int MaxOutputTokens { get; set; } = 1500;
    public float Temperature { get; set; } = 0.5f;
    public int TimeoutSeconds { get; set; } = 30;
    public bool Enabled { get; set; } = true;
    public int RateLimitPerMinute { get; set; } = 20;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey) && ApiKey != "YOUR_OPENAI_API_KEY_HERE";
}

public class AiChatRequestVm
{
    public string Message { get; set; } = "";
    public int? ConversationId { get; set; }
    public AiLanguagePreference LanguagePreference { get; set; } = AiLanguagePreference.Auto;
    public string? ApplicantTrackingId { get; set; }
    public string? ApplicantCnic { get; set; }
}

public class AiChatResponseVm
{
    public bool Success { get; set; } = true;
    public string Message { get; set; } = "";
    public int ConversationId { get; set; }
    public string DetectedLanguage { get; set; } = "en";
    public string? ChartType { get; set; } // "bar", "pie", "line", "doughnut"
    public object? ChartData { get; set; }
    public List<string>? SuggestedFollowUps { get; set; }
    public string? ErrorMessage { get; set; }
    public bool RequiresConfig { get; set; }
}

public class AiConversationSummaryVm
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public int MessageCount { get; set; }
}

public class AiManagementVm
{
    public OpenAiSettings Settings { get; set; } = new();
    public int TotalConversations { get; set; }
    public int TotalMessages { get; set; }
    public int TotalTokensUsed { get; set; }
    public decimal TotalCostEstimate { get; set; }
    public List<AiUsageLog> RecentLogs { get; set; } = new();
    public List<AiKnowledgeDocument> Documents { get; set; } = new();
    public bool IsApiReachable { get; set; }
    public string? ConnectionStatusMessage { get; set; }
}
