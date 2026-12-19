namespace IntelliDesk.Application.DTOs.Autonomy;

public class AgentSettingsDto
{
    public int Id { get; set; } = 1;
    public string Mode { get; set; } = "Shadow";
    public decimal MinAutoExecuteConfidence { get; set; }
    public decimal MinAutoExecuteSimilarity { get; set; }
    public bool EnableAutoCategoryPriority { get; set; }
    public bool EnableAutoAssign { get; set; }
    public bool EnableDuplicateLink { get; set; }
    public bool EnableAutoAckReply { get; set; }
    public int? UpdatedByUserId { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class UpdateAgentSettingsRequest
{
    public string Mode { get; set; } = "Shadow";
    public decimal MinAutoExecuteConfidence { get; set; } = 0.80m;
    public decimal MinAutoExecuteSimilarity { get; set; } = 0.50m;
    public bool EnableAutoCategoryPriority { get; set; } = true;
    public bool EnableAutoAssign { get; set; } = true;
    public bool EnableDuplicateLink { get; set; } = true;
    public bool EnableAutoAckReply { get; set; } = false;
}

public class AgentActionProposalDto
{
    public long Id { get; set; }
    public long TicketId { get; set; }
    public string RunId { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string ActionType { get; set; } = string.Empty;
    public int Tier { get; set; }
    public string Status { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = "{}";
    public string? PreviousStateJson { get; set; }
    public string Reason { get; set; } = string.Empty;
    public decimal? CalibratedConfidence { get; set; }
    public decimal? MaxSimilarity { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DecidedAt { get; set; }
    public int? DecidedByUserId { get; set; }
    public string? ActorLabel { get; set; }
    public bool CanApprove { get; set; }
    public bool CanReject { get; set; }
    public bool CanUndo { get; set; }
}

public class TicketAgentActionsResponseDto
{
    public string CurrentMode { get; set; } = "Shadow";
    public int TicketHighestTier { get; set; }
    public string? LatestRunId { get; set; }
    public List<AgentActionProposalDto> Proposals { get; set; } = new();
}

public class ApproveProposalRequest
{
    public string? EditedMessage { get; set; }
}

public class RejectProposalRequest
{
    public string? Reason { get; set; }
}
