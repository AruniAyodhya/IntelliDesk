using System.Text.Json;
using IntelliDesk.Application.DTOs.Ai;
using IntelliDesk.Application.DTOs.Common;
using IntelliDesk.Application.DTOs.Tickets;
using IntelliDesk.Application.Exceptions;
using IntelliDesk.Application.Interfaces;
using IntelliDesk.Domain.Entities;
using IntelliDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace IntelliDesk.Infrastructure.Services;

public class TicketService : ITicketService
{
    private const long MaxAttachmentBytes = 5 * 1024 * 1024; // 5 MB

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".pdf", ".txt", ".docx"
    };

    private static readonly HashSet<string> AllowedPriorities = new(StringComparer.OrdinalIgnoreCase)
    {
        "Low", "Medium", "High", "Critical"
    };

    private static readonly HashSet<string> AllowedImpacts = new(StringComparer.OrdinalIgnoreCase)
    {
        "Low", "Medium", "High"
    };

    private static readonly HashSet<string> AllowedReviewStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Accepted", "Edited", "Rejected"
    };

    private static readonly Dictionary<string, HashSet<string>> AllowedStatusTransitions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["New"] = new(StringComparer.OrdinalIgnoreCase) { "Triaged", "Assigned", "In Progress" },
            ["Triaged"] = new(StringComparer.OrdinalIgnoreCase) { "Assigned", "In Progress" },
            ["Assigned"] = new(StringComparer.OrdinalIgnoreCase) { "In Progress", "Resolved" },
            ["In Progress"] = new(StringComparer.OrdinalIgnoreCase) { "Resolved" },
            ["Resolved"] = new(StringComparer.OrdinalIgnoreCase) { "Closed", "In Progress" },
            ["Closed"] = new(StringComparer.OrdinalIgnoreCase) { "In Progress" }
        };

    private readonly AppDbContext _db;
    private readonly IAiServiceClient _aiClient;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<TicketService> _logger;

    public TicketService(
        AppDbContext db,
        IAiServiceClient aiClient,
        IServiceScopeFactory scopeFactory,
        ILogger<TicketService> logger)
    {
        _db = db;
        _aiClient = aiClient;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task<TicketDetailDto> CreateTicketAsync(
        CreateTicketRequest request,
        int currentUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var impact = NormalizeAllowedValue(request.Impact, AllowedImpacts, "Impact");
        var priority = string.IsNullOrWhiteSpace(request.Priority)
            ? "Medium"
            : NormalizeAllowedValue(request.Priority, AllowedPriorities, "Priority");

        var categoryExists = await _db.Categories
            .AnyAsync(c => c.CategoryId == request.CategoryId && c.IsActive, cancellationToken);
        if (!categoryExists)
            throw new BusinessRuleException($"Category with ID {request.CategoryId} was not found or is inactive.");

        var newStatus = await _db.TicketStatuses
            .FirstOrDefaultAsync(s => s.StatusName == "New", cancellationToken)
            ?? throw new InvalidOperationException("Initial ticket status 'New' is not configured.");

        var now = DateTime.UtcNow;
        var truncatedIp = Truncate(ipAddress, 45);

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

        var ticketRef = await GenerateTicketRefAsync(now.Year, cancellationToken);

        var ticket = new Ticket
        {
            TicketRef = ticketRef,
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            RequesterId = currentUserId,
            CategoryId = request.CategoryId,
            StatusId = newStatus.StatusId,
            Priority = priority,
            Impact = impact,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Tickets.Add(ticket);
        await _db.SaveChangesAsync(cancellationToken);

        _db.TicketHistories.Add(new TicketHistory
        {
            TicketId = ticket.TicketId,
            ChangedBy = currentUserId,
            FieldName = "Status",
            OldValue = null,
            NewValue = newStatus.StatusName,
            ChangedAt = now
        });

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = currentUserId,
            Action = "TICKET_CREATED",
            EntityType = "Ticket",
            EntityId = ticket.TicketId.ToString(),
            Details = $"Created ticket {ticket.TicketRef} ('{Truncate(ticket.Title, 100)}').",
            IpAddress = truncatedIp,
            CreatedAt = now
        });

        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _ = TriggerAiAnalysisInBackgroundAsync(
            ticket.TicketId,
            ticket.RequesterId,
            ticket.Title,
            ticket.Description,
            ticket.Impact);

        return await LoadTicketDetailAsync(ticket.TicketId, includeInternalComments: true, cancellationToken);
    }

    public async Task<PagedResult<TicketSummaryDto>> GetTicketsAsync(
        TicketListQuery query,
        int currentUserId,
        string currentUserRole,
        CancellationToken cancellationToken = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize is < 1 or > 100 ? 20 : query.PageSize;

        var ticketsQuery = _db.Tickets
            .AsNoTracking()
            .Include(t => t.Status)
            .Include(t => t.Category)
            .Include(t => t.Requester)
            .Include(t => t.Assignee)
            .AsQueryable();

        if (IsEmployee(currentUserRole))
        {
            ticketsQuery = ticketsQuery.Where(t => t.RequesterId == currentUserId);
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var statusFilter = query.Status.Trim().ToLowerInvariant();
            ticketsQuery = ticketsQuery.Where(t => t.Status.StatusName.ToLower() == statusFilter);
        }

        if (!string.IsNullOrWhiteSpace(query.Priority))
        {
            var priorityFilter = query.Priority.Trim().ToLowerInvariant();
            ticketsQuery = ticketsQuery.Where(t => t.Priority.ToLower() == priorityFilter);
        }

        if (query.CategoryId.HasValue)
        {
            ticketsQuery = ticketsQuery.Where(t => t.CategoryId == query.CategoryId.Value);
        }

        if (query.AssignedTo.HasValue)
        {
            ticketsQuery = ticketsQuery.Where(t => t.AssignedTo == query.AssignedTo.Value);
        }

        var totalCount = await ticketsQuery.CountAsync(cancellationToken);

        var items = await ticketsQuery
            .OrderByDescending(t => t.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new TicketSummaryDto
            {
                TicketId = t.TicketId,
                TicketRef = t.TicketRef,
                Title = t.Title,
                Status = t.Status.StatusName,
                Priority = t.Priority,
                Impact = t.Impact,
                CategoryId = t.CategoryId,
                CategoryName = t.Category.Name,
                RequesterId = t.RequesterId,
                RequesterName = t.Requester.FullName,
                AssignedTo = t.AssignedTo,
                AssigneeName = t.Assignee != null ? t.Assignee.FullName : null,
                CreatedAt = t.CreatedAt,
                UpdatedAt = t.UpdatedAt,
                ResolvedAt = t.ResolvedAt,
                ClosedAt = t.ClosedAt
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<TicketSummaryDto>
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<TicketDetailDto> GetTicketByIdAsync(
        long ticketId,
        int currentUserId,
        string currentUserRole,
        CancellationToken cancellationToken = default)
    {
        var isEmployee = IsEmployee(currentUserRole);
        var detail = await LoadTicketDetailAsync(ticketId, includeInternalComments: !isEmployee, cancellationToken);

        if (isEmployee && detail.RequesterId != currentUserId)
            throw new ForbiddenException("You do not have permission to view this ticket.");

        return detail;
    }

    public async Task<TicketDetailDto> UpdateTicketAsync(
        long ticketId,
        UpdateTicketRequest request,
        int currentUserId,
        string currentUserRole,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var ticket = await _db.Tickets
            .Include(t => t.Status)
            .Include(t => t.Category)
            .Include(t => t.Assignee)
            .FirstOrDefaultAsync(t => t.TicketId == ticketId, cancellationToken)
            ?? throw new NotFoundException($"Ticket with ID {ticketId} was not found.");

        var now = DateTime.UtcNow;
        var truncatedIp = Truncate(ipAddress, 45);
        var isEmployee = IsEmployee(currentUserRole);

        if (string.Equals(ticket.Status.StatusName, "Closed", StringComparison.OrdinalIgnoreCase))
        {
            if (isEmployee)
                throw new BusinessRuleException("Closed tickets are read-only and cannot be modified.");

            var normalizedTarget = string.Equals(request.Status?.Trim(), "Reopened", StringComparison.OrdinalIgnoreCase)
                ? "In Progress"
                : request.Status?.Trim();

            var onlyReopening = string.Equals(normalizedTarget, "In Progress", StringComparison.OrdinalIgnoreCase)
                && request.Priority is null
                && !request.CategoryId.HasValue
                && !request.AssignedTo.HasValue
                && !request.AssigneeId.HasValue;

            if (!onlyReopening)
                throw new BusinessRuleException("Closed tickets are read-only and must be reopened before editing.");
        }

        if (isEmployee)
        {
            await HandleEmployeeReopenAsync(ticket, request, currentUserId, truncatedIp, now, cancellationToken);
        }
        else
        {
            await HandleSupportUpdateAsync(ticket, request, currentUserId, truncatedIp, now, cancellationToken);
        }

        await _db.SaveChangesAsync(cancellationToken);

        return await LoadTicketDetailAsync(ticket.TicketId, includeInternalComments: !isEmployee, cancellationToken);
    }

    public async Task<TicketCommentDto> AddCommentAsync(
        long ticketId,
        AddCommentRequest request,
        int currentUserId,
        string currentUserRole,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var ticket = await _db.Tickets
            .AsNoTracking()
            .Include(t => t.Requester)
            .FirstOrDefaultAsync(t => t.TicketId == ticketId, cancellationToken)
            ?? throw new NotFoundException($"Ticket with ID {ticketId} was not found.");

        var isEmployee = IsEmployee(currentUserRole);

        if (isEmployee && ticket.RequesterId != currentUserId)
            throw new ForbiddenException("You do not have permission to comment on this ticket.");

        if (isEmployee && request.IsInternal)
            throw new ForbiddenException("Only IT Support or Admin users can add internal comments.");

        var author = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.UserId == currentUserId, cancellationToken)
            ?? throw new NotFoundException($"User with ID {currentUserId} was not found.");

        var now = DateTime.UtcNow;
        var comment = new TicketComment
        {
            TicketId = ticketId,
            AuthorId = currentUserId,
            Body = request.Body.Trim(),
            IsInternal = request.IsInternal,
            CreatedAt = now
        };

        _db.TicketComments.Add(comment);

        if (!request.IsInternal)
        {
            _db.TicketHistories.Add(new TicketHistory
            {
                TicketId = ticketId,
                ChangedBy = currentUserId,
                FieldName = "PublicReply",
                OldValue = null,
                NewValue = Truncate(comment.Body, 4000),
                ChangedAt = now
            });

            if (ticket.RequesterId != currentUserId)
            {
                _db.Notifications.Add(new Notification
                {
                    UserId = ticket.RequesterId,
                    TicketId = ticketId,
                    Type = "TICKET_COMMENT",
                    Message = $"New reply on ticket {ticket.TicketRef} from {author.FullName}.",
                    IsRead = false,
                    CreatedAt = now
                });

                _logger.LogInformation(
                    "[EMAIL SENT] To: {RequesterEmail} | Subject: Re: {TicketRef} - {Title}",
                    ticket.Requester.Email,
                    ticket.TicketRef,
                    ticket.Title);
            }
        }

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = currentUserId,
            Action = "TICKET_COMMENT_ADDED",
            EntityType = "Ticket",
            EntityId = ticketId.ToString(),
            Details = $"Added {(request.IsInternal ? "internal" : "public")} comment to ticket {ticket.TicketRef}.",
            IpAddress = Truncate(ipAddress, 45),
            CreatedAt = now
        });

        await _db.SaveChangesAsync(cancellationToken);

        return new TicketCommentDto
        {
            CommentId = comment.CommentId,
            AuthorId = comment.AuthorId,
            AuthorName = author.FullName,
            Body = comment.Body,
            IsInternal = comment.IsInternal,
            CreatedAt = comment.CreatedAt
        };
    }

    public async Task<AttachmentDto> AddAttachmentAsync(
        long ticketId,
        Stream fileStream,
        string fileName,
        string contentType,
        long sizeBytes,
        string uploadsRootPath,
        int currentUserId,
        string currentUserRole,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var ticket = await _db.Tickets
            .AsNoTracking()
            .Include(t => t.Requester)
            .FirstOrDefaultAsync(t => t.TicketId == ticketId, cancellationToken)
            ?? throw new NotFoundException($"Ticket with ID {ticketId} was not found.");

        if (IsEmployee(currentUserRole) && ticket.RequesterId != currentUserId)
            throw new ForbiddenException("You do not have permission to upload attachments to this ticket.");

        if (sizeBytes <= 0)
            throw new BusinessRuleException("Uploaded file is empty.");

        if (sizeBytes > MaxAttachmentBytes)
            throw new BusinessRuleException("File size exceeds the maximum allowed limit of 5 MB.");

        var safeFileName = Path.GetFileName(fileName);
        var extension = Path.GetExtension(safeFileName);
        if (string.IsNullOrWhiteSpace(extension) || !AllowedExtensions.Contains(extension))
            throw new BusinessRuleException("Invalid file type. Allowed extensions are: .png, .jpg, .pdf, .txt, .docx.");

        var uploader = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.UserId == currentUserId, cancellationToken)
            ?? throw new NotFoundException($"User with ID {currentUserId} was not found.");

        Directory.CreateDirectory(uploadsRootPath);
        var storageKey = $"{ticket.TicketRef}_{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        var physicalPath = Path.Combine(uploadsRootPath, storageKey);

        await using (var targetStream = new FileStream(physicalPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            await fileStream.CopyToAsync(targetStream, cancellationToken);
        }

        var now = DateTime.UtcNow;
        var attachment = new Attachment
        {
            TicketId = ticketId,
            UploadedBy = currentUserId,
            FileName = Truncate(safeFileName, 255)!,
            StorageKey = storageKey,
            MimeType = Truncate(string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType, 100)!,
            SizeBytes = sizeBytes,
            CreatedAt = now
        };

        _db.Attachments.Add(attachment);
        _db.AuditLogs.Add(new AuditLog
        {
            UserId = currentUserId,
            Action = "ATTACHMENT_UPLOADED",
            EntityType = "Ticket",
            EntityId = ticketId.ToString(),
            Details = $"Uploaded attachment '{attachment.FileName}' ({sizeBytes} bytes) to ticket {ticket.TicketRef}.",
            IpAddress = Truncate(ipAddress, 45),
            CreatedAt = now
        });

        await _db.SaveChangesAsync(cancellationToken);

        return new AttachmentDto
        {
            AttachmentId = attachment.AttachmentId,
            FileName = attachment.FileName,
            StorageKey = attachment.StorageKey,
            MimeType = attachment.MimeType,
            SizeBytes = attachment.SizeBytes,
            UploadedBy = attachment.UploadedBy,
            UploaderName = uploader.FullName,
            CreatedAt = attachment.CreatedAt
        };
    }

    public async Task<AiAnalysisSummaryDto> ReviewAiAnalysisAsync(
        long ticketId,
        AiReviewRequest request,
        int currentUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var reviewStatus = NormalizeAllowedValue(request.ReviewStatus, AllowedReviewStatuses, "ReviewStatus");

        var ticket = await _db.Tickets
            .Include(t => t.Status)
            .Include(t => t.Category)
            .Include(t => t.AiAnalyses).ThenInclude(a => a.PredictedCategory)
            .Include(t => t.AiAnalyses).ThenInclude(a => a.RecommendedDepartment)
            .Include(t => t.AiAnalyses).ThenInclude(a => a.Sources).ThenInclude(s => s.Article)
            .FirstOrDefaultAsync(t => t.TicketId == ticketId, cancellationToken)
            ?? throw new NotFoundException($"Ticket with ID {ticketId} was not found.");

        if (string.Equals(ticket.Status.StatusName, "Closed", StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("Closed tickets are read-only and cannot be modified.");

        var latestAnalysis = ticket.AiAnalyses
            .OrderByDescending(a => a.CreatedAt)
            .FirstOrDefault()
            ?? throw new NotFoundException($"No AI analysis found for ticket ID {ticketId}.");

        var now = DateTime.UtcNow;
        latestAnalysis.ReviewStatus = reviewStatus;
        latestAnalysis.ReviewedBy = currentUserId;
        latestAnalysis.ReviewedAt = now;

        if (!string.Equals(reviewStatus, "Rejected", StringComparison.OrdinalIgnoreCase))
        {
            if (request.CategoryId.HasValue && request.CategoryId.Value != ticket.CategoryId)
            {
                var newCategory = await _db.Categories
                    .FirstOrDefaultAsync(c => c.CategoryId == request.CategoryId.Value && c.IsActive, cancellationToken)
                    ?? throw new BusinessRuleException($"Category with ID {request.CategoryId.Value} was not found or is inactive.");

                _db.TicketHistories.Add(new TicketHistory
                {
                    TicketId = ticket.TicketId,
                    ChangedBy = currentUserId,
                    FieldName = "Category",
                    OldValue = ticket.Category.Name,
                    NewValue = newCategory.Name,
                    ChangedAt = now
                });

                ticket.CategoryId = newCategory.CategoryId;
                ticket.UpdatedAt = now;
            }

            if (!string.IsNullOrWhiteSpace(request.Priority))
            {
                var newPriority = NormalizeAllowedValue(request.Priority, AllowedPriorities, "Priority");
                if (!string.Equals(ticket.Priority, newPriority, StringComparison.OrdinalIgnoreCase))
                {
                    _db.TicketHistories.Add(new TicketHistory
                    {
                        TicketId = ticket.TicketId,
                        ChangedBy = currentUserId,
                        FieldName = "Priority",
                        OldValue = ticket.Priority,
                        NewValue = newPriority,
                        ChangedAt = now
                    });

                    ticket.Priority = newPriority;
                    ticket.UpdatedAt = now;
                }
            }
        }

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = currentUserId,
            Action = $"AI_FEEDBACK_{reviewStatus.ToUpperInvariant()}",
            EntityType = "AiAnalysis",
            EntityId = latestAnalysis.AnalysisId.ToString(),
            Details = $"Reviewed AI analysis for ticket {ticket.TicketRef} (Category: {ticket.Category.Name}) with status '{reviewStatus}'.",
            IpAddress = Truncate(ipAddress, 45),
            CreatedAt = now
        });

        await _db.SaveChangesAsync(cancellationToken);

        var finalCategoryName = request.CategoryId.HasValue
            ? await _db.Categories
                .AsNoTracking()
                .Where(c => c.CategoryId == ticket.CategoryId)
                .Select(c => c.Name)
                .FirstOrDefaultAsync(cancellationToken) ?? ticket.Category.Name
            : ticket.Category.Name;

        var feedbackPayload = new AiFeedbackPayload
        {
            TicketId = ticket.TicketId,
            AnalysisId = latestAnalysis.AnalysisId,
            ReviewStatus = latestAnalysis.ReviewStatus,
            PredictedCategory = latestAnalysis.PredictedCategory?.Name,
            FinalCategory = finalCategoryName,
            PredictedPriority = latestAnalysis.PredictedPriority,
            FinalPriority = ticket.Priority
        };
        _ = SendFeedbackInBackgroundAsync(feedbackPayload);

        return new AiAnalysisSummaryDto
        {
            AnalysisId = latestAnalysis.AnalysisId,
            ModelVersion = latestAnalysis.ModelVersion,
            PredictedCategoryId = latestAnalysis.PredictedCategoryId,
            PredictedCategoryName = latestAnalysis.PredictedCategory?.Name,
            PredictedPriority = latestAnalysis.PredictedPriority,
            RecommendedDepartmentId = latestAnalysis.RecommendedDepartmentId,
            RecommendedDepartmentName = latestAnalysis.RecommendedDepartment?.Name,
            Confidence = latestAnalysis.Confidence,
            Rationale = latestAnalysis.Rationale,
            SuggestedDraft = latestAnalysis.SuggestedDraft,
            AnalystTroubleshootingSteps = latestAnalysis.AnalystTroubleshootingSteps,
            RequesterReplyDraft = latestAnalysis.RequesterReplyDraft ?? latestAnalysis.SuggestedDraft,
            MaxSimilarity = latestAnalysis.MaxSimilarity,
            AbstentionTriggered = latestAnalysis.AbstentionTriggered,
            LowKbMatch = latestAnalysis.LowKbMatch,
            StrippedCitations = DeserializeList<string>(latestAnalysis.StrippedCitationsJson),
            CitedArticles = DeserializeList<CitedArticleItemDto>(latestAnalysis.CitedArticlesJson),
            ReviewStatus = latestAnalysis.ReviewStatus,
            ReviewedBy = latestAnalysis.ReviewedBy,
            ReviewedAt = latestAnalysis.ReviewedAt,
            CreatedAt = latestAnalysis.CreatedAt,
            Sources = latestAnalysis.Sources
                .OrderBy(s => s.RetrievalRank)
                .Select(s => new AiAnalysisSourceDto
                {
                    ArticleId = s.ArticleId,
                    ArticleTitle = s.Article.Title,
                    RetrievalRank = s.RetrievalRank,
                    SimilarityScore = s.SimilarityScore
                })
                .ToList()
        };
    }

    private async Task HandleEmployeeReopenAsync(
        Ticket ticket,
        UpdateTicketRequest request,
        int currentUserId,
        string? truncatedIp,
        DateTime now,
        CancellationToken cancellationToken)
    {
        if (ticket.RequesterId != currentUserId)
            throw new ForbiddenException("You can only modify your own tickets.");

        if (request.Priority is not null || request.CategoryId.HasValue || request.AssignedTo.HasValue)
            throw new ForbiddenException("Employees cannot change priority, category, or assignment.");

        if (!string.Equals(request.Status?.Trim(), "In Progress", StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("Employees can only reopen a resolved ticket to 'In Progress'.");

        if (!string.Equals(ticket.Status.StatusName, "Resolved", StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("Only resolved tickets can be reopened.");

        if (!ticket.ResolvedAt.HasValue || now > AddBusinessDays(ticket.ResolvedAt.Value, 3))
            throw new BusinessRuleException("Resolved tickets can only be reopened within 3 business days.");

        var inProgressStatus = await _db.TicketStatuses
            .FirstOrDefaultAsync(s => s.StatusName == "In Progress", cancellationToken)
            ?? throw new InvalidOperationException("Ticket status 'In Progress' is not configured.");

        var oldStatusName = ticket.Status.StatusName;
        ticket.StatusId = inProgressStatus.StatusId;
        ticket.ResolvedAt = null;
        ticket.UpdatedAt = now;

        _db.TicketHistories.Add(new TicketHistory
        {
            TicketId = ticket.TicketId,
            ChangedBy = currentUserId,
            FieldName = "Status",
            OldValue = oldStatusName,
            NewValue = inProgressStatus.StatusName,
            ChangedAt = now
        });

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = currentUserId,
            Action = "TICKET_REOPENED",
            EntityType = "Ticket",
            EntityId = ticket.TicketId.ToString(),
            Details = $"Employee reopened ticket {ticket.TicketRef} from '{oldStatusName}' to '{inProgressStatus.StatusName}'.",
            IpAddress = truncatedIp,
            CreatedAt = now
        });

        _db.Notifications.Add(new Notification
        {
            UserId = ticket.RequesterId,
            TicketId = ticket.TicketId,
            Type = "TICKET_REOPENED",
            Message = $"Ticket {ticket.TicketRef} has been reopened and moved to In Progress.",
            IsRead = false,
            CreatedAt = now
        });
    }

    private async Task HandleSupportUpdateAsync(
        Ticket ticket,
        UpdateTicketRequest request,
        int currentUserId,
        string? truncatedIp,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var changedFields = new List<string>();

        if (!string.IsNullOrWhiteSpace(request.Priority))
        {
            var newPriority = NormalizeAllowedValue(request.Priority, AllowedPriorities, "Priority");
            if (!string.Equals(ticket.Priority, newPriority, StringComparison.OrdinalIgnoreCase))
            {
                _db.TicketHistories.Add(new TicketHistory
                {
                    TicketId = ticket.TicketId,
                    ChangedBy = currentUserId,
                    FieldName = "Priority",
                    OldValue = ticket.Priority,
                    NewValue = newPriority,
                    ChangedAt = now
                });
                ticket.Priority = newPriority;
                changedFields.Add("Priority");
            }
        }

        if (request.CategoryId.HasValue && request.CategoryId.Value != ticket.CategoryId)
        {
            var newCategory = await _db.Categories
                .FirstOrDefaultAsync(c => c.CategoryId == request.CategoryId.Value && c.IsActive, cancellationToken)
                ?? throw new BusinessRuleException($"Category with ID {request.CategoryId.Value} was not found or is inactive.");

            _db.TicketHistories.Add(new TicketHistory
            {
                TicketId = ticket.TicketId,
                ChangedBy = currentUserId,
                FieldName = "Category",
                OldValue = ticket.Category.Name,
                NewValue = newCategory.Name,
                ChangedAt = now
            });
            ticket.CategoryId = newCategory.CategoryId;
            changedFields.Add("Category");
        }

        var requestedAssigneeId = request.AssignedTo ?? request.AssigneeId;
        if (requestedAssigneeId.HasValue && requestedAssigneeId.Value != ticket.AssignedTo)
        {
            var newAssignee = await _db.Users
                .Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.UserId == requestedAssigneeId.Value && u.IsActive, cancellationToken)
                ?? throw new BusinessRuleException($"Assignee user with ID {requestedAssigneeId.Value} was not found or is inactive.");

            _db.TicketHistories.Add(new TicketHistory
            {
                TicketId = ticket.TicketId,
                ChangedBy = currentUserId,
                FieldName = "AssignedTo",
                OldValue = ticket.Assignee?.FullName,
                NewValue = newAssignee.FullName,
                ChangedAt = now
            });
            ticket.AssignedTo = newAssignee.UserId;
            changedFields.Add("AssignedTo");

            _db.Notifications.Add(new Notification
            {
                UserId = ticket.RequesterId,
                TicketId = ticket.TicketId,
                Type = "TICKET_ASSIGNED",
                Message = $"Your ticket {ticket.TicketRef} has been assigned to {newAssignee.FullName}.",
                IsRead = false,
                CreatedAt = now
            });
        }

        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            var requestedStatus = request.Status.Trim();
            if (string.Equals(requestedStatus, "Reopened", StringComparison.OrdinalIgnoreCase))
            {
                requestedStatus = "In Progress";
            }

            var currentStatus = ticket.Status.StatusName;

            if (!string.Equals(currentStatus, requestedStatus, StringComparison.OrdinalIgnoreCase))
            {
                if (!AllowedStatusTransitions.TryGetValue(currentStatus, out var allowedTargets) ||
                    !allowedTargets.Contains(requestedStatus))
                {
                    throw new BusinessRuleException(
                        $"Invalid status transition from '{currentStatus}' to '{requestedStatus}'.");
                }

                var targetStatus = await _db.TicketStatuses
                    .FirstOrDefaultAsync(s => s.StatusName.ToLower() == requestedStatus.ToLower(), cancellationToken)
                    ?? throw new BusinessRuleException($"Ticket status '{requestedStatus}' was not found.");

                _db.TicketHistories.Add(new TicketHistory
                {
                    TicketId = ticket.TicketId,
                    ChangedBy = currentUserId,
                    FieldName = "Status",
                    OldValue = currentStatus,
                    NewValue = targetStatus.StatusName,
                    ChangedAt = now
                });

                ticket.StatusId = targetStatus.StatusId;
                changedFields.Add("Status");

                if (string.Equals(targetStatus.StatusName, "In Progress", StringComparison.OrdinalIgnoreCase))
                {
                    if ((string.Equals(currentStatus, "Resolved", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(currentStatus, "Closed", StringComparison.OrdinalIgnoreCase)))
                    {
                        ticket.ResolvedAt = null;
                        ticket.ClosedAt = null;
                        _db.Notifications.Add(new Notification
                        {
                            UserId = ticket.RequesterId,
                            TicketId = ticket.TicketId,
                            Type = "TICKET_REOPENED",
                            Message = $"Ticket {ticket.TicketRef} has been reopened and moved to In Progress.",
                            IsRead = false,
                            CreatedAt = now
                        });
                    }
                    else if (!ticket.AssignedTo.HasValue)
                    {
                        var actor = await _db.Users.AsNoTracking()
                            .FirstOrDefaultAsync(u => u.UserId == currentUserId, cancellationToken);
                        ticket.AssignedTo = currentUserId;
                        changedFields.Add("AssignedTo");
                        _db.TicketHistories.Add(new TicketHistory
                        {
                            TicketId = ticket.TicketId,
                            ChangedBy = currentUserId,
                            FieldName = "AssignedTo",
                            OldValue = null,
                            NewValue = actor?.FullName ?? currentUserId.ToString(),
                            ChangedAt = now
                        });
                    }
                }
                else if (string.Equals(targetStatus.StatusName, "Resolved", StringComparison.OrdinalIgnoreCase))
                {
                    ticket.ResolvedAt = now;
                    if (!string.IsNullOrWhiteSpace(request.ResolutionSummary))
                    {
                        _db.TicketHistories.Add(new TicketHistory
                        {
                            TicketId = ticket.TicketId,
                            ChangedBy = currentUserId,
                            FieldName = "ResolutionSummary",
                            OldValue = null,
                            NewValue = Truncate(request.ResolutionSummary.Trim(), 4000),
                            ChangedAt = now
                        });
                        changedFields.Add("ResolutionSummary");
                    }

                    _db.Notifications.Add(new Notification
                    {
                        UserId = ticket.RequesterId,
                        TicketId = ticket.TicketId,
                        Type = "TICKET_RESOLVED",
                        Message = $"Your ticket {ticket.TicketRef} has been marked as Resolved.",
                        IsRead = false,
                        CreatedAt = now
                    });
                }
                else if (string.Equals(targetStatus.StatusName, "Closed", StringComparison.OrdinalIgnoreCase))
                {
                    ticket.ClosedAt = now;
                    _db.TicketHistories.Add(new TicketHistory
                    {
                        TicketId = ticket.TicketId,
                        ChangedBy = currentUserId,
                        FieldName = "ClosedAt",
                        OldValue = null,
                        NewValue = now.ToString("O"),
                        ChangedAt = now
                    });
                }
            }
        }

        if (changedFields.Count == 0)
            return;

        ticket.UpdatedAt = now;

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = currentUserId,
            Action = "TICKET_UPDATED",
            EntityType = "Ticket",
            EntityId = ticket.TicketId.ToString(),
            Details = $"Updated ticket {ticket.TicketRef} fields: {string.Join(", ", changedFields)}.",
            IpAddress = truncatedIp,
            CreatedAt = now
        });
    }

    private async Task<string> GenerateTicketRefAsync(int year, CancellationToken cancellationToken)
    {
        var prefix = $"INC-{year}-";
        var latestRef = await _db.Tickets
            .AsNoTracking()
            .Where(t => t.TicketRef.StartsWith(prefix))
            .OrderByDescending(t => t.TicketRef)
            .Select(t => t.TicketRef)
            .FirstOrDefaultAsync(cancellationToken);

        var nextSequence = 1;
        if (!string.IsNullOrEmpty(latestRef) && latestRef.Length > prefix.Length)
        {
            var suffix = latestRef[prefix.Length..];
            if (int.TryParse(suffix, out var currentSequence))
            {
                nextSequence = currentSequence + 1;
            }
        }

        return $"{prefix}{nextSequence:D4}";
    }

    private async Task<TicketDetailDto> LoadTicketDetailAsync(
        long ticketId,
        bool includeInternalComments,
        CancellationToken cancellationToken)
    {
        var ticket = await _db.Tickets
            .AsNoTracking()
            .Include(t => t.Status)
            .Include(t => t.Category)
            .Include(t => t.Requester)
            .Include(t => t.Assignee)
            .Include(t => t.Comments).ThenInclude(c => c.Author)
            .Include(t => t.Attachments).ThenInclude(a => a.Uploader)
            .Include(t => t.History).ThenInclude(h => h.Actor)
            .Include(t => t.AiAnalyses).ThenInclude(a => a.PredictedCategory)
            .Include(t => t.AiAnalyses).ThenInclude(a => a.RecommendedDepartment)
            .Include(t => t.AiAnalyses).ThenInclude(a => a.Sources).ThenInclude(s => s.Article)
            .FirstOrDefaultAsync(t => t.TicketId == ticketId, cancellationToken)
            ?? throw new NotFoundException($"Ticket with ID {ticketId} was not found.");

        var latestAi = ticket.AiAnalyses
            .OrderByDescending(a => a.CreatedAt)
            .FirstOrDefault();

        return new TicketDetailDto
        {
            TicketId = ticket.TicketId,
            TicketRef = ticket.TicketRef,
            Title = ticket.Title,
            Description = ticket.Description,
            Status = ticket.Status.StatusName,
            Priority = ticket.Priority,
            Impact = ticket.Impact,
            CategoryId = ticket.CategoryId,
            CategoryName = ticket.Category.Name,
            RequesterId = ticket.RequesterId,
            RequesterName = ticket.Requester.FullName,
            AssignedTo = ticket.AssignedTo,
            AssigneeName = ticket.Assignee?.FullName,
            CreatedAt = ticket.CreatedAt,
            UpdatedAt = ticket.UpdatedAt,
            ResolvedAt = ticket.ResolvedAt,
            ClosedAt = ticket.ClosedAt,
            Comments = ticket.Comments
                .Where(c => includeInternalComments || !c.IsInternal)
                .OrderBy(c => c.CreatedAt)
                .Select(c => new TicketCommentDto
                {
                    CommentId = c.CommentId,
                    AuthorId = c.AuthorId,
                    AuthorName = c.Author.FullName,
                    Body = c.Body,
                    IsInternal = c.IsInternal,
                    CreatedAt = c.CreatedAt
                })
                .ToList(),
            Attachments = ticket.Attachments
                .OrderBy(a => a.CreatedAt)
                .Select(a => new AttachmentDto
                {
                    AttachmentId = a.AttachmentId,
                    FileName = a.FileName,
                    StorageKey = a.StorageKey,
                    MimeType = a.MimeType,
                    SizeBytes = a.SizeBytes,
                    UploadedBy = a.UploadedBy,
                    UploaderName = a.Uploader.FullName,
                    CreatedAt = a.CreatedAt
                })
                .ToList(),
            History = ticket.History
                .OrderBy(h => h.ChangedAt)
                .Select(h => new TicketHistoryDto
                {
                    HistoryId = h.HistoryId,
                    ChangedBy = h.ChangedBy,
                    ChangedByName = h.Actor.FullName,
                    FieldName = h.FieldName,
                    OldValue = h.OldValue,
                    NewValue = h.NewValue,
                    ChangedAt = h.ChangedAt
                })
                .ToList(),
            LatestAiAnalysis = latestAi is null
                ? null
                : new AiAnalysisSummaryDto
                {
                    AnalysisId = latestAi.AnalysisId,
                    ModelVersion = latestAi.ModelVersion,
                    PredictedCategoryId = latestAi.PredictedCategoryId,
                    PredictedCategoryName = latestAi.PredictedCategory?.Name,
                    PredictedPriority = latestAi.PredictedPriority,
                    RecommendedDepartmentId = latestAi.RecommendedDepartmentId,
                    RecommendedDepartmentName = latestAi.RecommendedDepartment?.Name,
                    Confidence = latestAi.Confidence,
                    Rationale = latestAi.Rationale,
                    SuggestedDraft = latestAi.SuggestedDraft,
                    AnalystTroubleshootingSteps = latestAi.AnalystTroubleshootingSteps,
                    RequesterReplyDraft = latestAi.RequesterReplyDraft ?? latestAi.SuggestedDraft,
                    MaxSimilarity = latestAi.MaxSimilarity,
                    AbstentionTriggered = latestAi.AbstentionTriggered,
                    LowKbMatch = latestAi.LowKbMatch,
                    StrippedCitations = DeserializeList<string>(latestAi.StrippedCitationsJson),
                    CitedArticles = DeserializeList<CitedArticleItemDto>(latestAi.CitedArticlesJson),
                    ReviewStatus = latestAi.ReviewStatus,
                    ReviewedBy = latestAi.ReviewedBy,
                    ReviewedAt = latestAi.ReviewedAt,
                    CreatedAt = latestAi.CreatedAt,
                    Sources = latestAi.Sources
                        .OrderBy(s => s.RetrievalRank)
                        .Select(s => new AiAnalysisSourceDto
                        {
                            ArticleId = s.ArticleId,
                            ArticleTitle = s.Article.Title,
                            RetrievalRank = s.RetrievalRank,
                            SimilarityScore = s.SimilarityScore
                        })
                        .ToList()
                }
        };
    }

    private static bool IsEmployee(string role) =>
        string.Equals(role, "Employee", StringComparison.OrdinalIgnoreCase);

    private static string NormalizeAllowedValue(string value, HashSet<string> allowedValues, string fieldName)
    {
        var trimmed = value.Trim();
        var match = allowedValues.FirstOrDefault(v => string.Equals(v, trimmed, StringComparison.OrdinalIgnoreCase));
        if (match is null)
            throw new BusinessRuleException($"Invalid {fieldName} '{value}'. Allowed values: {string.Join(", ", allowedValues)}.");

        return match;
    }

    private static DateTime AddBusinessDays(DateTime startUtc, int businessDays)
    {
        var current = startUtc;
        var added = 0;
        while (added < businessDays)
        {
            current = current.AddDays(1);
            if (current.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday)
            {
                added++;
            }
        }
        return current;
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
            return value;

        return value.Length <= maxLength ? value : value[..maxLength];
    }

    public async Task<AiAnalysisSummaryDto> AnalyzeTicketAiAsync(
        long ticketId,
        int currentUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var ticket = await _db.Tickets
            .Include(t => t.Status)
            .FirstOrDefaultAsync(t => t.TicketId == ticketId, cancellationToken)
            ?? throw new NotFoundException($"Ticket with ID {ticketId} was not found.");

        if (string.Equals(ticket.Status.StatusName, "Closed", StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("Closed tickets are read-only and cannot be analyzed.");

        var analysis = await RunAndPersistAiAnalysisAsync(
            _db,
            _aiClient,
            ticket.TicketId,
            ticket.RequesterId,
            ticket.Title,
            ticket.Description,
            ticket.Impact,
            cancellationToken);

        if (analysis is null)
            throw new BusinessRuleException(
                "AI service is currently unreachable or timed out. Please ensure the FastAPI AI service is running and try again.");

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = currentUserId,
            Action = "AI_ANALYSIS_TRIGGERED",
            EntityType = "AiAnalysis",
            EntityId = analysis.AnalysisId.ToString(),
            Details = $"Manually triggered AI analysis for ticket {ticket.TicketRef}.",
            IpAddress = Truncate(ipAddress, 45),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(cancellationToken);

        return analysis;
    }

    public async Task<GeneratedResolutionDto> GenerateResolutionAsync(
        long ticketId,
        GenerateResolutionRequest request,
        CancellationToken cancellationToken = default)
    {
        var actionType = request.ActionType.Trim().ToLowerInvariant();
        if (actionType is not ("resolve" or "close"))
            throw new BusinessRuleException("ActionType must be either 'resolve' or 'close'.");

        var ticket = await _db.Tickets
            .AsNoTracking()
            .Include(t => t.Requester)
            .FirstOrDefaultAsync(t => t.TicketId == ticketId, cancellationToken)
            ?? throw new NotFoundException($"Ticket with ID {ticketId} was not found.");

        var checkedSteps = (request.SelectedSteps ?? new List<string>())
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim())
            .ToList();

        var aiResult = await _aiClient.GenerateResolutionAsync(
            new AiGenerateResolutionRequest
            {
                TicketTitle = ticket.Title,
                TicketDescription = ticket.Description,
                RequesterName = ticket.Requester.FullName,
                SelectedSteps = checkedSteps,
                ActionType = actionType
            },
            cancellationToken);

        if (aiResult is null)
            throw new BusinessRuleException(
                "AI service is currently unreachable or timed out. Please ensure the FastAPI AI service is running and try again.");

        return new GeneratedResolutionDto
        {
            ResolutionSummary = aiResult.ResolutionSummary,
            RequesterMessage = aiResult.RequesterMessage
        };
    }

    private async Task TriggerAiAnalysisInBackgroundAsync(
        long ticketId,
        int requesterId,
        string title,
        string description,
        string impact)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var aiClient = scope.ServiceProvider.GetRequiredService<IAiServiceClient>();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            await RunAndPersistAiAnalysisAsync(db, aiClient, ticketId, requesterId, title, description, impact);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Background AI analysis failed for ticket ID {TicketId}.", ticketId);
        }
    }

    private async Task<AiAnalysisSummaryDto?> RunAndPersistAiAnalysisAsync(
        AppDbContext db,
        IAiServiceClient aiClient,
        long ticketId,
        int requesterId,
        string title,
        string description,
        string impact,
        CancellationToken cancellationToken = default)
    {
        var result = await aiClient.AnalyseTicketAsync(
            new AiAnalyseTicketRequest
            {
                Title = title,
                Description = description,
                Impact = impact,
                TicketId = ticketId.ToString(),
                RequesterId = requesterId.ToString()
            },
            cancellationToken);

        if (result is null)
            return null;

        int? predictedCategoryId = null;
        string? predictedCategoryName = null;
        if (!string.IsNullOrWhiteSpace(result.PredictedCategory))
        {
            var catName = result.PredictedCategory.Trim().ToLowerInvariant();
            var cat = await db.Categories
                .AsNoTracking()
                .Where(c => c.Name.ToLower() == catName)
                .Select(c => new { c.CategoryId, c.Name })
                .FirstOrDefaultAsync(cancellationToken);
            if (cat is not null)
            {
                predictedCategoryId = cat.CategoryId;
                predictedCategoryName = cat.Name;
            }
        }

        int? recommendedDepartmentId = null;
        string? recommendedDepartmentName = null;
        if (!string.IsNullOrWhiteSpace(result.RecommendedDepartment))
        {
            var deptName = result.RecommendedDepartment.Trim().ToLowerInvariant();
            var dept = await db.Departments
                .AsNoTracking()
                .Where(d => d.Name.ToLower() == deptName)
                .Select(d => new { d.DepartmentId, d.Name })
                .FirstOrDefaultAsync(cancellationToken);
            if (dept is not null)
            {
                recommendedDepartmentId = dept.DepartmentId;
                recommendedDepartmentName = dept.Name;
            }
        }

        var requesterDraft = string.IsNullOrWhiteSpace(result.RequesterReplyDraft)
            ? result.SuggestedDraft
            : result.RequesterReplyDraft;

        var safePriority = AllowedPriorities.FirstOrDefault(p =>
            string.Equals(p, result.PredictedPriority?.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? "Medium";

        var strippedCitations = new List<string>(result.StrippedCitations ?? new List<string>());

        var candidateIds = result.Sources.Select(s => s.ArticleId)
            .Concat(result.CitedArticles.Select(c => c.ArticleId))
            .Distinct()
            .ToList();

        var validArticles = candidateIds.Count > 0
            ? await db.KnowledgeArticles
                .AsNoTracking()
                .Where(a => candidateIds.Contains(a.ArticleId))
                .Select(a => new { a.ArticleId, a.Title })
                .ToDictionaryAsync(a => a.ArticleId, a => a.Title, cancellationToken)
            : new Dictionary<long, string>();

        var validCited = new List<CitedArticleItemDto>();
        foreach (var cited in result.CitedArticles)
        {
            if (validArticles.ContainsKey(cited.ArticleId))
            {
                validCited.Add(new CitedArticleItemDto
                {
                    KbId = cited.KbId,
                    ArticleId = cited.ArticleId,
                    Title = cited.Title,
                    Section = cited.Section,
                    Excerpt = cited.Excerpt
                });
            }
            else if (!string.IsNullOrWhiteSpace(cited.KbId))
            {
                strippedCitations.Add(cited.KbId);
            }
        }

        var distinctStripped = strippedCitations.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        var analysis = new AiAnalysis
        {
            TicketId = ticketId,
            ModelVersion = string.IsNullOrWhiteSpace(result.ModelVersion)
                ? "llama-3.3-70b-versatile"
                : Truncate(result.ModelVersion, 80)!,
            PredictedCategoryId = predictedCategoryId,
            PredictedPriority = safePriority,
            RecommendedDepartmentId = recommendedDepartmentId,
            Confidence = Math.Clamp(result.Confidence, 0m, 1m),
            Rationale = result.Rationale,
            SuggestedDraft = Truncate(requesterDraft, 2000),
            AnalystTroubleshootingSteps = Truncate(result.AnalystTroubleshootingSteps, 2000),
            RequesterReplyDraft = Truncate(requesterDraft, 2000),
            MaxSimilarity = Math.Clamp(result.MaxSimilarity, 0m, 1m),
            AbstentionTriggered = result.AbstentionTriggered,
            LowKbMatch = result.LowKbMatch,
            StrippedCitationsJson = distinctStripped.Count > 0
                ? Truncate(JsonSerializer.Serialize(distinctStripped), 2000)
                : null,
            CitedArticlesJson = validCited.Count > 0
                ? JsonSerializer.Serialize(validCited)
                : null,
            ReviewStatus = "Pending",
            CreatedAt = DateTime.UtcNow
        };

        db.AiAnalyses.Add(analysis);
        await db.SaveChangesAsync(cancellationToken);

        var savedSources = new List<AiAnalysisSourceDto>();
        if (result.Sources.Count > 0)
        {
            foreach (var src in result.Sources)
            {
                if (!validArticles.TryGetValue(src.ArticleId, out var articleTitle))
                    continue;

                var similarity = Math.Clamp(src.SimilarityScore, 0m, 1m);
                db.AiAnalysisSources.Add(new AiAnalysisSource
                {
                    AnalysisId = analysis.AnalysisId,
                    ArticleId = src.ArticleId,
                    RetrievalRank = src.RetrievalRank,
                    SimilarityScore = similarity
                });

                savedSources.Add(new AiAnalysisSourceDto
                {
                    ArticleId = src.ArticleId,
                    ArticleTitle = articleTitle,
                    RetrievalRank = src.RetrievalRank,
                    SimilarityScore = similarity
                });
            }
        }

        if (analysis.AbstentionTriggered)
        {
            db.AuditLogs.Add(new AuditLog
            {
                UserId = null,
                Action = "AI_ABSTENTION",
                EntityType = "AiAnalysis",
                EntityId = analysis.AnalysisId.ToString(),
                Details = $"AI abstained on ticket {ticketId} (max_similarity={analysis.MaxSimilarity}).",
                CreatedAt = DateTime.UtcNow
            });
        }

        if (distinctStripped.Count > 0)
        {
            db.AuditLogs.Add(new AuditLog
            {
                UserId = null,
                Action = "AI_CITATIONS_STRIPPED",
                EntityType = "AiAnalysis",
                EntityId = analysis.AnalysisId.ToString(),
                Details = $"Stripped ungrounded citations: {string.Join(", ", distinctStripped)}.",
                CreatedAt = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync(cancellationToken);

        // Evaluate bounded autonomy policy without failing AI analysis save on policy error
        try
        {
            var runId = Guid.NewGuid().ToString("N");
            await using var policyScope = _scopeFactory.CreateAsyncScope();
            var policyService = policyScope.ServiceProvider.GetRequiredService<IAutonomyPolicyService>();
            await policyService.EvaluateAndApplyAsync(ticketId, result, runId, analysis.AnalysisId, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Autonomy policy evaluation failed for ticket ID {TicketId}.", ticketId);
            db.AuditLogs.Add(new AuditLog
            {
                UserId = null,
                Action = "AGENT_POLICY_ERROR",
                EntityType = "Ticket",
                EntityId = ticketId.ToString(),
                Details = Truncate($"Policy error: {ex.Message}", 1800),
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        return new AiAnalysisSummaryDto
        {
            AnalysisId = analysis.AnalysisId,
            ModelVersion = analysis.ModelVersion,
            PredictedCategoryId = analysis.PredictedCategoryId,
            PredictedCategoryName = predictedCategoryName,
            PredictedPriority = analysis.PredictedPriority,
            RecommendedDepartmentId = analysis.RecommendedDepartmentId,
            RecommendedDepartmentName = recommendedDepartmentName,
            Confidence = analysis.Confidence,
            Rationale = analysis.Rationale,
            SuggestedDraft = analysis.SuggestedDraft,
            AnalystTroubleshootingSteps = analysis.AnalystTroubleshootingSteps,
            RequesterReplyDraft = analysis.RequesterReplyDraft,
            MaxSimilarity = analysis.MaxSimilarity,
            AbstentionTriggered = analysis.AbstentionTriggered,
            LowKbMatch = analysis.LowKbMatch,
            StrippedCitations = distinctStripped,
            CitedArticles = validCited,
            ReviewStatus = analysis.ReviewStatus,
            ReviewedBy = analysis.ReviewedBy,
            ReviewedAt = analysis.ReviewedAt,
            CreatedAt = analysis.CreatedAt,
            Sources = savedSources
        };
    }

    private static List<T> DeserializeList<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new List<T>();
        try
        {
            return JsonSerializer.Deserialize<List<T>>(json) ?? new List<T>();
        }
        catch
        {
            return new List<T>();
        }
    }

    private async Task SendFeedbackInBackgroundAsync(AiFeedbackPayload payload)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var aiClient = scope.ServiceProvider.GetRequiredService<IAiServiceClient>();
            await aiClient.SendFeedbackAsync(payload);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Background AI feedback forwarding failed for ticket ID {TicketId}.", payload.TicketId);
        }
    }
}
