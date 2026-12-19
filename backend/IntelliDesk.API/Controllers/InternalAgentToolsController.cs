using System.Text.RegularExpressions;
using IntelliDesk.API.Filters;
using IntelliDesk.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IntelliDesk.API.Controllers;

[ApiController]
[AllowAnonymous]
[InternalApiKey]
[Route("api/internal/agent")]
public class InternalAgentToolsController : ControllerBase
{
    private readonly AppDbContext _db;

    private static readonly Regex TokenRegex = new("[a-z0-9]{2,}", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Dictionary<string, string> DefaultSlaByCategory = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Network & VPN"] = "P2 - 4h (default)",
        ["Password & Access"] = "P2 - 4h (default)",
        ["Hardware & Laptops"] = "P3 - 8h (default)",
        ["Printers & Peripherals"] = "P3 - 8h (default)",
        ["Email & Outlook"] = "P3 - 8h (default)",
        ["Business Systems"] = "P3 - 8h (default)"
    };

    public InternalAgentToolsController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet("similar-resolved-tickets")]
    public async Task<IActionResult> GetSimilarResolvedTickets(
        [FromQuery] string? query,
        [FromQuery] string? category = null,
        [FromQuery] int limit = 3,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
            return BadRequest(new { message = "Query parameter is required." });

        var trimmedQuery = query.Trim();
        if (trimmedQuery.Length > 300)
            trimmedQuery = trimmedQuery[..300];

        var safeLimit = Math.Clamp(limit, 1, 5);
        var queryTokens = ExtractTokens(trimmedQuery);
        if (queryTokens.Count == 0)
            return Ok(new { items = Array.Empty<object>() });

        var baseQuery = _db.Tickets
            .AsNoTracking()
            .Where(t => t.Status.StatusName == "Resolved" || t.Status.StatusName == "Closed");

        if (!string.IsNullOrWhiteSpace(category))
        {
            var catLower = category.Trim().ToLower();
            var matchedCat = await _db.Categories
                .AsNoTracking()
                .Where(c => c.Name.ToLower() == catLower)
                .Select(c => c.CategoryId)
                .FirstOrDefaultAsync(cancellationToken);
            if (matchedCat > 0)
            {
                baseQuery = baseQuery.Where(t => t.CategoryId == matchedCat);
            }
        }

        // Pull bounded recent candidate set for reliable Oracle SQL translation
        var candidates = await baseQuery
            .OrderByDescending(t => t.ResolvedAt ?? t.ClosedAt ?? t.UpdatedAt)
            .Take(150)
            .Select(t => new
            {
                t.TicketId,
                t.TicketRef,
                t.Title,
                CategoryName = t.Category.Name,
                t.Description,
                ResolvedAt = t.ResolvedAt ?? t.ClosedAt ?? t.UpdatedAt,
                LatestResolution = t.History
                    .Where(h => h.FieldName == "ResolutionSummary" || h.FieldName == "Status")
                    .OrderByDescending(h => h.ChangedAt)
                    .Select(h => h.NewValue)
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        var scored = candidates
            .Select(c =>
            {
                var docTokens = ExtractTokens($"{c.Title} {c.Description} {c.LatestResolution}");
                var overlap = queryTokens.Count(qt => docTokens.Contains(qt));
                var score = queryTokens.Count > 0 ? Math.Round((double)overlap / queryTokens.Count, 3) : 0.0;
                return new { c, overlap, score };
            })
            .Where(x => x.overlap > 0)
            .OrderByDescending(x => x.score)
            .ThenByDescending(x => x.c.ResolvedAt)
            .Take(safeLimit)
            .Select(x => new
            {
                ticketRef = x.c.TicketRef,
                title = Truncate(x.c.Title, 160),
                category = x.c.CategoryName,
                resolutionSummary = Truncate(x.c.LatestResolution ?? x.c.Description, 400),
                resolvedAt = x.c.ResolvedAt,
                matchScore = x.score
            })
            .ToList();

        return Ok(new { items = scored });
    }

    [HttpGet("user-recent-tickets")]
    public async Task<IActionResult> GetUserRecentTickets(
        [FromQuery] int requesterId,
        [FromQuery] long? excludeTicketId = null,
        [FromQuery] int days = 30,
        [FromQuery] int limit = 5,
        CancellationToken cancellationToken = default)
    {
        if (requesterId <= 0)
            return BadRequest(new { message = "A valid positive requesterId is required." });

        var safeDays = Math.Clamp(days, 1, 90);
        var safeLimit = Math.Clamp(limit, 1, 10);
        var cutoff = DateTime.UtcNow.AddDays(-safeDays);

        var query = _db.Tickets
            .AsNoTracking()
            .Where(t => t.RequesterId == requesterId && t.CreatedAt >= cutoff);

        if (excludeTicketId.HasValue && excludeTicketId.Value > 0)
            query = query.Where(t => t.TicketId != excludeTicketId.Value);

        var items = await query
            .OrderByDescending(t => t.CreatedAt)
            .Take(safeLimit)
            .Select(t => new
            {
                ticketRef = t.TicketRef,
                title = t.Title,
                category = t.Category.Name,
                status = t.Status.StatusName,
                createdAt = t.CreatedAt,
                description = t.Description
            })
            .ToListAsync(cancellationToken);

        var sanitized = items.Select(i => new
        {
            i.ticketRef,
            title = Truncate(i.title, 160),
            i.category,
            i.status,
            i.createdAt,
            summarySnippet = Truncate(i.description, 250)
        });

        return Ok(new { items = sanitized });
    }

    [HttpGet("queue-status")]
    public async Task<IActionResult> GetQueueStatus(
        [FromQuery] string? category = null,
        CancellationToken cancellationToken = default)
    {
        var openQuery = _db.Tickets
            .AsNoTracking()
            .Where(t => t.Status.StatusName != "Resolved" && t.Status.StatusName != "Closed");

        string? resolvedCategory = null;
        if (!string.IsNullOrWhiteSpace(category))
        {
            var catLower = category.Trim().ToLower();
            var cat = await _db.Categories
                .AsNoTracking()
                .Where(c => c.Name.ToLower() == catLower)
                .Select(c => new { c.CategoryId, c.Name })
                .FirstOrDefaultAsync(cancellationToken);

            if (cat is not null)
            {
                resolvedCategory = cat.Name;
                openQuery = openQuery.Where(t => t.CategoryId == cat.CategoryId);
            }
            else
            {
                resolvedCategory = category.Trim();
            }
        }

        var statusRows = await openQuery
            .GroupBy(t => t.Status.StatusName)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var statusBreakdown = statusRows.ToDictionary(r => r.Status, r => r.Count);
        var openTicketCount = statusRows.Sum(r => r.Count);

        var activeCounts = await _db.Tickets
            .AsNoTracking()
            .Where(t => t.AssignedTo != null &&
                        t.Status.StatusName != "Resolved" &&
                        t.Status.StatusName != "Closed")
            .GroupBy(t => t.AssignedTo!.Value)
            .Select(g => new { AnalystId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var countMap = activeCounts.ToDictionary(x => x.AnalystId, x => x.Count);

        var analystsRaw = await _db.Users
            .AsNoTracking()
            .Where(u => u.IsActive && u.Role.RoleName == "IT_Support")
            .OrderBy(u => u.FullName)
            .Select(u => new { u.UserId, u.FullName })
            .ToListAsync(cancellationToken);

        var analysts = analystsRaw.Select(a => new
        {
            analystId = a.UserId,
            displayName = a.FullName,
            activeTickets = countMap.TryGetValue(a.UserId, out var cnt) ? cnt : 0
        }).ToList();

        var defaultSlaTier = resolvedCategory is not null &&
                             DefaultSlaByCategory.TryGetValue(resolvedCategory, out var tier)
            ? tier
            : "P3 - 8h (default)";

        return Ok(new
        {
            category = resolvedCategory ?? "All",
            openTicketCount,
            statusBreakdown,
            defaultSlaTier,
            analysts
        });
    }

    private static HashSet<string> ExtractTokens(string? text)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(text))
            return result;

        foreach (Match match in TokenRegex.Matches(text))
        {
            result.Add(match.Value.ToLowerInvariant());
        }
        return result;
    }

    private static string Truncate(string? value, int maxLen)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;
        return value.Length <= maxLen ? value : value[..maxLen].TrimEnd() + "...";
    }
}
