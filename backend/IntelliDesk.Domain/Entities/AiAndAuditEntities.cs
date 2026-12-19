namespace IntelliDesk.Domain.Entities;

public class KnowledgeArticle
{
    public long ArticleId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string Status { get; set; } = "Draft"; // Draft, Reviewed, Published, Archived
    public int AuthorId { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public DateTime? PublishedAt { get; set; }

    public Category Category { get; set; } = null!;
    public User Author { get; set; } = null!;
}

public class AiAnalysis
{
    public long AnalysisId { get; set; }
    public long TicketId { get; set; }
    public string ModelVersion { get; set; } = string.Empty;
    public int? PredictedCategoryId { get; set; }
    public string? PredictedPriority { get; set; }
    public int? RecommendedDepartmentId { get; set; }
    public decimal Confidence { get; set; }
    public string? Rationale { get; set; }
    public string? SuggestedDraft { get; set; }
    public string? AnalystTroubleshootingSteps { get; set; }
    public string? RequesterReplyDraft { get; set; }
    public decimal? MaxSimilarity { get; set; }
    public bool AbstentionTriggered { get; set; } = false;
    public bool LowKbMatch { get; set; } = false;
    public string? StrippedCitationsJson { get; set; }
    public string? CitedArticlesJson { get; set; }
    public string ReviewStatus { get; set; } = "Pending"; // Pending, Accepted, Edited, Rejected
    public int? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Ticket Ticket { get; set; } = null!;
    public Category? PredictedCategory { get; set; }
    public Department? RecommendedDepartment { get; set; }
    public User? Reviewer { get; set; }
    public ICollection<AiAnalysisSource> Sources { get; set; } = new List<AiAnalysisSource>();
}

public class AiAnalysisSource
{
    public long AnalysisId { get; set; }
    public long ArticleId { get; set; }
    public int RetrievalRank { get; set; }
    public decimal SimilarityScore { get; set; }

    public AiAnalysis Analysis { get; set; } = null!;
    public KnowledgeArticle Article { get; set; } = null!;
}

public class AuditLog
{
    public long AuditId { get; set; }
    public int? UserId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string? Details { get; set; }
    public string? IpAddress { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public User? User { get; set; }
}