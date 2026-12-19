namespace IntelliDesk.Application.DTOs.Reports;

public class ReportSummaryDto
{
    public int TotalTickets { get; set; }
    public double AverageResolutionHours { get; set; }
    public IReadOnlyList<NamedCountDto> ByStatus { get; set; } = Array.Empty<NamedCountDto>();
    public IReadOnlyList<NamedCountDto> ByCategory { get; set; } = Array.Empty<NamedCountDto>();
    public IReadOnlyList<NamedCountDto> ByPriority { get; set; } = Array.Empty<NamedCountDto>();
}

public class NamedCountDto
{
    public string Name { get; set; } = string.Empty;
    public int Count { get; set; }
}

public class AiFeedbackSummaryDto
{
    public int TotalReviews { get; set; }
    public int AcceptedCount { get; set; }
    public int EditedCount { get; set; }
    public int RejectedCount { get; set; }
    public IReadOnlyList<AiFeedbackCategoryRateDto> ByCategory { get; set; } = Array.Empty<AiFeedbackCategoryRateDto>();
}

public class AiFeedbackCategoryRateDto
{
    public string CategoryName { get; set; } = string.Empty;
    public int Total { get; set; }
    public int Accepted { get; set; }
    public int Edited { get; set; }
    public int Rejected { get; set; }
    public double AcceptRate { get; set; }
    public double EditRate { get; set; }
    public double RejectRate { get; set; }
}
