namespace IntelliDesk.Application.DTOs.Notifications;

public class NotificationDto
{
    public long NotificationId { get; set; }
    public long? TicketId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ReadAt { get; set; }
}
