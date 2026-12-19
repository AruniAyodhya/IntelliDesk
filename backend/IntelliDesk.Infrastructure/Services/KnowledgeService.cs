using IntelliDesk.Application.DTOs.Ai;
using IntelliDesk.Application.DTOs.Knowledge;
using IntelliDesk.Application.Exceptions;
using IntelliDesk.Application.Interfaces;
using IntelliDesk.Domain.Entities;
using IntelliDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IntelliDesk.Infrastructure.Services;

public class KnowledgeService : IKnowledgeService
{
    private readonly AppDbContext _db;
    private readonly IAiServiceClient _aiClient;
    private readonly ILogger<KnowledgeService> _logger;

    public KnowledgeService(
        AppDbContext db,
        IAiServiceClient aiClient,
        ILogger<KnowledgeService> logger)
    {
        _db = db;
        _aiClient = aiClient;
        _logger = logger;
    }

    public async Task<IReadOnlyList<KnowledgeArticleDto>> SearchArticlesAsync(
        string? keyword,
        int? categoryId,
        string currentUserRole,
        CancellationToken cancellationToken = default)
    {
        var query = _db.KnowledgeArticles
            .AsNoTracking()
            .Include(a => a.Category)
            .Include(a => a.Author)
            .AsQueryable();

        if (string.Equals(currentUserRole, "Employee", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(a => a.Status == "Published");
        }

        if (categoryId.HasValue)
        {
            query = query.Where(a => a.CategoryId == categoryId.Value);
        }

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim().ToLowerInvariant();
            query = query.Where(a =>
                a.Title.ToLower().Contains(kw) ||
                a.Body.ToLower().Contains(kw));
        }

        return await query
            .OrderByDescending(a => a.PublishedAt ?? a.ReviewedAt)
            .ThenByDescending(a => a.ArticleId)
            .Select(a => new KnowledgeArticleDto
            {
                ArticleId = a.ArticleId,
                Title = a.Title,
                Body = a.Body,
                CategoryId = a.CategoryId,
                CategoryName = a.Category.Name,
                Status = a.Status,
                AuthorId = a.AuthorId,
                AuthorName = a.Author.FullName,
                ReviewedAt = a.ReviewedAt,
                PublishedAt = a.PublishedAt
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<KnowledgeArticleDto> CreateDraftAsync(
        CreateKnowledgeArticleRequest request,
        int currentUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var category = await _db.Categories
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CategoryId == request.CategoryId && c.IsActive, cancellationToken)
            ?? throw new BusinessRuleException($"Category with ID {request.CategoryId} was not found or is inactive.");

        var author = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.UserId == currentUserId, cancellationToken)
            ?? throw new NotFoundException($"User with ID {currentUserId} was not found.");

        var article = new KnowledgeArticle
        {
            Title = request.Title.Trim(),
            Body = request.Body.Trim(),
            CategoryId = category.CategoryId,
            Status = "Draft",
            AuthorId = currentUserId
        };

        _db.KnowledgeArticles.Add(article);
        await _db.SaveChangesAsync(cancellationToken);

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = currentUserId,
            Action = "KNOWLEDGE_CREATED",
            EntityType = "KnowledgeArticle",
            EntityId = article.ArticleId.ToString(),
            Details = $"Created draft knowledge article '{article.Title}'.",
            IpAddress = Truncate(ipAddress, 45),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(cancellationToken);

        await SyncPublishedArticlesToAiAsync(currentUserId, ipAddress, cancellationToken);

        return new KnowledgeArticleDto
        {
            ArticleId = article.ArticleId,
            Title = article.Title,
            Body = article.Body,
            CategoryId = article.CategoryId,
            CategoryName = category.Name,
            Status = article.Status,
            AuthorId = article.AuthorId,
            AuthorName = author.FullName,
            ReviewedAt = article.ReviewedAt,
            PublishedAt = article.PublishedAt
        };
    }

    public async Task<KnowledgeArticleDto> PublishArticleAsync(
        long articleId,
        int currentUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var article = await _db.KnowledgeArticles
            .Include(a => a.Category)
            .Include(a => a.Author)
            .FirstOrDefaultAsync(a => a.ArticleId == articleId, cancellationToken)
            ?? throw new NotFoundException($"Knowledge article with ID {articleId} was not found.");

        var now = DateTime.UtcNow;
        article.Status = "Published";
        article.ReviewedAt ??= now;
        article.PublishedAt = now;

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = currentUserId,
            Action = "KNOWLEDGE_PUBLISHED",
            EntityType = "KnowledgeArticle",
            EntityId = article.ArticleId.ToString(),
            Details = $"Published knowledge article '{article.Title}'.",
            IpAddress = Truncate(ipAddress, 45),
            CreatedAt = now
        });

        await _db.SaveChangesAsync(cancellationToken);

        await SyncPublishedArticlesToAiAsync(currentUserId, ipAddress, cancellationToken);

        return new KnowledgeArticleDto
        {
            ArticleId = article.ArticleId,
            Title = article.Title,
            Body = article.Body,
            CategoryId = article.CategoryId,
            CategoryName = article.Category.Name,
            Status = article.Status,
            AuthorId = article.AuthorId,
            AuthorName = article.Author.FullName,
            ReviewedAt = article.ReviewedAt,
            PublishedAt = article.PublishedAt
        };
    }

    public async Task<KnowledgeArticleDto> ArchiveArticleAsync(
        long articleId,
        int currentUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var article = await _db.KnowledgeArticles
            .Include(a => a.Category)
            .Include(a => a.Author)
            .FirstOrDefaultAsync(a => a.ArticleId == articleId, cancellationToken)
            ?? throw new NotFoundException($"Knowledge article with ID {articleId} was not found.");

        var now = DateTime.UtcNow;
        article.Status = "Archived";

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = currentUserId,
            Action = "KNOWLEDGE_ARCHIVED",
            EntityType = "KnowledgeArticle",
            EntityId = article.ArticleId.ToString(),
            Details = $"Archived knowledge article '{article.Title}'.",
            IpAddress = Truncate(ipAddress, 45),
            CreatedAt = now
        });

        await _db.SaveChangesAsync(cancellationToken);
        await SyncPublishedArticlesToAiAsync(currentUserId, ipAddress, cancellationToken);

        return new KnowledgeArticleDto
        {
            ArticleId = article.ArticleId,
            Title = article.Title,
            Body = article.Body,
            CategoryId = article.CategoryId,
            CategoryName = article.Category.Name,
            Status = article.Status,
            AuthorId = article.AuthorId,
            AuthorName = article.Author.FullName,
            ReviewedAt = article.ReviewedAt,
            PublishedAt = article.PublishedAt
        };
    }

    private async Task SyncPublishedArticlesToAiAsync(
        int actorId,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        try
        {
            var published = await _db.KnowledgeArticles
                .AsNoTracking()
                .Include(a => a.Category)
                .Where(a => a.Status == "Published")
                .OrderBy(a => a.ArticleId)
                .Select(a => new AiReindexArticleDto
                {
                    ArticleId = a.ArticleId,
                    Title = a.Title,
                    Category = a.Category.Name,
                    Body = a.Body,
                    Status = a.Status
                })
                .ToListAsync(cancellationToken);

            var ok = await _aiClient.ReindexKnowledgeBaseAsync(published, cancellationToken);
            if (!ok)
            {
                await LogReindexWarningAsync(actorId, "AI service /api/ai/reindex returned a non-success status or was unreachable.", ipAddress, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Non-blocking KB reindex failed.");
            await LogReindexWarningAsync(actorId, $"AI reindex warning: {Truncate(ex.Message, 300)}", ipAddress, cancellationToken);
        }
    }

    private async Task LogReindexWarningAsync(
        int actorId,
        string details,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Action = "AI_REINDEX_WARNING",
            EntityType = "KnowledgeArticle",
            EntityId = "0",
            Details = details,
            IpAddress = Truncate(ipAddress, 45),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(cancellationToken);
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
            return value;

        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
