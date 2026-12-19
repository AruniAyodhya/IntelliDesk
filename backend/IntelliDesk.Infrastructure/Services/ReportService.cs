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

    public async Task<AiFeedbackSummaryDto> GetAiFeedbackSummaryAsync(CancellationToken cancellationToken = default)
    {
        var reviewed = await _db.AiAnalyses
            .AsNoTracking()
            .Include(a => a.Ticket).ThenInclude(t => t.Category)
            .Where(a => a.ReviewStatus == "Accepted" || a.ReviewStatus == "Edited" || a.ReviewStatus == "Rejected")
            .Select(a => new
            {
                a.ReviewStatus,
                CategoryName = a.Ticket.Category.Name
            })
            .ToListAsync(cancellationToken);

        var byCategory = reviewed
            .GroupBy(x => x.CategoryName)
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var total = g.Count();
                var accepted = g.Count(x => x.ReviewStatus == "Accepted");
                var edited = g.Count(x => x.ReviewStatus == "Edited");
                var rejected = g.Count(x => x.ReviewStatus == "Rejected");
                return new AiFeedbackCategoryRateDto
                {
                    CategoryName = g.Key,
                    Total = total,
                    Accepted = accepted,
                    Edited = edited,
                    Rejected = rejected,
                    AcceptRate = total > 0 ? Math.Round(accepted * 100.0 / total, 1) : 0,
                    EditRate = total > 0 ? Math.Round(edited * 100.0 / total, 1) : 0,
                    RejectRate = total > 0 ? Math.Round(rejected * 100.0 / total, 1) : 0
                };
            })
            .ToList();

        return new AiFeedbackSummaryDto
        {
            TotalReviews = reviewed.Count,
            AcceptedCount = reviewed.Count(x => x.ReviewStatus == "Accepted"),
            EditedCount = reviewed.Count(x => x.ReviewStatus == "Edited"),
            RejectedCount = reviewed.Count(x => x.ReviewStatus == "Rejected"),
            ByCategory = byCategory
        };
    }
}
