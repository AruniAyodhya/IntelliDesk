namespace IntelliDesk.Domain.Entities;

public class Ticket
{
    public long TicketId { get; set; }
    public string TicketRef { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int RequesterId { get; set; }
    public int? AssignedTo { get; set; }
    public int CategoryId { get; set; }
    public int StatusId { get; set; }
    public string Priority { get; set; } = "Medium"; // Low, Medium, High, Critical
    public string Impact { get; set; } = "Medium";   // Low, Medium, High
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAt { get; set; }
    public DateTime? ClosedAt { get; set; }

    // Navigation properties
    public User Requester { get; set; } = null!;
    public User? Assignee { get; set; }
    public Category Category { get; set; } = null!;
    public TicketStatus Status { get; set; } = null!;
    public ICollection<TicketComment> Comments { get; set; } = new List<TicketComment>();
    public ICollection<Attachment> Attachments { get; set; } = new List<Attachment>();
    public ICollection<TicketHistory> History { get; set; } = new List<TicketHistory>();
    public ICollection<AiAnalysis> AiAnalyses { get; set; } = new List<AiAnalysis>();
}

public class TicketComment
{
    public long CommentId { get; set; }
    public long TicketId { get; set; }
    public int AuthorId { get; set; }
    public string Body { get; set; } = string.Empty;
    public bool IsInternal { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Ticket Ticket { get; set; } = null!;
    public User Author { get; set; } = null!;
}

public class Attachment
{
    public long AttachmentId { get; set; }
    public long TicketId { get; set; }
    public int UploadedBy { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string StorageKey { get; set; } = string.Empty;
    public string MimeType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Ticket Ticket { get; set; } = null!;
    public User Uploader { get; set; } = null!;
}

public class Notification
{
    public long NotificationId { get; set; }
    public int UserId { get; set; }
    public long? TicketId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public bool IsRead { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAt { get; set; }

    public User User { get; set; } = null!;
    public Ticket? Ticket { get; set; }
}

public class TicketHistory
{
    public long HistoryId { get; set; }
    public long TicketId { get; set; }
    public int ChangedBy { get; set; }
    public string FieldName { get; set; } = string.Empty;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;

    public Ticket Ticket { get; set; } = null!;
    public User Actor { get; set; } = null!;
}