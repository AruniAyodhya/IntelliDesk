import React, { useCallback, useEffect, useState } from "react";
import {
  Activity,
  ChevronDown,
  ChevronRight,
  Copy,
  Check,
  Loader2,
} from "lucide-react";
import { getTicketAgentRuns } from "../../api/autonomyApi";
import type { AgentRun } from "../../types/autonomy";

interface Props {
  ticketId: number;
  refreshSignal?: number;
}

const dotClass = (status: string) => {
  const s = status.toLowerCase();
  if (s === "ok" || s === "passed") return "bg-emerald-500";
  if (s === "fallback" || s === "revised_passed" || s === "shadowlogged" || s === "duplicate")
    return "bg-amber-500";
  if (s === "error" || s === "timeout" || s === "failed_escalated" || s === "unavailable")
    return "bg-rose-500";
  return "bg-slate-400";
};

export const AgentTraceViewer: React.FC<Props> = ({ ticketId, refreshSignal = 0 }) => {
  const [runs, setRuns] = useState<AgentRun[]>([]);
  const [selectedIdx, setSelectedIdx] = useState(0);
  const [expanded, setExpanded] = useState(false);
  const [loading, setLoading] = useState(false);
  const [copiedId, setCopiedId] = useState(false);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const data = await getTicketAgentRuns(ticketId);
      setRuns(data);
      setSelectedIdx(0);
    } catch {
      setRuns([]);
    } finally {
      setLoading(false);
    }
  }, [ticketId]);

  useEffect(() => {
    load();
  }, [load, refreshSignal]);

  const active = runs[selectedIdx];

  const handleCopyRunId = () => {
    if (!active) return;
    navigator.clipboard.writeText(active.runId).catch(() => {});
    setCopiedId(true);
    setTimeout(() => setCopiedId(false), 1500);
  };

  if (runs.length === 0 && !loading) {
    return (
      <div className="rounded-lg border border-slate-200 bg-white px-3.5 py-2.5 text-[11px] text-slate-500 flex items-center gap-2">
        <Activity className="w-3.5 h-3.5 text-slate-400" />
        <span>No execution trace recorded for this ticket yet.</span>
      </div>
    );
  }

  const headerSummary = active
    ? `${active.routeSelected ?? "unrouted"} · ${active.stepCount} step${active.stepCount === 1 ? "" : "s"} · ${
        active.evaluatorStatus ?? "skipped"
      }${active.totalLatencyMs != null ? ` · ${(active.totalLatencyMs / 1000).toFixed(1)}s` : ""}`
    : "Loading trace...";

  return (
    <div className="rounded-lg border border-slate-200 bg-white overflow-hidden">
      <button
        type="button"
        onClick={() => setExpanded((v) => !v)}
        className="w-full flex items-center justify-between gap-2 px-3.5 py-2.5 text-left hover:bg-slate-50 transition-colors"
      >
        <div className="flex items-center gap-2 min-w-0">
          {expanded ? (
            <ChevronDown className="w-3.5 h-3.5 text-slate-500 shrink-0" />
          ) : (
            <ChevronRight className="w-3.5 h-3.5 text-slate-500 shrink-0" />
          )}
          <Activity className="w-3.5 h-3.5 text-[#2563EB] shrink-0" />
          <span className="text-xs font-bold text-slate-700 shrink-0">Agent Execution Trace</span>
        </div>
        {loading ? (
          <Loader2 className="w-3.5 h-3.5 animate-spin text-slate-400" />
        ) : (
          <span className="text-[10px] font-medium text-slate-500 truncate">{headerSummary}</span>
        )}
      </button>

      {expanded && active && (
        <div className="border-t border-slate-100 p-3.5 space-y-3 text-xs">
          {runs.length > 1 && (
            <div className="flex items-center justify-between gap-2">
              <span className="text-[11px] font-medium text-slate-500">Run history</span>
              <select
                value={selectedIdx}
                onChange={(e) => setSelectedIdx(Number(e.target.value))}
                className="rounded border border-slate-200 bg-white px-2 py-1 text-[11px] text-slate-700"
              >
                {runs.map((r, idx) => (
                  <option key={r.id} value={idx}>
                    {new Date(r.createdAt).toLocaleString()} · {r.outcome}
                  </option>
                ))}
              </select>
            </div>
          )}

          {/* Meta & Latency Strip */}
          <div className="grid grid-cols-2 gap-2 rounded-lg bg-slate-50 border border-slate-100 p-2.5 text-[11px]">
            <div>
              <span className="text-slate-500">Mode:</span>{" "}
              <span className="font-semibold text-slate-800">{active.autonomyMode}</span>
            </div>
            <div>
              <span className="text-slate-500">Outcome:</span>{" "}
              <span className="font-semibold text-slate-800">{active.outcome}</span>
            </div>
            <div>
              <span className="text-slate-500">Preflight:</span>{" "}
              <span className="font-mono text-slate-700">{active.preflightMs ?? "—"} ms</span>
            </div>
            <div>
              <span className="text-slate-500">Loop / Eval:</span>{" "}
              <span className="font-mono text-slate-700">
                {active.agentLoopMs ?? "—"} / {active.evaluatorLatencyMs ?? "—"} ms
              </span>
            </div>
            <div className="col-span-2 flex items-center justify-between">
              <span className="font-mono text-[10px] text-slate-500 truncate">
                Run: {active.runId.slice(0, 12)}...
              </span>
              <button
                type="button"
                onClick={handleCopyRunId}
                className="inline-flex items-center gap-1 text-[10px] font-medium text-[#2563EB] hover:underline"
              >
                {copiedId ? <Check className="w-3 h-3" /> : <Copy className="w-3 h-3" />}
                {copiedId ? "Copied" : "Copy ID"}
              </button>
            </div>
          </div>

          {/* Step Timeline */}
          {active.traceSteps && active.traceSteps.length > 0 && (
            <div className="space-y-1.5">
              <p className="text-[10px] font-bold uppercase tracking-wider text-slate-500">
                Pipeline Steps
              </p>
              <div className="space-y-1.5 pl-1">
                {active.traceSteps.map((s, i) => (
                  <div key={`${s.step}-${i}`} className="flex items-start gap-2 text-[11px]">
                    <span className={`mt-1.5 h-2 w-2 rounded-full shrink-0 ${dotClass(s.status)}`} />
                    <div className="min-w-0 flex-1">
                      <div className="flex items-center justify-between gap-2">
                        <span className="font-semibold text-slate-800">{s.step}</span>
                        <span className="font-mono text-[10px] text-slate-400">
                          {(s.latency_ms ?? s.latencyMs ?? 0).toFixed(1)} ms
                        </span>
                      </div>
                      <p className="text-slate-500 truncate">{s.detail}</p>
                    </div>
                  </div>
                ))}
              </div>
            </div>
          )}

          {/* Tool Calls */}
          {active.toolCalls && active.toolCalls.length > 0 && (
            <div className="space-y-1.5">
              <p className="text-[10px] font-bold uppercase tracking-wider text-slate-500">
                Tool Calls ({active.toolCalls.length})
              </p>
              <div className="space-y-1.5">
                {active.toolCalls.map((tc, i) => {
                  const name = tc.tool_name ?? tc.toolName ?? "tool";
                  const args = tc.args_summary ?? tc.argsSummary ?? "";
                  const dup = tc.cached_duplicate ?? tc.cachedDuplicate ?? false;
                  const count = tc.result_count ?? tc.resultCount ?? 0;
                  const ms = tc.latency_ms ?? tc.latencyMs ?? 0;
                  return (
                    <div
                      key={`${name}-${i}`}
                      className="rounded border border-slate-100 bg-slate-50/70 p-2 text-[11px]"
                    >
                      <div className="flex items-center justify-between gap-2">
                        <span className="font-semibold text-slate-800">{name}</span>
                        <div className="flex items-center gap-1.5">
                          {dup && (
                            <span className="rounded bg-amber-100 px-1.5 py-0.5 text-[9px] font-semibold text-amber-800">
                              dup
                            </span>
                          )}
                          <span className="font-mono text-[10px] text-slate-500">
                            {count} hits · {ms.toFixed(0)} ms
                          </span>
                        </div>
                      </div>
                      {args && <p className="text-[10px] text-slate-500 truncate mt-0.5">{args}</p>}
                    </div>
                  );
                })}
              </div>
            </div>
          )}

          {/* Evaluator Verdict */}
          {active.evaluatorVerdict && (
            <div className="rounded border border-slate-200 p-2.5 space-y-1.5">
              <div className="flex items-center justify-between">
                <span className="text-[10px] font-bold uppercase tracking-wider text-slate-500">
                  Evaluator Verdict
                </span>
                <span className="text-[11px] font-semibold text-slate-800">
                  {active.evaluatorVerdict.status}
                  {active.evaluatorVerdict.score != null
                    ? ` (${active.evaluatorVerdict.score.toFixed(2)})`
                    : ""}
                </span>
              </div>
              {active.evaluatorVerdict.checks && (
                <div className="flex flex-wrap gap-1">
                  {[
                    ["Grounding", active.evaluatorVerdict.checks.grounding_ok ?? active.evaluatorVerdict.checks.groundingOk],
                    ["No Fab", active.evaluatorVerdict.checks.no_fabrication ?? active.evaluatorVerdict.checks.noFabrication],
                    ["Actions", active.evaluatorVerdict.checks.action_claims_safe ?? active.evaluatorVerdict.checks.actionClaimsSafe],
                    ["No Leak", active.evaluatorVerdict.checks.no_internal_leak ?? active.evaluatorVerdict.checks.noInternalLeak],
                    ["Tone", active.evaluatorVerdict.checks.tone_clear ?? active.evaluatorVerdict.checks.toneClear],
                  ].map(([label, ok]) => (
                    <span
                      key={String(label)}
                      className={`rounded-full px-2 py-0.5 text-[10px] font-semibold ${
                        ok ? "bg-emerald-100 text-emerald-800" : "bg-rose-100 text-rose-800"
                      }`}
                    >
                      {String(label)}
                    </span>
                  ))}
                </div>
              )}
              {(active.evaluatorVerdict.issues ?? []).map((iss, i) => (
                <p key={i} className="text-[10px] text-rose-700 leading-snug">
                  [{iss.severity}] {iss.detail}
                </p>
              ))}
            </div>
          )}
        </div>
      )}
    </div>
  );
};
