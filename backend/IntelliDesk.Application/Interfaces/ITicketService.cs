using IntelliDesk.Application.DTOs.Common;
using IntelliDesk.Application.DTOs.Tickets;

namespace IntelliDesk.Application.Interfaces;

public interface ITicketService
{
    Task<TicketDetailDto> CreateTicketAsync(
        CreateTicketRequest request,
        int currentUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<PagedResult<TicketSummaryDto>> GetTicketsAsync(
        TicketListQuery query,
        int currentUserId,
        string currentUserRole,
        CancellationToken cancellationToken = default);

    Task<TicketDetailDto> GetTicketByIdAsync(
        long ticketId,
        int currentUserId,
        string currentUserRole,
        CancellationToken cancellationToken = default);

    Task<TicketDetailDto> UpdateTicketAsync(
        long ticketId,
        UpdateTicketRequest request,
        int currentUserId,
        string currentUserRole,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<TicketCommentDto> AddCommentAsync(
        long ticketId,
        AddCommentRequest request,
        int currentUserId,
        string currentUserRole,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<AttachmentDto> AddAttachmentAsync(
        long ticketId,
        Stream fileStream,
        string fileName,
        string contentType,
        long sizeBytes,
        string uploadsRootPath,
        int currentUserId,
        string currentUserRole,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<AiAnalysisSummaryDto> ReviewAiAnalysisAsync(
        long ticketId,
        AiReviewRequest request,
        int currentUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<AiAnalysisSummaryDto> AnalyzeTicketAiAsync(
        long ticketId,
        int currentUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<GeneratedResolutionDto> GenerateResolutionAsync(
        long ticketId,
        GenerateResolutionRequest request,
        CancellationToken cancellationToken = default);
}
