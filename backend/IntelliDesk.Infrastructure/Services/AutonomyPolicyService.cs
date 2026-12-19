using System.Text.Json;
using IntelliDesk.Application.DTOs.Ai;
using IntelliDesk.Application.DTOs.Autonomy;
using IntelliDesk.Application.Exceptions;
using IntelliDesk.Application.Interfaces;
using IntelliDesk.Domain.Entities;
using IntelliDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IntelliDesk.Infrastructure.Services;

public class AutonomyPolicyService : IAutonomyPolicyService
{
    private readonly AppDbContext _db;
    private readonly ILogger<AutonomyPolicyService> _logger;

    private static readonly string[] AllowedModes = { "Off", "Shadow", "Assisted", "AutoTriage" };
    private static readonly string[] AllowedPriorities = { "Low", "Medium", "High", "Critical" };
    private static readonly string[] HighRiskKeywords =
    {
        "security breach", "unauthorized access", "admin privilege", "rbac grant",
        "deactivate account", "terminate account", "production outage", "payroll", "data loss"
    };

    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public AutonomyPolicyService(AppDbContext db, ILogger<AutonomyPolicyService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<AgentSettingsDto> GetSettingsAsync(CancellationToken cancellationToken = default)
    {
        var s = await EnsureSettingsRowAsync(cancellationToken);
        return MapSettings(s);
    }

    public async Task<AgentSettingsDto> UpdateSettingsAsync(
        UpdateAgentSettingsRequest request,
        int adminUserId,
        CancellationToken cancellationToken = default)
    {
        var normalizedMode = AllowedModes.FirstOrDefault(m =>
            string.Equals(m, request.Mode?.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw new BusinessRuleException("Mode must be one of: Off, Shadow, Assisted, AutoTriage.");

        var s = await EnsureSettingsRowAsync(cancellationToken);
        var before = $"{s.Mode}|conf={s.MinAutoExecuteConfidence}|sim={s.MinAutoExecuteSimilarity}|cat={s.EnableAutoCategoryPriority}|asg={s.EnableAutoAssign}|dup={s.EnableDuplicateLink}|ack={s.EnableAutoAckReply}";

        s.Mode = normalizedMode;
        s.MinAutoExecuteConfidence = Math.Clamp(request.MinAutoExecuteConfidence, 0.50m, 0.99m);
        s.MinAutoExecuteSimilarity = Math.Clamp(request.MinAutoExecuteSimilarity, 0.30m, 0.95m);
        s.EnableAutoCategoryPriority = request.EnableAutoCategoryPriority;
        s.EnableAutoAssign = request.EnableAutoAssign;
        s.EnableDuplicateLink = request.EnableDuplicateLink;
        s.EnableAutoAckReply = request.EnableAutoAckReply;
        s.UpdatedByUserId = adminUserId;
        s.UpdatedAt = DateTime.UtcNow;

        var after = $"{s.Mode}|conf={s.MinAutoExecuteConfidence}|sim={s.MinAutoExecuteSimilarity}|cat={s.EnableAutoCategoryPriority}|asg={s.EnableAutoAssign}|dup={s.EnableDuplicateLink}|ack={s.EnableAutoAckReply}";
        _db.AuditLogs.Add(new AuditLog
        {
            UserId = adminUserId,
            Action = "AGENT_SETTINGS_UPDATED",
            EntityType = "AgentSettings",
            EntityId = "1",
            Details = Truncate($"Before: {before} | After: {after}", 1800),
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync(cancellationToken);
        return MapSettings(s);
    }

    public async Task EvaluateAndApplyAsync(
        long ticketId,
        AiAnalyseTicketResponse aiResponse,
        string runId,
        long? aiAnalysisId = null,
        CancellationToken cancellationToken = default)
    {
        var settings = await EnsureSettingsRowAsync(cancellationToken);
        var calibratedConf = Math.Clamp(aiResponse.Confidence, 0m, 1m);
        var maxSim = Math.Clamp(aiResponse.MaxSimilarity, 0m, 1m);
        var emittedActions = new List<object>();

        if (string.Equals(settings.Mode, "Off", StringComparison.OrdinalIgnoreCase))
        {
            await TryPersistAgentRunAsync(ticketId, aiAnalysisId, runId, settings.Mode, aiResponse, calibratedConf, maxSim, null, "SkippedOff", emittedActions, cancellationToken);
            return;
        }

        var ticket = await _db.Tickets
            .Include(t => t.Status)
            .Include(t => t.Category)
            .FirstOrDefaultAsync(t => t.TicketId == ticketId, cancellationToken);
        if (ticket is null)
            return;

        // Hard blocks always force Tier 2 ManualOnly regardless of mode
        var hardBlockReason = GetHardBlockReason(ticket, aiResponse);
        if (hardBlockReason is not null)
        {
            var idemp = $"ticket:{ticketId}:{runId}:escalate_manual_review";
            var status = settings.Mode == "Shadow" ? "ShadowLogged" : "ManualOnly";
            if (!await _db.AgentActionProposals.AnyAsync(p => p.IdempotencyKey == idemp, cancellationToken))
            {
                var prop = new AgentActionProposal
                {
                    TicketId = ticketId,
                    RunId = runId,
                    IdempotencyKey = idemp,
                    ActionType = "escalate_manual_review",
                    Tier = 2,
                    Status = status,
                    PayloadJson = JsonSerializer.Serialize(new { reason = hardBlockReason, route = aiResponse.RouteSelected }, JsonOpts),
                    Reason = Truncate(hardBlockReason, 1000),
                    CalibratedConfidence = calibratedConf,
                    MaxSimilarity = maxSim,
                    CreatedAt = DateTime.UtcNow
                };
                _db.AgentActionProposals.Add(prop);
                _db.AuditLogs.Add(new AuditLog
                {
                    UserId = null,
                    Action = settings.Mode == "Shadow" ? "AGENT_SHADOW_LOGGED" : "AGENT_MANUAL_REVIEW",
                    EntityType = "Ticket",
                    EntityId = ticketId.ToString(),
                    Details = Truncate($"actor=IntelliDesk-Agent|runId={runId}|action=escalate_manual_review|tier=2|reason={hardBlockReason}", 1800),
                    CreatedAt = DateTime.UtcNow
                });
                await _db.SaveChangesAsync(cancellationToken);
                emittedActions.Add(new { proposalId = prop.Id, actionType = prop.ActionType, tier = prop.Tier, status = prop.Status });
            }
            var hardOutcome = aiResponse.AbstentionTriggered ? "Abstained" : (settings.Mode == "Shadow" ? "ShadowLogged" : "ManualOnly");
            await TryPersistAgentRunAsync(ticketId, aiAnalysisId, runId, settings.Mode, aiResponse, calibratedConf, maxSim, 2, hardOutcome, emittedActions, cancellationToken);
            return;
        }

        int? highestTier = null;
        var anyAutoExecuted = false;
        var anyProposed = false;
        var candidates = await BuildCandidateActionsAsync(ticket, aiResponse, runId, settings, calibratedConf, maxSim, cancellationToken);
        foreach (var cand in candidates)
        {
            if (await _db.AgentActionProposals.AnyAsync(p => p.IdempotencyKey == cand.IdempotencyKey, cancellationToken))
                continue;

            var tier = ComputeTier(cand.ToggleEnabled, aiResponse.EvaluatorPassed, calibratedConf, maxSim, settings);
            highestTier = highestTier.HasValue ? Math.Max(highestTier.Value, tier) : tier;
            var prop = new AgentActionProposal
            {
                TicketId = ticketId,
                RunId = runId,
                IdempotencyKey = cand.IdempotencyKey,
                ActionType = cand.ActionType,
                Tier = tier,
                PayloadJson = cand.PayloadJson,
                Reason = Truncate(cand.Reason, 1000),
                CalibratedConfidence = calibratedConf,
                MaxSimilarity = maxSim,
                CreatedAt = DateTime.UtcNow
            };

            if (settings.Mode == "Shadow")
            {
                prop.Status = "ShadowLogged";
                _db.AgentActionProposals.Add(prop);
                _db.AuditLogs.Add(new AuditLog
                {
                    UserId = null,
                    Action = "AGENT_SHADOW_LOGGED",
                    EntityType = "Ticket",
                    EntityId = ticketId.ToString(),
                    Details = Truncate($"actor=IntelliDesk-Agent|runId={runId}|action={cand.ActionType}|tier={tier}|Shadow mode — no ticket modified", 1800),
                    CreatedAt = DateTime.UtcNow
                });
                await _db.SaveChangesAsync(cancellationToken);
                emittedActions.Add(new { proposalId = prop.Id, actionType = prop.ActionType, tier = prop.Tier, status = prop.Status });
                continue;
            }

            if (settings.Mode == "AutoTriage" && tier == 0)
            {
                await ExecuteProposalInternalAsync(ticket, prop, null, null, isAutonomous: true, cancellationToken);
                anyAutoExecuted = true;
                emittedActions.Add(new { proposalId = prop.Id, actionType = prop.ActionType, tier = prop.Tier, status = prop.Status });
                continue;
            }

            prop.Status = "Proposed";
            anyProposed = true;
            _db.AgentActionProposals.Add(prop);
            _db.AuditLogs.Add(new AuditLog
            {
                UserId = null,
                Action = "AGENT_ACTION_PROPOSED",
                EntityType = "Ticket",
                EntityId = ticketId.ToString(),
                Details = Truncate($"actor=IntelliDesk-Agent|runId={runId}|action={cand.ActionType}|tier={tier}|reason={cand.Reason}", 1800),
                CreatedAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync(cancellationToken);
            emittedActions.Add(new { proposalId = prop.Id, actionType = prop.ActionType, tier = prop.Tier, status = prop.Status });
        }

        var outcome = settings.Mode == "Shadow"
            ? "ShadowLogged"
            : anyAutoExecuted
                ? "AutoExecuted"
                : anyProposed
                    ? "Proposed"
                    : "ManualOnly";
        await TryPersistAgentRunAsync(ticketId, aiAnalysisId, runId, settings.Mode, aiResponse, calibratedConf, maxSim, highestTier ?? 0, outcome, emittedActions, cancellationToken);
    }

    private async Task TryPersistAgentRunAsync(
        long ticketId,
        long? aiAnalysisId,
        string runId,
        string autonomyMode,
        AiAnalyseTicketResponse ai,
        decimal calibratedConf,
        decimal maxSim,
        int? decisionTier,
        string outcome,
        List<object> emittedActions,
        CancellationToken cancellationToken)
    {
        try
        {
            if (await _db.AgentRuns.AnyAsync(r => r.RunId == runId, cancellationToken))
                return;

            var loopStep = ai.TraceSteps.FirstOrDefault(t => t.Step == "agent_react_loop");
            var run = new AgentRun
            {
                RunId = runId,
                TicketId = ticketId,
                AiAnalysisId = aiAnalysisId,
                AutonomyMode = autonomyMode,
                RouteSelected = string.IsNullOrWhiteSpace(ai.RouteSelected) ? null : Truncate(ai.RouteSelected, 50),
                RouteConfidence = ai.RouteConfidence,
                RecommendedQueue = string.IsNullOrWhiteSpace(ai.RecommendedQueue) ? null : Truncate(ai.RecommendedQueue, 100),
                SuggestedSlaTier = string.IsNullOrWhiteSpace(ai.SuggestedSlaTier) ? null : Truncate(ai.SuggestedSlaTier, 50),
                StepCount = ai.AgentStepsUsed,
                StopReason = string.IsNullOrWhiteSpace(ai.AgentStopReason) ? null : Truncate(ai.AgentStopReason, 50),
                RevisionCount = ai.RevisionCount,
                InjectionFlagged = ai.InjectionFlagged,
                AbstentionTriggered = ai.AbstentionTriggered,
                LowKbMatch = ai.LowKbMatch,
                EvaluatorStatus = string.IsNullOrWhiteSpace(ai.EvaluatorVerdict?.Status) ? null : Truncate(ai.EvaluatorVerdict.Status, 30),
                EvaluatorScore = ai.EvaluatorVerdict?.Score,
                DecisionTier = decisionTier,
                MaxSimilarity = maxSim,
                CalibratedConfidence = calibratedConf,
                PreflightMs = ai.PreflightMs,
                AgentLoopMs = loopStep?.LatencyMs,
                EvaluatorLatencyMs = ai.EvaluatorLatencyMs,
                TotalLatencyMs = ai.TotalLatencyMs,
                Outcome = Truncate(outcome, 40),
                SafetyFlagsJson = ai.SafetyFlags.Count > 0 ? JsonSerializer.Serialize(ai.SafetyFlags, JsonOpts) : null,
                TraceStepsJson = ai.TraceSteps.Count > 0 ? JsonSerializer.Serialize(ai.TraceSteps, JsonOpts) : null,
                ToolCallsJson = ai.ToolCalls.Count > 0 ? JsonSerializer.Serialize(ai.ToolCalls, JsonOpts) : null,
                EvaluatorVerdictJson = ai.EvaluatorVerdict is not null ? JsonSerializer.Serialize(ai.EvaluatorVerdict, JsonOpts) : null,
                AutoActionsTakenJson = emittedActions.Count > 0 ? JsonSerializer.Serialize(emittedActions, JsonOpts) : null,
                CreatedAt = DateTime.UtcNow
            };
            _db.AgentRuns.Add(run);
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to persist AGENT_RUNS row for ticket {TicketId} run {RunId}.", ticketId, runId);
            try
            {
                _db.AuditLogs.Add(new AuditLog
                {
                    UserId = null,
                    Action = "AGENT_TRACE_PERSIST_ERROR",
                    EntityType = "Ticket",
                    EntityId = ticketId.ToString(),
                    Details = Truncate($"runId={runId}|error={ex.Message}", 1800),
                    CreatedAt = DateTime.UtcNow
                });
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                // Suppress secondary audit logging failure
            }
        }
    }

    public async Task<TicketAgentActionsResponseDto> GetTicketAgentActionsAsync(
        long ticketId,
        CancellationToken cancellationToken = default)
    {
        var settings = await EnsureSettingsRowAsync(cancellationToken);
        var proposals = await _db.AgentActionProposals
            .AsNoTracking()
            .Include(p => p.DecidedByUser)
            .Where(p => p.TicketId == ticketId)
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .ToListAsync(cancellationToken);

        var items = proposals.Select(MapProposal).ToList();
        return new TicketAgentActionsResponseDto
        {
            CurrentMode = settings.Mode,
            TicketHighestTier = items.Count > 0 ? items.Max(p => p.Tier) : 0,
            LatestRunId = items.FirstOrDefault()?.RunId,
            Proposals = items
        };
    }

    public async Task<AgentActionProposalDto> ApproveProposalAsync(
        long ticketId,
        long proposalId,
        ApproveProposalRequest request,
        int userId,
        CancellationToken cancellationToken = default)
    {
        var prop = await _db.AgentActionProposals
            .FirstOrDefaultAsync(p => p.Id == proposalId && p.TicketId == ticketId, cancellationToken)
            ?? throw new NotFoundException($"Agent proposal {proposalId} was not found for ticket {ticketId}.");

        if (prop.Status != "Proposed" && prop.Status != "ShadowLogged")
            throw new BusinessRuleException($"Proposal in status '{prop.Status}' cannot be approved.");

        var ticket = await _db.Tickets
            .Include(t => t.Status)
            .FirstOrDefaultAsync(t => t.TicketId == ticketId, cancellationToken)
            ?? throw new NotFoundException($"Ticket {ticketId} was not found.");

        await ExecuteProposalInternalAsync(ticket, prop, userId, request.EditedMessage, isAutonomous: false, cancellationToken);
        var reloaded = await _db.AgentActionProposals
            .AsNoTracking()
            .Include(p => p.DecidedByUser)
            .FirstAsync(p => p.Id == prop.Id, cancellationToken);
        return MapProposal(reloaded);
    }

    public async Task<AgentActionProposalDto> RejectProposalAsync(
        long ticketId,
        long proposalId,
        RejectProposalRequest request,
        int userId,
        CancellationToken cancellationToken = default)
    {
        var prop = await _db.AgentActionProposals
            .FirstOrDefaultAsync(p => p.Id == proposalId && p.TicketId == ticketId, cancellationToken)
            ?? throw new NotFoundException($"Agent proposal {proposalId} was not found for ticket {ticketId}.");

        if (prop.Status != "Proposed" && prop.Status != "ShadowLogged")
            throw new BusinessRuleException($"Proposal in status '{prop.Status}' cannot be rejected.");

        prop.Status = "Rejected";
        prop.DecidedAt = DateTime.UtcNow;
        prop.DecidedByUserId = userId;
        if (!string.IsNullOrWhiteSpace(request.Reason))
            prop.Reason = Truncate($"{prop.Reason} | Rejected: {request.Reason.Trim()}", 1000);

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            Action = "AGENT_ACTION_REJECTED",
            EntityType = "Ticket",
            EntityId = ticketId.ToString(),
            Details = Truncate($"runId={prop.RunId}|action={prop.ActionType}|proposalId={prop.Id}", 1800),
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync(cancellationToken);
        var reloaded = await _db.AgentActionProposals
            .AsNoTracking()
            .Include(p => p.DecidedByUser)
            .FirstAsync(p => p.Id == prop.Id, cancellationToken);
        return MapProposal(reloaded);
    }

    public async Task<AgentActionProposalDto> UndoProposalAsync(
        long ticketId,
        long proposalId,
        int userId,
        CancellationToken cancellationToken = default)
    {
        var prop = await _db.AgentActionProposals
            .FirstOrDefaultAsync(p => p.Id == proposalId && p.TicketId == ticketId, cancellationToken)
            ?? throw new NotFoundException($"Agent proposal {proposalId} was not found for ticket {ticketId}.");

        if (!IsReversible(prop.ActionType) || (prop.Status != "AutoExecuted" && prop.Status != "Approved"))
            throw new BusinessRuleException("Only AutoExecuted or Approved reversible actions can be undone.");

        if (string.IsNullOrWhiteSpace(prop.PreviousStateJson))
            throw new BusinessRuleException("No previous state snapshot is available for undo.");

        var ticket = await _db.Tickets
            .FirstOrDefaultAsync(t => t.TicketId == ticketId, cancellationToken)
            ?? throw new NotFoundException($"Ticket {ticketId} was not found.");

        using var prevDoc = JsonDocument.Parse(prop.PreviousStateJson);
        using var payDoc = JsonDocument.Parse(prop.PayloadJson);
        var prev = prevDoc.RootElement;
        var pay = payDoc.RootElement;

        if (prop.ActionType == "auto_set_category_priority")
        {
            var appliedCat = pay.TryGetProperty("categoryId", out var ac) && ac.ValueKind == JsonValueKind.Number ? ac.GetInt32() : (int?)null;
            var appliedPri = pay.TryGetProperty("priority", out var ap) && ap.ValueKind == JsonValueKind.String ? ap.GetString() : null;

            if ((appliedCat.HasValue && ticket.CategoryId != appliedCat.Value) ||
                (!string.IsNullOrEmpty(appliedPri) && !string.Equals(ticket.Priority, appliedPri, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ConflictException("Ticket was modified after the agent action; undo aborted to avoid overwriting manual changes.");
            }

            if (prev.TryGetProperty("categoryId", out var pc) && pc.ValueKind == JsonValueKind.Number)
                ticket.CategoryId = pc.GetInt32();
            if (prev.TryGetProperty("priority", out var pp) && pp.ValueKind == JsonValueKind.String)
                ticket.Priority = pp.GetString() ?? ticket.Priority;
            if (prev.TryGetProperty("statusId", out var ps) && ps.ValueKind == JsonValueKind.Number)
                ticket.StatusId = ps.GetInt32();
        }
        else if (prop.ActionType == "auto_assign_analyst")
        {
            var appliedAssignee = pay.TryGetProperty("assigneeId", out var aa) && aa.ValueKind == JsonValueKind.Number ? aa.GetInt32() : (int?)null;
            if (appliedAssignee.HasValue && ticket.AssignedTo != appliedAssignee.Value)
                throw new ConflictException("Ticket was modified after the agent action; undo aborted to avoid overwriting manual changes.");

            ticket.AssignedTo = prev.TryGetProperty("assignedTo", out var pa) && pa.ValueKind == JsonValueKind.Number
                ? pa.GetInt32()
                : null;
            if (prev.TryGetProperty("statusId", out var ps) && ps.ValueKind == JsonValueKind.Number)
                ticket.StatusId = ps.GetInt32();
        }

        ticket.UpdatedAt = DateTime.UtcNow;
        prop.Status = "Undone";
        prop.DecidedAt = DateTime.UtcNow;
        prop.DecidedByUserId = userId;

        _db.TicketHistories.Add(new TicketHistory
        {
            TicketId = ticketId,
            ChangedBy = userId,
            FieldName = "AgentUndo",
            OldValue = prop.ActionType,
            NewValue = "Undone",
            ChangedAt = DateTime.UtcNow
        });
        _db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            Action = "AGENT_ACTION_UNDONE",
            EntityType = "Ticket",
            EntityId = ticketId.ToString(),
            Details = Truncate($"runId={prop.RunId}|action={prop.ActionType}|proposalId={prop.Id}", 1800),
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync(cancellationToken);
        var reloaded = await _db.AgentActionProposals
            .AsNoTracking()
            .Include(p => p.DecidedByUser)
            .FirstAsync(p => p.Id == prop.Id, cancellationToken);
        return MapProposal(reloaded);
    }

    private async Task ExecuteProposalInternalAsync(
        Ticket ticket,
        AgentActionProposal prop,
        int? actorUserId,
        string? editedMessage,
        bool isAutonomous,
        CancellationToken cancellationToken)
    {
        var previousSnapshot = JsonSerializer.Serialize(new
        {
            categoryId = ticket.CategoryId,
            priority = ticket.Priority,
            statusId = ticket.StatusId,
            assignedTo = ticket.AssignedTo
        }, JsonOpts);

        var historyActorId = actorUserId ?? ticket.RequesterId;
        using var payDoc = JsonDocument.Parse(prop.PayloadJson);
        var pay = payDoc.RootElement;

        if (prop.ActionType == "auto_set_category_priority")
        {
            prop.PreviousStateJson = previousSnapshot;
            if (pay.TryGetProperty("categoryId", out var cEl) && cEl.ValueKind == JsonValueKind.Number)
                ticket.CategoryId = cEl.GetInt32();
            if (pay.TryGetProperty("priority", out var pEl) && pEl.ValueKind == JsonValueKind.String)
                ticket.Priority = pEl.GetString() ?? ticket.Priority;
            var triagedStatus = await _db.TicketStatuses.AsNoTracking()
                .Where(s => s.StatusName == "Triaged")
                .Select(s => s.StatusId)
                .FirstOrDefaultAsync(cancellationToken);
            if (triagedStatus > 0 && ticket.Status.StatusName == "New")
                ticket.StatusId = triagedStatus;
            ticket.UpdatedAt = DateTime.UtcNow;
        }
        else if (prop.ActionType == "auto_assign_analyst")
        {
            prop.PreviousStateJson = previousSnapshot;
            if (pay.TryGetProperty("assigneeId", out var aEl) && aEl.ValueKind == JsonValueKind.Number)
                ticket.AssignedTo = aEl.GetInt32();
            var assignedStatus = await _db.TicketStatuses.AsNoTracking()
                .Where(s => s.StatusName == "Assigned")
                .Select(s => s.StatusId)
                .FirstOrDefaultAsync(cancellationToken);
            if (assignedStatus > 0 && (ticket.Status.StatusName == "New" || ticket.Status.StatusName == "Triaged"))
                ticket.StatusId = assignedStatus;
            ticket.UpdatedAt = DateTime.UtcNow;
        }
        else if (prop.ActionType == "auto_link_duplicate")
        {
            var noteText = !string.IsNullOrWhiteSpace(editedMessage)
                ? editedMessage.Trim()
                : (pay.TryGetProperty("message", out var mEl) ? mEl.GetString() ?? "Possible duplicate ticket linked." : "Possible duplicate ticket linked.");
            _db.TicketComments.Add(new TicketComment
            {
                TicketId = ticket.TicketId,
                AuthorId = historyActorId,
                Body = Truncate(noteText, 2000),
                IsInternal = true,
                CreatedAt = DateTime.UtcNow
            });
        }
        else if (prop.ActionType == "auto_post_ack_reply")
        {
            var msg = !string.IsNullOrWhiteSpace(editedMessage)
                ? editedMessage.Trim()
                : (pay.TryGetProperty("message", out var mEl) ? mEl.GetString() ?? "Your ticket has been received." : "Your ticket has been received.");
            _db.TicketComments.Add(new TicketComment
            {
                TicketId = ticket.TicketId,
                AuthorId = historyActorId,
                Body = Truncate(msg, 2000),
                IsInternal = false,
                CreatedAt = DateTime.UtcNow
            });
            _db.Notifications.Add(new Notification
            {
                UserId = ticket.RequesterId,
                TicketId = ticket.TicketId,
                Type = "TicketReply",
                Message = Truncate($"IT Support replied on {ticket.TicketRef}.", 480),
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            });
        }

        prop.Status = isAutonomous ? "AutoExecuted" : "Approved";
        prop.DecidedAt = DateTime.UtcNow;
        prop.DecidedByUserId = actorUserId;

        if (prop.Id == 0)
            _db.AgentActionProposals.Add(prop);

        _db.TicketHistories.Add(new TicketHistory
        {
            TicketId = ticket.TicketId,
            ChangedBy = historyActorId,
            FieldName = isAutonomous ? "AgentAutoAction" : "AgentApprovedAction",
            OldValue = null,
            NewValue = Truncate($"{prop.ActionType} ({prop.Status})", 500),
            ChangedAt = DateTime.UtcNow
        });

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = isAutonomous ? "AGENT_ACTION_EXECUTED" : "AGENT_ACTION_APPROVED",
            EntityType = "Ticket",
            EntityId = ticket.TicketId.ToString(),
            Details = Truncate($"actor={(isAutonomous ? "IntelliDesk-Agent" : $"User:{actorUserId}")}|runId={prop.RunId}|action={prop.ActionType}|tier={prop.Tier}|reason={prop.Reason}", 1800),
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<List<(string ActionType, string IdempotencyKey, string PayloadJson, string Reason, bool ToggleEnabled)>> BuildCandidateActionsAsync(
        Ticket ticket,
        AiAnalyseTicketResponse ai,
        string runId,
        AgentSettings settings,
        decimal conf,
        decimal maxSim,
        CancellationToken cancellationToken)
    {
        var list = new List<(string, string, string, string, bool)>();

        // 1. Category / Priority triage
        if (!string.IsNullOrWhiteSpace(ai.PredictedCategory))
        {
            var catLower = ai.PredictedCategory.Trim().ToLower();
            var cat = await _db.Categories.AsNoTracking()
                .Where(c => c.IsActive && c.Name.ToLower() == catLower)
                .Select(c => new { c.CategoryId, c.Name })
                .FirstOrDefaultAsync(cancellationToken);

            var targetPriority = AllowedPriorities.FirstOrDefault(p =>
                string.Equals(p, ai.PredictedPriority?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? ticket.Priority;

            // Never auto-downgrade Critical or High priority tickets
            if (IsPriorityDowngrade(ticket.Priority, targetPriority))
                targetPriority = ticket.Priority;

            if (cat is not null && (cat.CategoryId != ticket.CategoryId || !string.Equals(targetPriority, ticket.Priority, StringComparison.OrdinalIgnoreCase)))
            {
                var payload = JsonSerializer.Serialize(new
                {
                    categoryId = cat.CategoryId,
                    categoryName = cat.Name,
                    priority = targetPriority
                }, JsonOpts);
                list.Add((
                    "auto_set_category_priority",
                    $"ticket:{ticket.TicketId}:{runId}:auto_set_category_priority",
                    payload,
                    $"AI suggested category '{cat.Name}' and priority '{targetPriority}' (conf={conf:F2}, sim={maxSim:F2}).",
                    settings.EnableAutoCategoryPriority
                ));
            }
        }

        // 2. Least-loaded analyst auto-assignment (only when currently unassigned)
        if (!ticket.AssignedTo.HasValue)
        {
            var activeCounts = await _db.Tickets.AsNoTracking()
                .Where(t => t.AssignedTo != null && t.Status.StatusName != "Resolved" && t.Status.StatusName != "Closed")
                .GroupBy(t => t.AssignedTo!.Value)
                .Select(g => new { AnalystId = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken);
            var countMap = activeCounts.ToDictionary(x => x.AnalystId, x => x.Count);

            var analysts = await _db.Users.AsNoTracking()
                .Where(u => u.IsActive && u.Role.RoleName == "IT_Support")
                .Select(u => new { u.UserId, u.FullName })
                .ToListAsync(cancellationToken);

            var pick = analysts
                .OrderBy(a => countMap.TryGetValue(a.UserId, out var c) ? c : 0)
                .ThenBy(a => a.UserId)
                .FirstOrDefault();

            if (pick is not null)
            {
                var load = countMap.TryGetValue(pick.UserId, out var lc) ? lc : 0;
                var payload = JsonSerializer.Serialize(new
                {
                    assigneeId = pick.UserId,
                    assigneeName = pick.FullName,
                    activeLoad = load
                }, JsonOpts);
                list.Add((
                    "auto_assign_analyst",
                    $"ticket:{ticket.TicketId}:auto_assign_analyst",
                    payload,
                    $"Least-loaded active IT_Support analyst: {pick.FullName} ({load} open).",
                    settings.EnableAutoAssign
                ));
            }
        }

        // 3. Internal duplicate link note
        var firstDup = ai.PossibleDuplicateTickets.FirstOrDefault(d => !string.IsNullOrWhiteSpace(d.TicketRef));
        if (firstDup is not null)
        {
            var dupOwned = await _db.Tickets.AsNoTracking()
                .AnyAsync(t => t.TicketRef == firstDup.TicketRef && t.RequesterId == ticket.RequesterId && t.TicketId != ticket.TicketId, cancellationToken);
            if (dupOwned)
            {
                var msg = $"[Internal Duplicate Link] Possible related ticket for same requester: {firstDup.TicketRef} ({firstDup.Status}) - {firstDup.Title}";
                var payload = JsonSerializer.Serialize(new
                {
                    duplicateTicketRef = firstDup.TicketRef,
                    message = msg
                }, JsonOpts);
                list.Add((
                    "auto_link_duplicate",
                    $"ticket:{ticket.TicketId}:auto_link_duplicate:{firstDup.TicketRef}",
                    payload,
                    $"Detected prior ticket {firstDup.TicketRef} from the same requester.",
                    settings.EnableDuplicateLink
                ));
            }
        }

        // 4. Safe KB-cited acknowledgment reply
        var hasPublicItReply = await _db.TicketComments.AsNoTracking()
            .AnyAsync(c => c.TicketId == ticket.TicketId && !c.IsInternal && c.AuthorId != ticket.RequesterId, cancellationToken);
        var validCited = ai.CitedArticles.Where(c => !string.IsNullOrWhiteSpace(c.KbId)).ToList();
        if (!hasPublicItReply && validCited.Count > 0)
        {
            var refs = string.Join(", ", validCited.Take(2).Select(c => $"{c.KbId} ({c.Title})"));
            var ackMessage = $"Hi,\n\nThank you for contacting IT Support regarding '{ticket.Title}'. We have logged your request and our team is reviewing relevant guidance ({refs}). No account or system changes have been made yet; an analyst will follow up with next steps shortly.\n\nBest regards,\nLDS IT Service Desk";
            var payload = JsonSerializer.Serialize(new
            {
                message = ackMessage,
                citedKbIds = validCited.Select(c => c.KbId).ToList()
            }, JsonOpts);
            list.Add((
                "auto_post_ack_reply",
                $"ticket:{ticket.TicketId}:auto_post_ack_reply",
                payload,
                $"Safe KB-cited acknowledgment ready ({validCited.Count} validated KB citation(s)).",
                settings.EnableAutoAckReply
            ));
        }

        return list;
    }

    private static string? GetHardBlockReason(Ticket ticket, AiAnalyseTicketResponse ai)
    {
        if (ai.InjectionFlagged)
            return "Prompt-injection / safety flag detected.";
        if (ai.AbstentionTriggered || ai.LowKbMatch || string.Equals(ai.RouteSelected, "out_of_scope_abstain", StringComparison.OrdinalIgnoreCase))
            return "Abstention / low KB match / out-of-scope route.";
        if (ai.EvaluatorPassed == false || ai.ManualReviewRequired)
            return "Evaluator failed or flagged manual review.";

        var isCritical =
            string.Equals(ticket.Priority, "Critical", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(ai.PredictedPriority, "Critical", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(ai.SuggestedSlaTier, "P1", StringComparison.OrdinalIgnoreCase);

        if (isCritical)
            return "High-risk / security / critical ticket requires human triage.";

        var combinedText = $"{ticket.Title} {ticket.Description}".ToLowerInvariant();
        if (HighRiskKeywords.Any(kw => combinedText.Contains(kw)))
            return "High-risk / security / critical ticket requires human triage.";

        return null;
    }

    private static int ComputeTier(
        bool toggleEnabled,
        bool? evaluatorPassed,
        decimal calibratedConf,
        decimal maxSim,
        AgentSettings settings)
    {
        if (toggleEnabled &&
            evaluatorPassed == true &&
            calibratedConf >= settings.MinAutoExecuteConfidence &&
            maxSim >= settings.MinAutoExecuteSimilarity)
        {
            return 0;
        }
        return 1;
    }

    private static bool IsPriorityDowngrade(string current, string suggested)
    {
        int Rank(string p) => p.ToLowerInvariant() switch
        {
            "critical" => 4,
            "high" => 3,
            "medium" => 2,
            "low" => 1,
            _ => 0
        };
        return Rank(current) >= 3 && Rank(suggested) < Rank(current);
    }

    private static bool IsReversible(string actionType) =>
        actionType == "auto_set_category_priority" || actionType == "auto_assign_analyst";

    private async Task<AgentSettings> EnsureSettingsRowAsync(CancellationToken cancellationToken)
    {
        var s = await _db.AgentSettings.FirstOrDefaultAsync(x => x.Id == 1, cancellationToken);
        if (s is not null)
            return s;

        s = new AgentSettings
        {
            Id = 1,
            Mode = "Shadow",
            MinAutoExecuteConfidence = 0.80m,
            MinAutoExecuteSimilarity = 0.50m,
            EnableAutoCategoryPriority = true,
            EnableAutoAssign = true,
            EnableDuplicateLink = true,
            EnableAutoAckReply = false,
            UpdatedAt = DateTime.UtcNow
        };
        _db.AgentSettings.Add(s);
        await _db.SaveChangesAsync(cancellationToken);
        return s;
    }

    private static AgentSettingsDto MapSettings(AgentSettings s) => new()
    {
        Id = s.Id,
        Mode = s.Mode,
        MinAutoExecuteConfidence = s.MinAutoExecuteConfidence,
        MinAutoExecuteSimilarity = s.MinAutoExecuteSimilarity,
        EnableAutoCategoryPriority = s.EnableAutoCategoryPriority,
        EnableAutoAssign = s.EnableAutoAssign,
        EnableDuplicateLink = s.EnableDuplicateLink,
        EnableAutoAckReply = s.EnableAutoAckReply,
        UpdatedByUserId = s.UpdatedByUserId,
        UpdatedAt = s.UpdatedAt
    };

    private static AgentActionProposalDto MapProposal(AgentActionProposal p) => new()
    {
        Id = p.Id,
        TicketId = p.TicketId,
        RunId = p.RunId,
        IdempotencyKey = p.IdempotencyKey,
        ActionType = p.ActionType,
        Tier = p.Tier,
        Status = p.Status,
        PayloadJson = p.PayloadJson,
        PreviousStateJson = p.PreviousStateJson,
        Reason = p.Reason,
        CalibratedConfidence = p.CalibratedConfidence,
        MaxSimilarity = p.MaxSimilarity,
        CreatedAt = p.CreatedAt,
        DecidedAt = p.DecidedAt,
        DecidedByUserId = p.DecidedByUserId,
        ActorLabel = p.DecidedByUserId.HasValue ? (p.DecidedByUser?.FullName ?? $"User {p.DecidedByUserId}") : "IntelliDesk-Agent",
        CanApprove = p.Status == "Proposed" || p.Status == "ShadowLogged",
        CanReject = p.Status == "Proposed" || p.Status == "ShadowLogged",
        CanUndo = IsReversible(p.ActionType) && (p.Status == "AutoExecuted" || p.Status == "Approved") && !string.IsNullOrWhiteSpace(p.PreviousStateJson)
    };

    private static string Truncate(string value, int maxLen) =>
        value.Length <= maxLen ? value : value[..maxLen];
}
