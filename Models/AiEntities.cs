using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CollegeMS.Models;

public enum AiLanguagePreference
{
    Auto = 0,
    English = 1,
    Urdu = 2,
    RomanUrdu = 3
}

public enum AiMessageRole
{
    User = 0,
    Assistant = 1,
    System = 2,
    Tool = 3
}

public class AiConversation : BaseEntity
{
    [StringLength(100)]
    public string? UserId { get; set; }

    [StringLength(60)]
    public string? TrackingId { get; set; } // For admission applicants

    [Required, StringLength(150)]
    public string Title { get; set; } = "New Conversation";

    [Required, StringLength(50)]
    public string Role { get; set; } = Roles.Student; // Admin, HOD, Teacher, Student, Applicant

    public AiLanguagePreference LanguagePreference { get; set; } = AiLanguagePreference.Auto;

    public List<AiMessage> Messages { get; set; } = new();
}

public class AiMessage : BaseEntity
{
    public int ConversationId { get; set; }
    public AiConversation? Conversation { get; set; }

    public AiMessageRole MessageRole { get; set; } = AiMessageRole.User;

    [Required]
    public string Content { get; set; } = "";

    [StringLength(30)]
    public string? DetectedLanguage { get; set; } // "en", "ur", "ur-roman"

    [Column(TypeName = "jsonb")]
    public string? ToolCallsJson { get; set; }

    [Column(TypeName = "jsonb")]
    public string? ChartJson { get; set; }

    public int? PromptTokens { get; set; }
    public int? CompletionTokens { get; set; }
}

public class AiUsageLog : BaseEntity
{
    [StringLength(100)]
    public string? UserId { get; set; }

    [StringLength(50)]
    public string? Role { get; set; }

    [Required, StringLength(100)]
    public string Model { get; set; } = "";

    public int PromptTokens { get; set; }
    public int CompletionTokens { get; set; }
    public int TotalTokens { get; set; }

    public decimal EstimatedCostUsd { get; set; }

    public long DurationMs { get; set; }

    public bool Success { get; set; } = true;

    [StringLength(1000)]
    public string? ErrorMessage { get; set; }

    [StringLength(100)]
    public string? ToolUsed { get; set; }
}

public class AiKnowledgeDocument : BaseEntity
{
    [Required, StringLength(200)]
    public string Title { get; set; } = "";

    [Required, StringLength(100)]
    public string Category { get; set; } = "General"; // Admissions, Rules, Prospectus, Academics, Examination

    [Required, StringLength(255)]
    public string FileName { get; set; } = "";

    [Required, StringLength(500)]
    public string FilePath { get; set; } = "";

    [StringLength(100)]
    public string ContentType { get; set; } = "application/pdf";

    public long FileSizeBytes { get; set; }

    public int TotalChunks { get; set; }

    public bool IsActive { get; set; } = true;

    [StringLength(100)]
    public string? UploadedByUserId { get; set; }

    public List<AiKnowledgeChunk> Chunks { get; set; } = new();
}

public class AiKnowledgeChunk : BaseEntity
{
    public int DocumentId { get; set; }
    public AiKnowledgeDocument? Document { get; set; }

    public int ChunkIndex { get; set; }

    [Required]
    public string Content { get; set; } = "";

    public int WordCount { get; set; }
}

public class AiUserPreference : BaseEntity
{
    [Required, StringLength(100)]
    public string UserId { get; set; } = "";

    public AiLanguagePreference PreferredLanguage { get; set; } = AiLanguagePreference.Auto;

    public bool EnableVoiceFeedback { get; set; } = false;
}
