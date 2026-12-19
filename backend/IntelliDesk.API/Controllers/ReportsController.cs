using IntelliDesk.Application.DTOs.Reports;
using IntelliDesk.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IntelliDesk.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "IT_Support,Admin")]
public class ReportsController : ControllerBase
{
    private readonly IReportService _reportService;

    public ReportsController(IReportService reportService)
    {
        _reportService = reportService;
    }

    [HttpGet("summary")]
    [ProducesResponseType(typeof(ReportSummaryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ReportSummaryDto>> GetSummary(CancellationToken cancellationToken)
    {
        var summary = await _reportService.GetSummaryAsync(cancellationToken);
        return Ok(summary);
    }

    [HttpGet("ai-feedback")]
    [ProducesResponseType(typeof(AiFeedbackSummaryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AiFeedbackSummaryDto>> GetAiFeedbackSummary(CancellationToken cancellationToken)
    {
        var summary = await _reportService.GetAiFeedbackSummaryAsync(cancellationToken);
        return Ok(summary);
    }
}
