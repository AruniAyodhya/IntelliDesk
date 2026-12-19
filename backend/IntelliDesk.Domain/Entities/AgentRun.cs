namespace IntelliDesk.Domain.Entities;

public class AgentRun
{
    public long Id { get; set; }
    public string RunId { get; set; } = string.Empty;
    public long TicketId { get; set; }
    public long? AiAnalysisId { get; set; }
    public string AutonomyMode { get; set; } = "Shadow";
    public string? RouteSelected { get; set; }
    public decimal? RouteConfidence { get; set; }
    public string? RecommendedQueue { get; set; }
    public string? SuggestedSlaTier { get; set; }
    public int StepCount { get; set; }
    public string? StopReason { get; set; }
    public int RevisionCount { get; set; }
    public bool InjectionFlagged { get; set; }
    public bool AbstentionTriggered { get; set; }
    public bool LowKbMatch { get; set; }
    public string? EvaluatorStatus { get; set; }
    public decimal? EvaluatorScore { get; set; }
    public int? DecisionTier { get; set; }
    public decimal? MaxSimilarity { get; set; }
    public decimal? CalibratedConfidence { get; set; }
    public decimal? PreflightMs { get; set; }
    public decimal? AgentLoopMs { get; set; }
    public decimal? EvaluatorLatencyMs { get; set; }
    public decimal? TotalLatencyMs { get; set; }
    public string Outcome { get; set; } = "ShadowLogged";
    public string? SafetyFlagsJson { get; set; }
    public string? TraceStepsJson { get; set; }
    public string? ToolCallsJson { get; set; }
    public string? EvaluatorVerdictJson { get; set; }
    public string? AutoActionsTakenJson { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Ticket Ticket { get; set; } = null!;
    public AiAnalysis? AiAnalysis { get; set; }
}
