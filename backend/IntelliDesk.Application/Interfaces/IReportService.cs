using IntelliDesk.Application.DTOs.Reports;

namespace IntelliDesk.Application.Interfaces;

public interface IReportService
{
    Task<ReportSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default);
    Task<AiFeedbackSummaryDto> GetAiFeedbackSummaryAsync(CancellationToken cancellationToken = default);
}
