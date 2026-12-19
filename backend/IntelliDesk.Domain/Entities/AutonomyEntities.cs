namespace IntelliDesk.Domain.Entities;

public class AgentSettings
{
    public int Id { get; set; } = 1;
    public string Mode { get; set; } = "Shadow"; // Off, Shadow, Assisted, AutoTriage
    public decimal MinAutoExecuteConfidence { get; set; } = 0.80m;
    public decimal MinAutoExecuteSimilarity { get; set; } = 0.50m;
    public bool EnableAutoCategoryPriority { get; set; } = true;
    public bool EnableAutoAssign { get; set; } = true;
    public bool EnableDuplicateLink { get; set; } = true;
    public bool EnableAutoAckReply { get; set; } = false;
    public int? UpdatedByUserId { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public User? UpdatedByUser { get; set; }
}

public class AgentActionProposal
{
    public long Id { get; set; }
    public long TicketId { get; set; }
    public string RunId { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string ActionType { get; set; } = string.Empty;
    public int Tier { get; set; } // 0, 1, 2
    public string Status { get; set; } = "Proposed";
    public string PayloadJson { get; set; } = "{}";
    public string? PreviousStateJson { get; set; }
    public string Reason { get; set; } = string.Empty;
    public decimal? CalibratedConfidence { get; set; }
    public decimal? MaxSimilarity { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? DecidedAt { get; set; }
    public int? DecidedByUserId { get; set; }

    public Ticket Ticket { get; set; } = null!;
    public User? DecidedByUser { get; set; }
}
