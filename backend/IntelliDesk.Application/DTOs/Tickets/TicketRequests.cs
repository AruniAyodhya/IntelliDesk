using System.ComponentModel.DataAnnotations;

namespace IntelliDesk.Application.DTOs.Tickets;

public class CreateTicketRequest
{
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required]
    public string Description { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int CategoryId { get; set; }

    [Required]
    [MaxLength(10)]
    public string Impact { get; set; } = "Medium";

    [MaxLength(10)]
    public string Priority { get; set; } = "Medium";
}

public class UpdateTicketRequest
{
    [MaxLength(30)]
    public string? Status { get; set; }

    [MaxLength(10)]
    public string? Priority { get; set; }

    public int? CategoryId { get; set; }

    public int? AssignedTo { get; set; }

    public int? AssigneeId { get; set; }

    [MaxLength(4000)]
    public string? ResolutionSummary { get; set; }
}

public class GenerateResolutionRequest
{
    public List<string> SelectedSteps { get; set; } = new();

    [Required]
    [MaxLength(20)]
    public string ActionType { get; set; } = "resolve";
}

public class AddCommentRequest
{
    [Required]
    public string Body { get; set; } = string.Empty;

    public bool IsInternal { get; set; } = false;
}

public class TicketListQuery
{
    public string? Status { get; set; }
    public string? Priority { get; set; }
    public int? CategoryId { get; set; }
    public int? AssignedTo { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
