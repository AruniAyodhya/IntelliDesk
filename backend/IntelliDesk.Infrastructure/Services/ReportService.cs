using IntelliDesk.Application.DTOs.Reports;
using IntelliDesk.Application.Interfaces;
using IntelliDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IntelliDesk.Infrastructure.Services;

public class ReportService : IReportService
{
    private readonly AppDbContext _db;

    public ReportService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<ReportSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        var totalTickets = await _db.Tickets.CountAsync(cancellationToken);

        var byStatus = await _db.Tickets
            .AsNoTracking()
            .GroupBy(t => t.Status.StatusName)
            .Select(g => new NamedCountDto { Name = g.Key, Count = g.Count() })
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);

        var byCategory = await _db.Tickets
            .AsNoTracking()
            .GroupBy(t => t.Category.Name)
            .Select(g => new NamedCountDto { Name = g.Key, Count = g.Count() })
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);

        var byPriority = await _db.Tickets
            .AsNoTracking()
            .GroupBy(t => t.Priority)
            .Select(g => new NamedCountDto { Name = g.Key, Count = g.Count() })
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);

        var resolvedDurations = await _db.Tickets
            .AsNoTracking()
            .Where(t => t.ResolvedAt != null)
            .Select(t => new { t.CreatedAt, ResolvedAt = t.ResolvedAt!.Value })
            .ToListAsync(cancellationToken);

        var avgResolutionHours = resolvedDurations.Count > 0
            ? Math.Round(resolvedDurations.Average(x => (x.ResolvedAt - x.CreatedAt).TotalHours), 2)
            : 0.0;

        return new ReportSummaryDto
        {
            TotalTickets = totalTickets,
            AverageResolutionHours = avgResolutionHours,
            ByStatus = byStatus,
            ByCategory = byCategory,
            ByPriority = byPriority
        };
    }
}
