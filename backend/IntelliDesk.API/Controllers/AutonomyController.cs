using IntelliDesk.API.Extensions;
using IntelliDesk.Application.DTOs.Autonomy;
using IntelliDesk.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IntelliDesk.API.Controllers;

[ApiController]
public class AutonomyController : ControllerBase
{
    private readonly IAutonomyPolicyService _autonomyService;

    public AutonomyController(IAutonomyPolicyService autonomyService)
    {
        _autonomyService = autonomyService;
    }

    [HttpGet("api/admin/autonomy-settings")]
    [Authorize(Roles = "Admin,IT_Support")]
    public async Task<ActionResult<AgentSettingsDto>> GetSettings(CancellationToken cancellationToken)
    {
        var result = await _autonomyService.GetSettingsAsync(cancellationToken);
        return Ok(result);
    }

    [HttpPut("api/admin/autonomy-settings")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<AgentSettingsDto>> UpdateSettings(
        [FromBody] UpdateAgentSettingsRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var result = await _autonomyService.UpdateSettingsAsync(request, userId, cancellationToken);
        return Ok(result);
    }

    [HttpGet("api/tickets/{ticketId:long}/agent-actions")]
    [Authorize(Roles = "Admin,IT_Support")]
    public async Task<ActionResult<TicketAgentActionsResponseDto>> GetTicketAgentActions(
        long ticketId,
        CancellationToken cancellationToken)
    {
        var result = await _autonomyService.GetTicketAgentActionsAsync(ticketId, cancellationToken);
        return Ok(result);
    }

    [HttpPost("api/tickets/{ticketId:long}/agent-actions/{proposalId:long}/approve")]
    [Authorize(Roles = "Admin,IT_Support")]
    public async Task<ActionResult<AgentActionProposalDto>> ApproveProposal(
        long ticketId,
        long proposalId,
        [FromBody] ApproveProposalRequest? request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var result = await _autonomyService.ApproveProposalAsync(
            ticketId,
            proposalId,
            request ?? new ApproveProposalRequest(),
            userId,
            cancellationToken);
        return Ok(result);
    }

    [HttpPost("api/tickets/{ticketId:long}/agent-actions/{proposalId:long}/reject")]
    [Authorize(Roles = "Admin,IT_Support")]
    public async Task<ActionResult<AgentActionProposalDto>> RejectProposal(
        long ticketId,
        long proposalId,
        [FromBody] RejectProposalRequest? request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var result = await _autonomyService.RejectProposalAsync(
            ticketId,
            proposalId,
            request ?? new RejectProposalRequest(),
            userId,
            cancellationToken);
        return Ok(result);
    }

    [HttpPost("api/tickets/{ticketId:long}/agent-actions/{proposalId:long}/undo")]
    [Authorize(Roles = "Admin,IT_Support")]
    public async Task<ActionResult<AgentActionProposalDto>> UndoProposal(
        long ticketId,
        long proposalId,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var result = await _autonomyService.UndoProposalAsync(ticketId, proposalId, userId, cancellationToken);
        return Ok(result);
    }
}
