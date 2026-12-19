using System.Text.Json;
using IntelliDesk.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IntelliDesk.API.Controllers;

[ApiController]
public class AgentObservabilityController : ControllerBase
{
    private readonly AppDbContext _db;

    public AgentObservabilityController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet("api/tickets/{ticketId:long}/agent-runs")]
    [Authorize(Roles = "Admin,IT_Support")]
    public async Task<IActionResult> GetTicketAgentRuns(
        long ticketId,
        CancellationToken cancellationToken)
    {
        var runs = await _db.AgentRuns
            .AsNoTracking()
            .Where(r => r.TicketId == ticketId)
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .ToListAsync(cancellationToken);

        var items = runs.Select(r => new
        {
            r.Id,
            r.RunId,
            r.TicketId,
            r.AiAnalysisId,
            r.AutonomyMode,
            r.RouteSelected,
            r.RouteConfidence,
            r.RecommendedQueue,
            r.SuggestedSlaTier,
            r.StepCount,
            r.StopReason,
            r.RevisionCount,
            r.InjectionFlagged,
            r.AbstentionTriggered,
            r.LowKbMatch,
            r.EvaluatorStatus,
            r.EvaluatorScore,
            r.DecisionTier,
            r.MaxSimilarity,
            r.CalibratedConfidence,
            r.PreflightMs,
            r.AgentLoopMs,
            r.EvaluatorLatencyMs,
            r.TotalLatencyMs,
            r.Outcome,
            safetyFlags = ParseJsonOrDefault<List<string>>(r.SafetyFlagsJson) ?? new List<string>(),
            traceSteps = ParseJsonOrDefault<JsonElement?>(r.TraceStepsJson),
            toolCalls = ParseJsonOrDefault<JsonElement?>(r.ToolCallsJson),
            evaluatorVerdict = ParseJsonOrDefault<JsonElement?>(r.EvaluatorVerdictJson),
            autoActionsTaken = ParseJsonOrDefault<JsonElement?>(r.AutoActionsTakenJson),
            r.CreatedAt
        }).ToList();

        return Ok(new { runs = items });
    }

    [HttpGet("api/admin/agent-metrics")]
    [Authorize(Roles = "Admin,IT_Support")]
    public async Task<IActionResult> GetAgentMetrics(
        [FromQuery] int days = 30,
        CancellationToken cancellationToken = default)
    {
        var safeDays = Math.Clamp(days, 1, 180);
        var cutoff = DateTime.UtcNow.AddDays(-safeDays);

        var runs = await _db.AgentRuns
            .AsNoTracking()
            .Where(r => r.CreatedAt >= cutoff)
            .Select(r => new
            {
                r.AutonomyMode,
                r.Outcome,
                r.RouteSelected,
                r.DecisionTier,
                r.TotalLatencyMs,
                r.PreflightMs,
                r.AgentLoopMs,
                r.EvaluatorLatencyMs,
                r.StepCount,
                r.AbstentionTriggered,
                r.InjectionFlagged,
                r.LowKbMatch,
                r.EvaluatorStatus,
                r.RevisionCount
            })
            .ToListAsync(cancellationToken);

        var proposals = await _db.AgentActionProposals
            .AsNoTracking()
            .Where(p => p.CreatedAt >= cutoff)
            .Select(p => new
            {
                p.ActionType,
                p.Status,
                p.PayloadJson,
                p.TicketId,
                TicketCategoryId = p.Ticket.CategoryId,
                TicketPriority = p.Ticket.Priority,
                TicketAssignedTo = p.Ticket.AssignedTo,
                TicketStatusName = p.Ticket.Status.StatusName
            })
            .ToListAsync(cancellationToken);

        var totalRuns = runs.Count;
        var runsByMode = GroupCount(runs.Select(r => r.AutonomyMode));
        var runsByOutcome = GroupCount(runs.Select(r => r.Outcome));
        var runsByRoute = GroupCount(runs.Select(r => r.RouteSelected ?? "unrouted"));
        var runsByTier = GroupCount(runs.Select(r => r.DecisionTier.HasValue ? $"Tier {r.DecisionTier.Value}" : "None"));

        var avgTotal = AvgDecimal(runs.Select(r => r.TotalLatencyMs));
        var avgPreflight = AvgDecimal(runs.Select(r => r.PreflightMs));
        var avgLoop = AvgDecimal(runs.Select(r => r.AgentLoopMs));
        var avgEval = AvgDecimal(runs.Select(r => r.EvaluatorLatencyMs));
        var avgSteps = totalRuns > 0 ? Math.Round(runs.Average(r => (double)r.StepCount), 2) : 0.0;

        var abstentionCount = runs.Count(r => r.AbstentionTriggered);
        var injectionFlagCount = runs.Count(r => r.InjectionFlagged);
        var lowKbMatchCount = runs.Count(r => r.LowKbMatch);
        var evalPassed = runs.Count(r => r.EvaluatorStatus == "passed");
        var evalRevisedPassed = runs.Count(r => r.EvaluatorStatus == "revised_passed");
        var evalFailedEscalated = runs.Count(r => r.EvaluatorStatus == "failed_escalated");
        var evalSkipped = runs.Count(r => r.EvaluatorStatus == "skipped" || r.EvaluatorStatus == null);
        var revisionCount = runs.Count(r => r.RevisionCount > 0);
        var revisionRate = totalRuns > 0 ? Math.Round((double)revisionCount / totalRuns, 4) : 0.0;
        var escalationRate = totalRuns > 0 ? Math.Round((double)evalFailedEscalated / totalRuns, 4) : 0.0;

        var actionDisposition = proposals
            .GroupBy(p => p.ActionType)
            .ToDictionary(
                g => g.Key,
                g => GroupCount(g.Select(x => x.Status))
            );

        var undoCount = proposals.Count(p => p.Status == "Undone");

        // Shadow-vs-human agreement computation
        var breakdown = new Dictionary<string, (int matched, int overridden, int pending)>();
        int shadowEvaluated = 0, shadowAgreed = 0, shadowOverridden = 0, shadowPending = 0;

        foreach (var p in proposals.Where(x => x.Status == "ShadowLogged" || x.Status == "Proposed" || x.Status == "AutoExecuted" || x.Status == "Approved" || x.Status == "Rejected"))
        {
            if (p.ActionType == "escalate_manual_review")
                continue;

            (int matched, int overridden, int pending) current = breakdown.TryGetValue(p.ActionType, out var cur)
                ? cur
                : (0, 0, 0);
            var isTriagedByHuman = p.TicketStatusName != "New";

            if (p.ActionType == "auto_set_category_priority")
            {
                if (!isTriagedByHuman && p.Status == "ShadowLogged")
                {
                    current.pending++;
                    shadowPending++;
                }
                else
                {
                    var pay = ParseJsonOrDefault<JsonElement?>(p.PayloadJson);
                    var pCat = pay.HasValue && pay.Value.TryGetProperty("categoryId", out var cEl) && cEl.ValueKind == JsonValueKind.Number ? cEl.GetInt32() : (int?)null;
                    var pPri = pay.HasValue && pay.Value.TryGetProperty("priority", out var pEl) && pEl.ValueKind == JsonValueKind.String ? pEl.GetString() : null;
                    var matched = (!pCat.HasValue || p.TicketCategoryId == pCat.Value) &&
                                  (string.IsNullOrEmpty(pPri) || string.Equals(p.TicketPriority, pPri, StringComparison.OrdinalIgnoreCase));
                    if (matched) { current.matched++; shadowAgreed++; }
                    else { current.overridden++; shadowOverridden++; }
                    shadowEvaluated++;
                }
            }
            else if (p.ActionType == "auto_assign_analyst")
            {
                if (!p.TicketAssignedTo.HasValue)
                {
                    current.pending++;
                    shadowPending++;
                }
                else
                {
                    var pay = ParseJsonOrDefault<JsonElement?>(p.PayloadJson);
                    var pAsg = pay.HasValue && pay.Value.TryGetProperty("assigneeId", out var aEl) && aEl.ValueKind == JsonValueKind.Number ? aEl.GetInt32() : (int?)null;
                    if (pAsg.HasValue && p.TicketAssignedTo.Value == pAsg.Value) { current.matched++; shadowAgreed++; }
                    else { current.overridden++; shadowOverridden++; }
                    shadowEvaluated++;
                }
            }
            else if (p.Status == "Approved")
            {
                current.matched++;
                shadowAgreed++;
                shadowEvaluated++;
            }
            else if (p.Status == "Rejected")
            {
                current.overridden++;
                shadowOverridden++;
                shadowEvaluated++;
            }
            else
            {
                current.pending++;
                shadowPending++;
            }

            breakdown[p.ActionType] = current;
        }

        double? shadowAgreementRate = shadowEvaluated > 0
            ? Math.Round((double)shadowAgreed / shadowEvaluated, 4)
            : null;

        var executedTotal = proposals.Count(p => p.Status == "AutoExecuted" || p.Status == "Approved" || p.Status == "Undone");
        var undoRate = executedTotal > 0 ? (double)undoCount / executedTotal : 0.0;

        string readinessStatus = shadowEvaluated < 10
            ? "insufficient_data"
            : (shadowAgreementRate < 0.80 || undoRate > 0.15 || escalationRate > 0.30)
                ? "needs_tuning"
                : "ready_for_review";

        var perActionBreakdown = breakdown.ToDictionary(
            kv => kv.Key,
            kv =>
            {
                var evalCount = kv.Value.matched + kv.Value.overridden;
                return new
                {
                    matched = kv.Value.matched,
                    overridden = kv.Value.overridden,
                    pending = kv.Value.pending,
                    agreementRate = evalCount > 0 ? Math.Round((double)kv.Value.matched / evalCount, 4) : (double?)null
                };
            });

        return Ok(new
        {
            days = safeDays,
            totalRuns,
            runsByMode,
            runsByOutcome,
            runsByRoute,
            runsByTier,
            avgTotalLatencyMs = avgTotal,
            avgPreflightMs = avgPreflight,
            avgAgentLoopMs = avgLoop,
            avgEvaluatorLatencyMs = avgEval,
            avgStepsPerRun = avgSteps,
            abstentionCount,
            injectionFlagCount,
            lowKbMatchCount,
            evaluatorPassedCount = evalPassed,
            evaluatorRevisedPassedCount = evalRevisedPassed,
            evaluatorFailedEscalatedCount = evalFailedEscalated,
            evaluatorSkippedCount = evalSkipped,
            revisionRate,
            escalationRate,
            undoCount,
            actionDisposition,
            shadowEvaluatedCount = shadowEvaluated,
            shadowAgreedCount = shadowAgreed,
            shadowOverriddenCount = shadowOverridden,
            shadowPendingCount = shadowPending,
            shadowAgreementRate,
            perActionBreakdown,
            readinessStatus
        });
    }

    [HttpGet("api/admin/agent-runs")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetRecentAgentRuns(
        [FromQuery] int days = 7,
        [FromQuery] int limit = 25,
        [FromQuery] string? route = null,
        [FromQuery] string? outcome = null,
        [FromQuery] int? tier = null,
        CancellationToken cancellationToken = default)
    {
        var safeDays = Math.Clamp(days, 1, 180);
        var safeLimit = Math.Clamp(limit, 1, 100);
        var cutoff = DateTime.UtcNow.AddDays(-safeDays);

        var query = _db.AgentRuns
            .AsNoTracking()
            .Where(r => r.CreatedAt >= cutoff);

        if (!string.IsNullOrWhiteSpace(route))
        {
            var rVal = route.Trim().ToLower();
            query = query.Where(r => r.RouteSelected != null && r.RouteSelected.ToLower() == rVal);
        }
        if (!string.IsNullOrWhiteSpace(outcome))
        {
            var oVal = outcome.Trim().ToLower();
            query = query.Where(r => r.Outcome.ToLower() == oVal);
        }
        if (tier.HasValue)
        {
            query = query.Where(r => r.DecisionTier == tier.Value);
        }

        var items = await query
            .OrderByDescending(r => r.CreatedAt)
            .Take(safeLimit)
            .Select(r => new
            {
                r.Id,
                r.RunId,
                r.TicketId,
                ticketRef = r.Ticket.TicketRef,
                r.AutonomyMode,
                r.RouteSelected,
                r.StepCount,
                r.EvaluatorStatus,
                r.DecisionTier,
                r.Outcome,
                r.TotalLatencyMs,
                r.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return Ok(new { items });
    }

    private static Dictionary<string, int> GroupCount(IEnumerable<string> values) =>
        values.GroupBy(v => v).ToDictionary(g => g.Key, g => g.Count());

    private static double? AvgDecimal(IEnumerable<decimal?> values)
    {
        var list = values.Where(v => v.HasValue).Select(v => (double)v!.Value).ToList();
        return list.Count > 0 ? Math.Round(list.Average(), 2) : null;
    }

    private static T? ParseJsonOrDefault<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return default;
        try
        {
            return JsonSerializer.Deserialize<T>(json);
        }
        catch
        {
            return default;
        }
    }
}
