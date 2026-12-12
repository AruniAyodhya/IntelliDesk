using System.ComponentModel.DataAnnotations;

namespace IntelliDesk.Application.DTOs.Tickets;

public class AiReviewRequest
{
    [Required]
    [MaxLength(20)]
    public string ReviewStatus { get; set; } = string.Empty; // Accepted, Edited, Rejected

    public int? CategoryId { get; set; }

    [MaxLength(10)]
    public string? Priority { get; set; }
}
