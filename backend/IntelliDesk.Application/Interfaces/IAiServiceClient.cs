using IntelliDesk.Application.DTOs.Ai;

namespace IntelliDesk.Application.Interfaces;

public interface IAiServiceClient
{
    Task<AiAnalyseTicketResponse?> AnalyseTicketAsync(
        AiAnalyseTicketRequest request,
        CancellationToken cancellationToken = default);

    Task SendFeedbackAsync(
        AiFeedbackPayload payload,
        CancellationToken cancellationToken = default);

    Task<AiGenerateResolutionResponse?> GenerateResolutionAsync(
        AiGenerateResolutionRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> ReindexKnowledgeBaseAsync(
        IEnumerable<AiReindexArticleDto> publishedArticles,
        CancellationToken cancellationToken = default);
}
