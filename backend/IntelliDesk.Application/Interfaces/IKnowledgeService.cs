using IntelliDesk.Application.DTOs.Knowledge;

namespace IntelliDesk.Application.Interfaces;

public interface IKnowledgeService
{
    Task<IReadOnlyList<KnowledgeArticleDto>> SearchArticlesAsync(
        string? keyword,
        int? categoryId,
        string currentUserRole,
        CancellationToken cancellationToken = default);

    Task<KnowledgeArticleDto> CreateDraftAsync(
        CreateKnowledgeArticleRequest request,
        int currentUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<KnowledgeArticleDto> PublishArticleAsync(
        long articleId,
        int currentUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<KnowledgeArticleDto> ArchiveArticleAsync(
        long articleId,
        int currentUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
