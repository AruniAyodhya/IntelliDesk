import React, { useCallback, useEffect, useState } from "react";
import {
  Activity,
  AlertTriangle,
  CheckCircle2,
  Loader2,
  RefreshCw,
  ShieldAlert,
} from "lucide-react";
import { getAgentMetrics, getRecentAgentRuns } from "../../api/autonomyApi";
import type { AgentMetricsResponse, RecentAgentRunSummary } from "../../types/autonomy";

const pct = (v: number | null | undefined) => (v == null ? "—" : `${(v * 100).toFixed(1)}%`);

export const ShadowReadinessSection: React.FC = () => {
  const [days, setDays] = useState(30);
  const [metrics, setMetrics] = useState<AgentMetricsResponse | null>(null);
  const [runs, setRuns] = useState<RecentAgentRunSummary[]>([]);
  const [routeFilter, setRouteFilter] = useState("");
  const [outcomeFilter, setOutcomeFilter] = useState("");
  const [loading, setLoading] = useState(true);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const [m, r] = await Promise.all([
        getAgentMetrics(days),
        getRecentAgentRuns({
          days,
          limit: 25,
          route: routeFilter || undefined,
          outcome: outcomeFilter || undefined,
        }),
      ]);
      setMetrics(m);
      setRuns(r);
    } catch {
      // Keep UI clean if no data yet
    } finally {
      setLoading(false);
    }
  }, [days, routeFilter, outcomeFilter]);

  useEffect(() => {
    load();
  }, [load]);

  const readinessBanner = (() => {
    if (!metrics) return null;
    if (metrics.readinessStatus === "ready_for_review") {
      return {
        label: "Ready for Auto-Triage Review",
        cls: "border-emerald-200 bg-emerald-50 text-emerald-800",
        icon: <CheckCircle2 className="w-4 h-4 shrink-0" />,
      };
    }
    if (metrics.readinessStatus === "needs_tuning") {
      return {
        label: "Needs Tuning Before Auto-Triage",
        cls: "border-amber-200 bg-amber-50 text-amber-800",
        icon: <AlertTriangle className="w-4 h-4 shrink-0" />,
      };
    }
    return {
      label: "Insufficient Data (Advisory Only)",
      cls: "border-slate-200 bg-slate-50 text-slate-700",
      icon: <ShieldAlert className="w-4 h-4 shrink-0" />,
    };
  })();

  const evalPassTotal = metrics
    ? metrics.evaluatorPassedCount + metrics.evaluatorRevisedPassedCount
    : 0;
  const evalDenom = metrics
    ? evalPassTotal + metrics.evaluatorFailedEscalatedCount
    : 0;
  const evalPassRate = evalDenom > 0 ? evalPassTotal / evalDenom : null;

  return (
    <section className="space-y-5 pt-4 border-t border-slate-200">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h2 className="text-lg font-bold text-[#1E3A8A] flex items-center gap-2">
            <Activity className="w-5 h-5 text-[#2563EB]" />
            <span>Shadow Mode Readiness & Agreement</span>
          </h2>
          <p className="text-xs text-slate-500 mt-0.5">
            Advisory metrics comparing shadow/proposed decisions against human triage outcomes.
          </p>
        </div>

        <div className="flex items-center gap-2">
          <div className="inline-flex rounded-lg border border-slate-200 bg-white p-0.5">
            {[7, 30, 90].map((d) => (
              <button
                key={d}
                type="button"
                onClick={() => setDays(d)}
                className={`px-2.5 py-1 text-xs font-semibold rounded-md transition-colors ${
                  days === d ? "bg-[#1E3A8A] text-white" : "text-slate-600 hover:bg-slate-50"
                }`}
              >
                {d}d
              </button>
            ))}
          </div>
          <button
            type="button"
            onClick={load}
            disabled={loading}
            className="inline-flex items-center gap-1 rounded-lg border border-slate-200 bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 hover:bg-slate-50 disabled:opacity-50"
          >
            <RefreshCw className={`w-3.5 h-3.5 ${loading ? "animate-spin" : ""}`} />
            <span>Refresh</span>
          </button>
        </div>
      </div>

      {loading && !metrics ? (
        <div className="flex items-center justify-center py-10">
          <Loader2 className="w-5 h-5 animate-spin text-[#2563EB]" />
        </div>
      ) : metrics ? (
        <>
          {readinessBanner && (
            <div className={`flex flex-wrap items-center justify-between gap-2 rounded-xl border px-4 py-3 text-sm font-semibold ${readinessBanner.cls}`}>
              <div className="flex items-center gap-2">
                {readinessBanner.icon}
                <span>{readinessBanner.label}</span>
              </div>
              <span className="text-xs font-medium">
                {metrics.shadowEvaluatedCount} evaluated · Agreement: {pct(metrics.shadowAgreementRate)}
              </span>
            </div>
          )}

          {/* KPI Cards */}
          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
            <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
              <p className="text-xs font-medium text-slate-500">Total Agent Runs</p>
              <p className="text-2xl font-bold text-[#1E3A8A] mt-1">{metrics.totalRuns}</p>
            </div>
            <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
              <p className="text-xs font-medium text-slate-500">Shadow Agreement</p>
              <p className="text-2xl font-bold text-emerald-700 mt-1">
                {pct(metrics.shadowAgreementRate)}
              </p>
              <p className="text-[11px] text-slate-400 mt-0.5">
                {metrics.shadowPendingCount} pending triage
              </p>
            </div>
            <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
              <p className="text-xs font-medium text-slate-500">Evaluator Pass Rate</p>
              <p className="text-2xl font-bold text-[#2563EB] mt-1">{pct(evalPassRate)}</p>
              <p className="text-[11px] text-slate-400 mt-0.5">
                {metrics.evaluatorRevisedPassedCount} revised · {metrics.evaluatorFailedEscalatedCount} escalated
              </p>
            </div>
            <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
              <p className="text-xs font-medium text-slate-500">Avg Latency / Steps</p>
              <p className="text-2xl font-bold text-slate-800 mt-1">
                {metrics.avgTotalLatencyMs != null ? `${(metrics.avgTotalLatencyMs / 1000).toFixed(1)}s` : "—"}
              </p>
              <p className="text-[11px] text-slate-400 mt-0.5">
                Avg {metrics.avgStepsPerRun} tool steps/run
              </p>
            </div>
          </div>

          {/* Breakdowns */}
          <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
            <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm space-y-3">
              <h3 className="text-xs font-bold uppercase tracking-wider text-slate-600">
                Runs by Route
              </h3>
              {Object.keys(metrics.runsByRoute).length === 0 ? (
                <p className="text-xs text-slate-400">No runs recorded in this window.</p>
              ) : (
                <div className="space-y-2">
                  {Object.entries(metrics.runsByRoute).map(([route, count]) => {
                    const width = metrics.totalRuns ? Math.round((count / metrics.totalRuns) * 100) : 0;
                    return (
                      <div key={route} className="space-y-1 text-xs">
                        <div className="flex justify-between">
                          <span className="font-medium text-slate-700">{route}</span>
                          <span className="text-slate-500">{count}</span>
                        </div>
                        <div className="h-2 rounded-full bg-slate-100 overflow-hidden">
                          <div className="h-full bg-[#2563EB] rounded-full" style={{ width: `${width}%` }} />
                        </div>
                      </div>
                    );
                  })}
                </div>
              )}
            </div>

            <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm space-y-3">
              <h3 className="text-xs font-bold uppercase tracking-wider text-slate-600">
                Shadow-vs-Human Agreement by Action
              </h3>
              {Object.keys(metrics.perActionBreakdown).length === 0 ? (
                <p className="text-xs text-slate-400">No shadow/proposal actions in this window.</p>
              ) : (
                <div className="space-y-2 text-xs">
                  {Object.entries(metrics.perActionBreakdown).map(([action, b]) => (
                    <div key={action} className="flex items-center justify-between gap-2 border-b border-slate-100 pb-2 last:border-0">
                      <span className="font-medium text-slate-800 truncate">{action}</span>
                      <span className="text-slate-500 shrink-0">
                        {b.matched} ok · {b.overridden} ovr · {b.pending} pend ({pct(b.agreementRate)})
                      </span>
                    </div>
                  ))}
                </div>
              )}
            </div>
          </div>

          {/* Safety Counters */}
          <div className="flex flex-wrap gap-2 text-xs">
            {[
              ["Abstentions", metrics.abstentionCount],
              ["Injection Flags", metrics.injectionFlagCount],
              ["Low KB Matches", metrics.lowKbMatchCount],
              ["Revisions", Math.round(metrics.revisionRate * metrics.totalRuns)],
              ["Escalations", metrics.evaluatorFailedEscalatedCount],
              ["Undos", metrics.undoCount],
            ].map(([label, val]) => (
              <span
                key={String(label)}
                className="inline-flex items-center gap-1.5 rounded-full border border-slate-200 bg-white px-3 py-1 font-medium text-slate-700"
              >
                <span className="text-slate-500">{label}:</span>
                <span className="font-bold text-[#1E3A8A]">{val}</span>
              </span>
            ))}
          </div>

          {/* Recent Agent Runs Audit Table */}
          <div className="rounded-xl border border-slate-200 bg-white shadow-sm overflow-hidden">
            <div className="flex flex-wrap items-center justify-between gap-2 px-5 py-3.5 border-b border-slate-100">
              <h3 className="text-xs font-bold uppercase tracking-wider text-slate-600">
                Recent Agent Runs
              </h3>
              <div className="flex items-center gap-2">
                <select
                  value={routeFilter}
                  onChange={(e) => setRouteFilter(e.target.value)}
                  className="rounded-md border border-slate-200 px-2 py-1 text-xs text-slate-700"
                >
                  <option value="">All Routes</option>
                  <option value="network_vpn_flow">network_vpn_flow</option>
                  <option value="access_identity_flow">access_identity_flow</option>
                  <option value="hardware_flow">hardware_flow</option>
                  <option value="software_app_flow">software_app_flow</option>
                  <option value="out_of_scope_abstain">out_of_scope_abstain</option>
                </select>
                <select
                  value={outcomeFilter}
                  onChange={(e) => setOutcomeFilter(e.target.value)}
                  className="rounded-md border border-slate-200 px-2 py-1 text-xs text-slate-700"
                >
                  <option value="">All Outcomes</option>
                  <option value="AutoExecuted">AutoExecuted</option>
                  <option value="Proposed">Proposed</option>
                  <option value="ShadowLogged">ShadowLogged</option>
                  <option value="ManualOnly">ManualOnly</option>
                  <option value="Abstained">Abstained</option>
                  <option value="SkippedOff">SkippedOff</option>
                </select>
              </div>
            </div>
            <div className="overflow-x-auto">
              <table className="w-full text-left text-xs">
                <thead className="bg-slate-50 text-slate-500 uppercase tracking-wider text-[10px]">
                  <tr>
                    <th className="px-4 py-2.5">Ticket</th>
                    <th className="px-4 py-2.5">Mode</th>
                    <th className="px-4 py-2.5">Route</th>
                    <th className="px-4 py-2.5">Steps</th>
                    <th className="px-4 py-2.5">Evaluator</th>
                    <th className="px-4 py-2.5">Tier</th>
                    <th className="px-4 py-2.5">Outcome</th>
                    <th className="px-4 py-2.5">Latency</th>
                    <th className="px-4 py-2.5">Time</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {runs.length === 0 ? (
                    <tr>
                      <td colSpan={9} className="px-4 py-6 text-center text-slate-400">
                        No agent runs found.
                      </td>
                    </tr>
                  ) : (
                    runs.map((r) => (
                      <tr key={r.id} className="hover:bg-slate-50">
                        <td className="px-4 py-2.5 font-mono font-semibold text-[#1E3A8A]">{r.ticketRef}</td>
                        <td className="px-4 py-2.5 text-slate-700">{r.autonomyMode}</td>
                        <td className="px-4 py-2.5 text-slate-600">{r.routeSelected ?? "—"}</td>
                        <td className="px-4 py-2.5 text-slate-700">{r.stepCount}</td>
                        <td className="px-4 py-2.5 text-slate-700">{r.evaluatorStatus ?? "—"}</td>
                        <td className="px-4 py-2.5 text-slate-700">{r.decisionTier != null ? `T${r.decisionTier}` : "—"}</td>
                        <td className="px-4 py-2.5 font-medium text-slate-800">{r.outcome}</td>
                        <td className="px-4 py-2.5 font-mono text-slate-500">
                          {r.totalLatencyMs != null ? `${Math.round(r.totalLatencyMs)}ms` : "—"}
                        </td>
                        <td className="px-4 py-2.5 text-slate-500 whitespace-nowrap">
                          {new Date(r.createdAt).toLocaleString()}
                        </td>
                      </tr>
                    ))
                  )}
                </tbody>
              </table>
            </div>
          </div>
        </>
      ) : null}
    </section>
  );
};
