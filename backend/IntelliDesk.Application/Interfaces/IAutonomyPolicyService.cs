using IntelliDesk.Application.DTOs.Ai;
using IntelliDesk.Application.DTOs.Autonomy;

namespace IntelliDesk.Application.Interfaces;

public interface IAutonomyPolicyService
{
    Task<AgentSettingsDto> GetSettingsAsync(CancellationToken cancellationToken = default);

    Task<AgentSettingsDto> UpdateSettingsAsync(
        UpdateAgentSettingsRequest request,
        int adminUserId,
        CancellationToken cancellationToken = default);

    Task EvaluateAndApplyAsync(
        long ticketId,
        AiAnalyseTicketResponse aiResponse,
        string runId,
        long? aiAnalysisId = null,
        CancellationToken cancellationToken = default);

    Task<TicketAgentActionsResponseDto> GetTicketAgentActionsAsync(
        long ticketId,
        CancellationToken cancellationToken = default);

    Task<AgentActionProposalDto> ApproveProposalAsync(
        long ticketId,
        long proposalId,
        ApproveProposalRequest request,
        int userId,
        CancellationToken cancellationToken = default);

    Task<AgentActionProposalDto> RejectProposalAsync(
        long ticketId,
        long proposalId,
        RejectProposalRequest request,
        int userId,
        CancellationToken cancellationToken = default);

    Task<AgentActionProposalDto> UndoProposalAsync(
        long ticketId,
        long proposalId,
        int userId,
        CancellationToken cancellationToken = default);
}
