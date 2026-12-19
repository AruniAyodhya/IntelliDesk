import React, { useCallback, useEffect, useState } from "react";
import axios from "axios";
import {
  AlertTriangle,
  Check,
  Eye,
  Loader2,
  RotateCcw,
  ShieldAlert,
  X,
} from "lucide-react";
import {
  approveAgentProposal,
  getTicketAgentActions,
  rejectAgentProposal,
  undoAgentProposal,
} from "../../api/autonomyApi";
import type {
  AgentActionProposal,
  TicketAgentActionsResponse,
} from "../../types/autonomy";

interface Props {
  ticketId: number;
  refreshSignal?: number;
  onActionApplied: () => void;
}

const ACTION_LABELS: Record<string, string> = {
  auto_set_category_priority: "Set Category & Priority",
  auto_assign_analyst: "Assign Analyst",
  auto_link_duplicate: "Link Duplicate (Internal Note)",
  auto_post_ack_reply: "Post KB Acknowledgment Reply",
  escalate_manual_review: "Manual Review Required",
};

function parsePayload(json: string): Record<string, unknown> {
  try {
    return JSON.parse(json) as Record<string, unknown>;
  } catch {
    return {};
  }
}

export const AutonomyActionsSection: React.FC<Props> = ({
  ticketId,
  refreshSignal = 0,
  onActionApplied,
}) => {
  const [data, setData] = useState<TicketAgentActionsResponse | null>(null);
  const [loading, setLoading] = useState(false);
  const [busyId, setBusyId] = useState<number | null>(null);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);
  const [editedMessages, setEditedMessages] = useState<Record<number, string>>({});

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const res = await getTicketAgentActions(ticketId);
      setData(res);
      setErrorMsg(null);
      const drafts: Record<number, string> = {};
      for (const p of res.proposals) {
        if (p.actionType === "auto_post_ack_reply" || p.actionType === "auto_link_duplicate") {
          const parsed = parsePayload(p.payloadJson);
          if (typeof parsed.message === "string") {
            drafts[p.id] = parsed.message;
          }
        }
      }
      setEditedMessages((prev) => ({ ...drafts, ...prev }));
    } catch {
      // Silently ignore if endpoint unavailable
    } finally {
      setLoading(false);
    }
  }, [ticketId]);

  useEffect(() => {
    load();
  }, [load, refreshSignal]);

  const handleApprove = async (p: AgentActionProposal) => {
    setBusyId(p.id);
    setErrorMsg(null);
    try {
      const msg =
        p.actionType === "auto_post_ack_reply" || p.actionType === "auto_link_duplicate"
          ? editedMessages[p.id]
          : undefined;
      await approveAgentProposal(ticketId, p.id, msg);
      await load();
      onActionApplied();
    } catch (err) {
      const message = axios.isAxiosError(err) ? err.response?.data?.message : null;
      setErrorMsg(message || "Failed to approve proposal.");
    } finally {
      setBusyId(null);
    }
  };

  const handleReject = async (p: AgentActionProposal) => {
    setBusyId(p.id);
    setErrorMsg(null);
    try {
      await rejectAgentProposal(ticketId, p.id);
      await load();
    } catch (err) {
      const message = axios.isAxiosError(err) ? err.response?.data?.message : null;
      setErrorMsg(message || "Failed to reject proposal.");
    } finally {
      setBusyId(null);
    }
  };

  const handleUndo = async (p: AgentActionProposal) => {
    setBusyId(p.id);
    setErrorMsg(null);
    try {
      await undoAgentProposal(ticketId, p.id);
      await load();
      onActionApplied();
    } catch (err) {
      const message = axios.isAxiosError(err) ? err.response?.data?.message : null;
      setErrorMsg(message || "Undo failed.");
    } finally {
      setBusyId(null);
    }
  };

  if (!data && loading) {
    return (
      <div className="rounded-lg border border-slate-200 bg-white p-3 flex items-center gap-2 text-xs text-slate-500">
        <Loader2 className="w-3.5 h-3.5 animate-spin" />
        <span>Loading autonomy policy status...</span>
      </div>
    );
  }

  if (!data) return null;

  const modeLabel =
    data.currentMode === "Off"
      ? "Autonomy Off"
      : data.currentMode === "Shadow"
      ? "Shadow Mode"
      : data.currentMode === "Assisted"
      ? "Assisted"
      : "Auto-Triage";

  const tierBadge =
    data.ticketHighestTier >= 2
      ? { text: "Tier 2 • Manual Review", cls: "bg-rose-100 text-rose-800" }
      : data.ticketHighestTier === 1
      ? { text: "Tier 1 • Approval Required", cls: "bg-amber-100 text-amber-800" }
      : { text: "Tier 0 • Auto-Executed", cls: "bg-emerald-100 text-emerald-800" };

  const tier2Items = data.proposals.filter((p) => p.tier === 2);
  const pendingItems = data.proposals.filter((p) => p.status === "Proposed");
  const shadowItems = data.proposals.filter((p) => p.status === "ShadowLogged" && p.tier < 2);
  const historyItems = data.proposals.filter(
    (p) => p.status === "AutoExecuted" || p.status === "Approved" || p.status === "Undone" || p.status === "Rejected"
  );

  return (
    <div className="rounded-lg border border-slate-200 bg-white p-3.5 space-y-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <span className="inline-flex items-center rounded-full bg-slate-100 px-2.5 py-0.5 text-[11px] font-semibold text-slate-700">
          {modeLabel}
        </span>
        {data.proposals.length > 0 && (
          <span className={`inline-flex items-center rounded-full px-2.5 py-0.5 text-[11px] font-semibold ${tierBadge.cls}`}>
            {tierBadge.text}
          </span>
        )}
      </div>

      {errorMsg && (
        <div className="flex items-start gap-2 rounded-lg border border-rose-200 bg-rose-50 p-2.5 text-xs text-rose-700">
          <AlertTriangle className="w-3.5 h-3.5 mt-0.5 shrink-0" />
          <span>{errorMsg}</span>
        </div>
      )}

      {tier2Items.map((p) => (
        <div
          key={p.id}
          className="rounded-lg border border-amber-300 bg-amber-50 p-3 text-xs text-amber-900 flex items-start gap-2"
        >
          <ShieldAlert className="w-4 h-4 text-amber-700 shrink-0 mt-0.5" />
          <div>
            <p className="font-semibold">Manual Review Required (Tier 2)</p>
            <p className="mt-0.5 leading-snug">{p.reason}</p>
          </div>
        </div>
      ))}

      {pendingItems.map((p) => {
        const parsed = parsePayload(p.payloadJson);
        const isEditableMsg =
          p.actionType === "auto_post_ack_reply" || p.actionType === "auto_link_duplicate";
        return (
          <div key={p.id} className="rounded-lg border border-slate-200 bg-slate-50/70 p-3 space-y-2">
            <div className="flex items-center justify-between gap-2">
              <span className="text-xs font-bold text-[#1E3A8A]">
                {ACTION_LABELS[p.actionType] ?? p.actionType}
              </span>
              <span className="text-[10px] font-semibold text-slate-500">
                Tier {p.tier}
              </span>
            </div>
            <p className="text-[11px] text-slate-600 leading-snug">{p.reason}</p>
            {p.actionType === "auto_set_category_priority" && (
              <p className="text-[11px] font-medium text-slate-700">
                Category: {String(parsed.categoryName ?? "")} · Priority: {String(parsed.priority ?? "")}
              </p>
            )}
            {p.actionType === "auto_assign_analyst" && (
              <p className="text-[11px] font-medium text-slate-700">
                Assignee: {String(parsed.assigneeName ?? "")}
              </p>
            )}
            {isEditableMsg && (
              <textarea
                rows={3}
                value={editedMessages[p.id] ?? ""}
                onChange={(e) =>
                  setEditedMessages((prev) => ({ ...prev, [p.id]: e.target.value }))
                }
                className="w-full rounded-md border border-slate-300 bg-white p-2 text-xs text-slate-700 focus:border-[#2563EB] focus:outline-none"
              />
            )}
            <div className="flex items-center gap-2 pt-1">
              <button
                type="button"
                disabled={busyId === p.id}
                onClick={() => handleApprove(p)}
                className="inline-flex items-center gap-1 rounded-md bg-[#1E3A8A] hover:bg-[#172E6E] px-2.5 py-1.5 text-[11px] font-semibold text-white disabled:opacity-50"
              >
                {busyId === p.id ? <Loader2 className="w-3 h-3 animate-spin" /> : <Check className="w-3 h-3" />}
                <span>Approve & Execute</span>
              </button>
              <button
                type="button"
                disabled={busyId === p.id}
                onClick={() => handleReject(p)}
                className="inline-flex items-center gap-1 rounded-md border border-slate-300 bg-white hover:bg-slate-100 px-2.5 py-1.5 text-[11px] font-medium text-slate-700 disabled:opacity-50"
              >
                <X className="w-3 h-3" />
                <span>Reject</span>
              </button>
            </div>
          </div>
        );
      })}

      {shadowItems.map((p) => (
        <div
          key={p.id}
          className="rounded-lg border border-dashed border-slate-300 bg-slate-50/50 p-3 space-y-1"
        >
          <div className="flex items-center gap-1.5 text-[11px] font-semibold text-slate-600">
            <Eye className="w-3.5 h-3.5" />
            <span>Shadow Mode Preview — No Ticket Modified</span>
          </div>
          <p className="text-[11px] font-medium text-slate-800">
            Would execute: {ACTION_LABELS[p.actionType] ?? p.actionType}
          </p>
          <p className="text-[11px] text-slate-500 leading-snug">{p.reason}</p>
        </div>
      ))}

      {historyItems.length > 0 && (
        <div className="space-y-2 pt-1 border-t border-slate-100">
          {historyItems.map((p) => (
            <div key={p.id} className="flex items-start justify-between gap-2 text-[11px]">
              <div className="min-w-0">
                <p className="font-semibold text-slate-800 truncate">
                  {ACTION_LABELS[p.actionType] ?? p.actionType} ·{" "}
                  <span className="font-normal text-slate-500">{p.status}</span>
                </p>
                <p className="text-slate-500 truncate">
                  {p.actorLabel ?? "IntelliDesk-Agent"} ·{" "}
                  {new Date(p.decidedAt ?? p.createdAt).toLocaleString()}
                </p>
              </div>
              {p.canUndo && (
                <button
                  type="button"
                  disabled={busyId === p.id}
                  onClick={() => handleUndo(p)}
                  className="shrink-0 inline-flex items-center gap-1 rounded border border-slate-300 bg-white px-2 py-1 text-[10px] font-semibold text-slate-700 hover:bg-slate-50 disabled:opacity-50"
                >
                  <RotateCcw className="w-3 h-3" />
                  <span>Undo</span>
                </button>
              )}
            </div>
          ))}
        </div>
      )}
    </div>
  );
};
