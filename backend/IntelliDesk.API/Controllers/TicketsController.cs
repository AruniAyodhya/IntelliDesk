using IntelliDesk.API.Extensions;
using IntelliDesk.Application.DTOs.Common;
using IntelliDesk.Application.DTOs.Tickets;
using IntelliDesk.Application.Exceptions;
using IntelliDesk.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IntelliDesk.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class TicketsController : ControllerBase
{
    private readonly ITicketService _ticketService;
    private readonly IWebHostEnvironment _env;

    public TicketsController(ITicketService ticketService, IWebHostEnvironment env)
    {
        _ticketService = ticketService;
        _env = env;
    }

    [HttpPost]
    [ProducesResponseType(typeof(TicketDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TicketDetailDto>> Create(
        [FromBody] CreateTicketRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var ipAddress = Request.GetClientIpAddress(HttpContext);

        var created = await _ticketService.CreateTicketAsync(request, userId, ipAddress, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.TicketId }, created);
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<TicketSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<TicketSummaryDto>>> GetAll(
        [FromQuery] TicketListQuery query,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var role = User.GetUserRole();

        var result = await _ticketService.GetTicketsAsync(query, userId, role, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:long}")]
    [ProducesResponseType(typeof(TicketDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TicketDetailDto>> GetById(
        long id,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var role = User.GetUserRole();

        var ticket = await _ticketService.GetTicketByIdAsync(id, userId, role, cancellationToken);
        return Ok(ticket);
    }

    [HttpPatch("{id:long}")]
    [ProducesResponseType(typeof(TicketDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TicketDetailDto>> Update(
        long id,
        [FromBody] UpdateTicketRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var role = User.GetUserRole();
        var ipAddress = Request.GetClientIpAddress(HttpContext);

        var updated = await _ticketService.UpdateTicketAsync(id, request, userId, role, ipAddress, cancellationToken);
        return Ok(updated);
    }

    [HttpPost("{id:long}/comments")]
    [ProducesResponseType(typeof(TicketCommentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TicketCommentDto>> AddComment(
        long id,
        [FromBody] AddCommentRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var role = User.GetUserRole();
        var ipAddress = Request.GetClientIpAddress(HttpContext);

        var comment = await _ticketService.AddCommentAsync(id, request, userId, role, ipAddress, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id }, comment);
    }

    [HttpPost("{id:long}/attachments")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(AttachmentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AttachmentDto>> UploadAttachment(
        long id,
        IFormFile? file,
        CancellationToken cancellationToken)
    {
        if (file is null)
            throw new BusinessRuleException("A file must be provided.");

        var userId = User.GetUserId();
        var role = User.GetUserRole();
        var ipAddress = Request.GetClientIpAddress(HttpContext);
        var uploadsRoot = Path.Combine(_env.ContentRootPath, "uploads");

        await using var stream = file.OpenReadStream();
        var attachment = await _ticketService.AddAttachmentAsync(
            id,
            stream,
            file.FileName,
            file.ContentType,
            file.Length,
            uploadsRoot,
            userId,
            role,
            ipAddress,
            cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id }, attachment);
    }

    [HttpPost("{id:long}/ai-review")]
    [Authorize(Roles = "IT_Support,Admin")]
    [ProducesResponseType(typeof(AiAnalysisSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AiAnalysisSummaryDto>> ReviewAiAnalysis(
        long id,
        [FromBody] AiReviewRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var ipAddress = Request.GetClientIpAddress(HttpContext);

        var result = await _ticketService.ReviewAiAnalysisAsync(id, request, userId, ipAddress, cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:long}/ai-analyze")]
    [Authorize(Roles = "IT_Support,Admin")]
    [ProducesResponseType(typeof(AiAnalysisSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AiAnalysisSummaryDto>> RunAiAnalysis(
        long id,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var ipAddress = Request.GetClientIpAddress(HttpContext);

        var result = await _ticketService.AnalyzeTicketAiAsync(id, userId, ipAddress, cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:long}/ai-generate-resolution")]
    [Authorize(Roles = "IT_Support,Admin")]
    [ProducesResponseType(typeof(GeneratedResolutionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GeneratedResolutionDto>> GenerateResolution(
        long id,
        [FromBody] GenerateResolutionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _ticketService.GenerateResolutionAsync(id, request, cancellationToken);
        return Ok(result);
    }
}
