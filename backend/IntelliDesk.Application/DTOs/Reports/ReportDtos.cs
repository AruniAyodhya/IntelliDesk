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
