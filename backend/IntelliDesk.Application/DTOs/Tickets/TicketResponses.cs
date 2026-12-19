namespace IntelliDesk.Application.DTOs.Tickets;

public class TicketSummaryDto
{
    public long TicketId { get; set; }
    public string TicketRef { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public string Impact { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public int RequesterId { get; set; }
    public string RequesterName { get; set; } = string.Empty;
    public int? AssignedTo { get; set; }
    public string? AssigneeName { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
}

public class TicketDetailDto : TicketSummaryDto
{
    public string Description { get; set; } = string.Empty;
    public IReadOnlyList<TicketCommentDto> Comments { get; set; } = Array.Empty<TicketCommentDto>();
    public IReadOnlyList<AttachmentDto> Attachments { get; set; } = Array.Empty<AttachmentDto>();
    public IReadOnlyList<TicketHistoryDto> History { get; set; } = Array.Empty<TicketHistoryDto>();
    public AiAnalysisSummaryDto? LatestAiAnalysis { get; set; }
}

public class TicketCommentDto
{
    public long CommentId { get; set; }
    public int AuthorId { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public bool IsInternal { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class AttachmentDto
{
    public long AttachmentId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string StorageKey { get; set; } = string.Empty;
    public string MimeType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public int UploadedBy { get; set; }
    public string UploaderName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class TicketHistoryDto
{
    public long HistoryId { get; set; }
    public int ChangedBy { get; set; }
    public string ChangedByName { get; set; } = string.Empty;
    public string FieldName { get; set; } = string.Empty;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public DateTime ChangedAt { get; set; }
}

public class AiAnalysisSummaryDto
{
    public long AnalysisId { get; set; }
    public string ModelVersion { get; set; } = string.Empty;
    public int? PredictedCategoryId { get; set; }
    public string? PredictedCategoryName { get; set; }
    public string? PredictedPriority { get; set; }
    public int? RecommendedDepartmentId { get; set; }
    public string? RecommendedDepartmentName { get; set; }
    public decimal Confidence { get; set; }
    public string? Rationale { get; set; }
    public string? SuggestedDraft { get; set; }
    public string? AnalystTroubleshootingSteps { get; set; }
    public string? RequesterReplyDraft { get; set; }
    public string ReviewStatus { get; set; } = string.Empty;
    public int? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public decimal? MaxSimilarity { get; set; }
    public bool AbstentionTriggered { get; set; }
    public bool LowKbMatch { get; set; }
    public IReadOnlyList<string> StrippedCitations { get; set; } = Array.Empty<string>();
    public IReadOnlyList<CitedArticleItemDto> CitedArticles { get; set; } = Array.Empty<CitedArticleItemDto>();
    public IReadOnlyList<AiAnalysisSourceDto> Sources { get; set; } = Array.Empty<AiAnalysisSourceDto>();
}

public class CitedArticleItemDto
{
    public string KbId { get; set; } = string.Empty;
    public long ArticleId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Section { get; set; } = string.Empty;
    public string Excerpt { get; set; } = string.Empty;
}

public class AiAnalysisSourceDto
{
    public long ArticleId { get; set; }
    public string ArticleTitle { get; set; } = string.Empty;
    public int RetrievalRank { get; set; }
    public decimal SimilarityScore { get; set; }
}

public class GeneratedResolutionDto
{
    public string ResolutionSummary { get; set; } = string.Empty;
    public string RequesterMessage { get; set; } = string.Empty;
}
