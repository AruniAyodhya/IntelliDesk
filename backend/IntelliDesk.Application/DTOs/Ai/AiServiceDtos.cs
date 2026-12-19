using System.Text.Json.Serialization;

namespace IntelliDesk.Application.DTOs.Ai;

public class AiAnalyseTicketRequest
{
    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("impact")]
    public string Impact { get; set; } = "Medium";

    [JsonPropertyName("ticket_id")]
    public string? TicketId { get; set; }

    [JsonPropertyName("requester_id")]
    public string? RequesterId { get; set; }
}

public class AiAnalyseTicketResponse
{
    [JsonPropertyName("predicted_category")]
    public string PredictedCategory { get; set; } = string.Empty;

    [JsonPropertyName("predicted_priority")]
    public string PredictedPriority { get; set; } = string.Empty;

    [JsonPropertyName("recommended_department")]
    public string RecommendedDepartment { get; set; } = string.Empty;

    [JsonPropertyName("confidence")]
    public decimal Confidence { get; set; }

    [JsonPropertyName("confidence_band")]
    public string ConfidenceBand { get; set; } = string.Empty;

    [JsonPropertyName("rationale")]
    public string Rationale { get; set; } = string.Empty;

    [JsonPropertyName("analyst_troubleshooting_steps")]
    public string AnalystTroubleshootingSteps { get; set; } = string.Empty;

    [JsonPropertyName("requester_reply_draft")]
    public string RequesterReplyDraft { get; set; } = string.Empty;

    [JsonPropertyName("suggested_draft")]
    public string SuggestedDraft { get; set; } = string.Empty;

    [JsonPropertyName("model_version")]
    public string ModelVersion { get; set; } = string.Empty;

    [JsonPropertyName("sources")]
    public List<AiSourceItemDto> Sources { get; set; } = new();

    [JsonPropertyName("cited_articles")]
    public List<AiCitedArticleDto> CitedArticles { get; set; } = new();

    [JsonPropertyName("max_similarity")]
    public decimal MaxSimilarity { get; set; }

    [JsonPropertyName("abstention_triggered")]
    public bool AbstentionTriggered { get; set; }

    [JsonPropertyName("low_kb_match")]
    public bool LowKbMatch { get; set; }

    [JsonPropertyName("stripped_citations")]
    public List<string> StrippedCitations { get; set; } = new();
}

public class AiCitedArticleDto
{
    [JsonPropertyName("kb_id")]
    public string KbId { get; set; } = string.Empty;

    [JsonPropertyName("article_id")]
    public long ArticleId { get; set; }

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("section")]
    public string Section { get; set; } = string.Empty;

    [JsonPropertyName("excerpt")]
    public string Excerpt { get; set; } = string.Empty;
}

public class AiReindexArticleDto
{
    [JsonPropertyName("article_id")]
    public long ArticleId { get; set; }

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("category")]
    public string Category { get; set; } = string.Empty;

    [JsonPropertyName("body")]
    public string Body { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = "Published";
}

public class AiReindexRequest
{
    [JsonPropertyName("articles")]
    public List<AiReindexArticleDto> Articles { get; set; } = new();
}

public class AiSourceItemDto
{
    [JsonPropertyName("article_id")]
    public long ArticleId { get; set; }

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("retrieval_rank")]
    public int RetrievalRank { get; set; }

    [JsonPropertyName("similarity_score")]
    public decimal SimilarityScore { get; set; }
}

public class AiFeedbackPayload
{
    [JsonPropertyName("ticket_id")]
    public long TicketId { get; set; }

    [JsonPropertyName("analysis_id")]
    public long? AnalysisId { get; set; }

    [JsonPropertyName("review_status")]
    public string ReviewStatus { get; set; } = string.Empty;

    [JsonPropertyName("predicted_category")]
    public string? PredictedCategory { get; set; }

    [JsonPropertyName("final_category")]
    public string? FinalCategory { get; set; }

    [JsonPropertyName("predicted_priority")]
    public string? PredictedPriority { get; set; }

    [JsonPropertyName("final_priority")]
    public string? FinalPriority { get; set; }
}

public class AiGenerateResolutionRequest
{
    [JsonPropertyName("ticket_title")]
    public string TicketTitle { get; set; } = string.Empty;

    [JsonPropertyName("ticket_description")]
    public string TicketDescription { get; set; } = string.Empty;

    [JsonPropertyName("requester_name")]
    public string RequesterName { get; set; } = string.Empty;

    [JsonPropertyName("selected_steps")]
    public List<string> SelectedSteps { get; set; } = new();

    [JsonPropertyName("action_type")]
    public string ActionType { get; set; } = "resolve";
}

public class AiGenerateResolutionResponse
{
    [JsonPropertyName("resolution_summary")]
    public string ResolutionSummary { get; set; } = string.Empty;

    [JsonPropertyName("requester_message")]
    public string RequesterMessage { get; set; } = string.Empty;
}
