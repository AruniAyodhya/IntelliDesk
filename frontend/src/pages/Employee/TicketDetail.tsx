import React, { useCallback, useEffect, useMemo, useState } from "react";
import { useNavigate, useParams } from "react-router-dom";
import {
  AlertCircle,
  ArrowLeft,
  Calendar,
  CheckCircle2,
  Clock,
  Loader2,
  MessageSquare,
  Paperclip,
  RotateCcw,
  Send,
  User as UserIcon,
} from "lucide-react";
import axios from "axios";
import apiClient from "../../api/apiClient";
import { PriorityBadge, StatusBadge } from "../../components/Common/Badges";
import type { TicketDetail } from "../../types/ticket";

function addBusinessDays(startIso: string, businessDays: number): Date {
  const date = new Date(startIso);
  let added = 0;
  while (added < businessDays) {
    date.setUTCDate(date.getUTCDate() + 1);
    const day = date.getUTCDay();
    if (day !== 0 && day !== 6) {
      added++;
    }
  }
  return date;
}

interface TimelineEvent {
  id: string;
  kind: "history" | "comment";
  timestamp: string;
  actor: string;
  title: string;
  body?: string;
}

export const EmployeeTicketDetail: React.FC = () => {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();

  const [ticket, setTicket] = useState<TicketDetail | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const [commentBody, setCommentBody] = useState("");
  const [submittingComment, setSubmittingComment] = useState(false);
  const [reopening, setReopening] = useState(false);
  const [actionMsg, setActionMsg] = useState<string | null>(null);

  const fetchTicket = useCallback(async () => {
    if (!id) return;
    setLoading(true);
    try {
      const { data } = await apiClient.get<TicketDetail>(`/tickets/${id}`);
      setTicket(data);
      setError(null);
    } catch (err) {
      if (axios.isAxiosError(err)) {
        const msg = (err.response?.data as { message?: string } | undefined)?.message;
        setError(msg || "Unable to load ticket details.");
      } else {
        setError("Unable to load ticket details.");
      }
    } finally {
      setLoading(false);
    }
  }, [id]);

  useEffect(() => {
    fetchTicket();
  }, [fetchTicket]);

  const canReopen = useMemo(() => {
    if (!ticket || ticket.status !== "Resolved" || !ticket.resolvedAt) return false;
    const deadline = addBusinessDays(ticket.resolvedAt, 3);
    return new Date() <= deadline;
  }, [ticket]);

  const timelineEvents = useMemo<TimelineEvent[]>(() => {
    if (!ticket) return [];

    const historyItems: TimelineEvent[] = ticket.history
      .filter((h) => h.fieldName !== "PublicReply")
      .map((h) => {
        let title: string;
        if (h.fieldName === "ResolutionSummary") {
          title = `Recorded resolution summary: "${h.newValue}"`;
        } else if (h.fieldName === "ClosedAt") {
          title = "Closed the ticket";
        } else if (h.oldValue) {
          title = `Updated ${h.fieldName} from "${h.oldValue}" to "${h.newValue}"`;
        } else {
          title = `Ticket created with ${h.fieldName} "${h.newValue}"`;
        }

        return {
          id: `h-${h.historyId}`,
          kind: "history",
          timestamp: h.changedAt,
          actor: h.changedByName,
          title,
        };
      });

    const commentItems: TimelineEvent[] = ticket.comments.map((c) => ({
      id: `c-${c.commentId}`,
      kind: "comment",
      timestamp: c.createdAt,
      actor: c.authorName,
      title: "Added a comment",
      body: c.body,
    }));

    return [...historyItems, ...commentItems].sort(
      (a, b) => new Date(a.timestamp).getTime() - new Date(b.timestamp).getTime()
    );
  }, [ticket]);

  const handleAddComment = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!id || !commentBody.trim()) return;

    setSubmittingComment(true);
    setError(null);
    try {
      await apiClient.post(`/tickets/${id}/comments`, {
        body: commentBody.trim(),
        isInternal: false,
      });
      setCommentBody("");
      setActionMsg("Comment posted.");
      setTimeout(() => setActionMsg(null), 2500);
      await fetchTicket();
    } catch (err) {
      if (axios.isAxiosError(err)) {
        const msg = (err.response?.data as { message?: string } | undefined)?.message;
        setError(msg || "Failed to post comment.");
      }
    } finally {
      setSubmittingComment(false);
    }
  };

  const handleReopen = async () => {
    if (!id) return;
    setReopening(true);
    setError(null);
    try {
      await apiClient.patch(`/tickets/${id}`, { status: "In Progress" });
      setActionMsg("Ticket reopened and moved to In Progress.");
      setTimeout(() => setActionMsg(null), 3000);
      await fetchTicket();
    } catch (err) {
      if (axios.isAxiosError(err)) {
        const msg = (err.response?.data as { message?: string } | undefined)?.message;
        setError(msg || "Unable to reopen ticket.");
      }
    } finally {
      setReopening(false);
    }
  };

  if (loading) {
    return (
      <div className="py-16 flex items-center justify-center text-slate-500 gap-2 text-sm">
        <Loader2 className="w-5 h-5 animate-spin text-brand-primary" />
        <span>Loading ticket details...</span>
      </div>
    );
  }

  if (error && !ticket) {
    return (
      <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-6 space-y-4">
        <button
          type="button"
          onClick={() => navigate("/tickets")}
          className="inline-flex items-center gap-1.5 text-sm font-medium text-slate-600 hover:text-brand-navy"
        >
          <ArrowLeft className="w-4 h-4" />
          <span>Back to Dashboard</span>
        </button>
        <div className="rounded-xl border border-red-200 bg-red-50 p-6 text-sm text-red-700">
          {error}
        </div>
      </div>
    );
  }

  if (!ticket) return null;

  return (
    <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-6 space-y-6">
      <div className="flex items-center justify-between gap-4">
        <button
          type="button"
          onClick={() => navigate("/tickets")}
          className="inline-flex items-center gap-1.5 text-sm font-medium text-slate-600 hover:text-brand-navy"
        >
          <ArrowLeft className="w-4 h-4" />
          <span>Back to Dashboard</span>
        </button>

        {canReopen && (
          <button
            type="button"
            onClick={handleReopen}
            disabled={reopening}
            className="inline-flex items-center gap-2 rounded-lg border border-amber-300 bg-amber-50 px-4 py-2 text-sm font-semibold text-amber-800 hover:bg-amber-100 disabled:opacity-60 transition-colors"
          >
            {reopening ? (
              <Loader2 className="w-4 h-4 animate-spin" />
            ) : (
              <RotateCcw className="w-4 h-4" />
            )}
            <span>Reopen Ticket</span>
          </button>
        )}
      </div>

      {error && (
        <div className="flex items-start gap-2.5 rounded-lg border border-red-200 bg-red-50 p-3.5 text-sm text-red-700">
          <AlertCircle className="w-4 h-4 mt-0.5 shrink-0" />
          <span>{error}</span>
        </div>
      )}

      {actionMsg && (
        <div className="flex items-start gap-2.5 rounded-lg border border-emerald-200 bg-emerald-50 p-3.5 text-sm text-emerald-700">
          <CheckCircle2 className="w-4 h-4 mt-0.5 shrink-0" />
          <span>{actionMsg}</span>
        </div>
      )}

      {/* Ticket Header & Metadata */}
      <section className="bg-surface border border-slate-200 rounded-xl shadow-sm p-6">
        <div className="flex flex-wrap items-center gap-2.5 mb-3">
          <span className="font-mono text-xs font-bold text-brand-navy bg-slate-100 px-2.5 py-1 rounded-md">
            {ticket.ticketRef}
          </span>
          <StatusBadge status={ticket.status} />
          <PriorityBadge priority={ticket.priority} />
          <span className="text-xs font-medium text-slate-500 bg-slate-50 border border-slate-200 px-2.5 py-0.5 rounded-full">
            Impact: {ticket.impact}
          </span>
        </div>

        <h1 className="text-xl font-bold text-brand-navy">{ticket.title}</h1>

        <div className="mt-4 grid grid-cols-1 sm:grid-cols-3 gap-3 text-xs text-slate-600 border-t border-b border-slate-100 py-3">
          <div className="flex items-center gap-2">
            <Calendar className="w-4 h-4 text-slate-400" />
            <span>
              Created: <strong>{new Date(ticket.createdAt).toLocaleString()}</strong>
            </span>
          </div>
          <div className="flex items-center gap-2">
            <Clock className="w-4 h-4 text-slate-400" />
            <span>
              Category: <strong>{ticket.categoryName}</strong>
            </span>
          </div>
          <div className="flex items-center gap-2">
            <UserIcon className="w-4 h-4 text-slate-400" />
            <span>
              Assigned to: <strong>{ticket.assigneeName || "Unassigned"}</strong>
            </span>
          </div>
        </div>

        <div className="mt-4">
          <h2 className="text-xs font-semibold uppercase tracking-wider text-slate-500 mb-2">
            Description
          </h2>
          <p className="text-sm text-slate-800 whitespace-pre-line leading-relaxed">
            {ticket.description}
          </p>
        </div>

        {/* Attachments Preview */}
        {ticket.attachments.length > 0 && (
          <div className="mt-6 pt-4 border-t border-slate-100">
            <h2 className="text-xs font-semibold uppercase tracking-wider text-slate-500 mb-2.5">
              Attachments ({ticket.attachments.length})
            </h2>
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
              {ticket.attachments.map((att) => (
                <div
                  key={att.attachmentId}
                  className="flex items-center justify-between rounded-lg border border-slate-200 bg-slate-50/60 px-3.5 py-2.5 text-sm"
                >
                  <div className="flex items-center gap-2 min-w-0">
                    <Paperclip className="w-4 h-4 text-brand-primary shrink-0" />
                    <div className="min-w-0">
                      <p className="truncate font-medium text-slate-800 text-xs">{att.fileName}</p>
                      <p className="text-[11px] text-slate-500">
                        {(att.sizeBytes / 1024).toFixed(1)} KB · {att.mimeType}
                      </p>
                    </div>
                  </div>
                </div>
              ))}
            </div>
          </div>
        )}
      </section>

      {/* Read-only Timeline */}
      <section className="bg-surface border border-slate-200 rounded-xl shadow-sm p-6">
        <h2 className="text-base font-semibold text-brand-navy mb-4">
          Activity & Communication Timeline
        </h2>

        {timelineEvents.length === 0 ? (
          <p className="text-sm text-slate-500">No activity recorded yet.</p>
        ) : (
          <ol className="relative border-l border-slate-200 ml-3 space-y-5">
            {timelineEvents.map((ev) => (
              <li key={ev.id} className="ml-6">
                <span
                  className={`absolute -left-2.5 flex h-5 w-5 items-center justify-center rounded-full ring-4 ring-white ${
                    ev.kind === "comment"
                      ? "bg-blue-100 text-brand-primary"
                      : "bg-slate-100 text-slate-600"
                  }`}
                >
                  {ev.kind === "comment" ? (
                    <MessageSquare className="w-3 h-3" />
                  ) : (
                    <Clock className="w-3 h-3" />
                  )}
                </span>

                <div className="flex flex-wrap items-baseline justify-between gap-2">
                  <p className="text-sm font-medium text-slate-800">
                    <span className="font-semibold text-brand-navy">{ev.actor}</span>{" "}
                    <span className="text-slate-600">{ev.title}</span>
                  </p>
                  <time className="text-xs text-slate-400">
                    {new Date(ev.timestamp).toLocaleString()}
                  </time>
                </div>

                {ev.body && (
                  <div className="mt-2 rounded-lg border border-slate-200 bg-slate-50 p-3 text-sm text-slate-700 whitespace-pre-line">
                    {ev.body}
                  </div>
                )}
              </li>
            ))}
          </ol>
        )}

        {/* Add Public Comment */}
        {ticket.status !== "Closed" && (
          <form onSubmit={handleAddComment} className="mt-6 pt-5 border-t border-slate-100">
            <label htmlFor="public-comment" className="block text-sm font-medium text-slate-700 mb-2">
              Add a Reply
            </label>
            <textarea
              id="public-comment"
              rows={3}
              value={commentBody}
              onChange={(e) => setCommentBody(e.target.value)}
              placeholder="Write an update or reply to IT Support..."
              className="block w-full rounded-lg border border-slate-300 bg-white px-3.5 py-2.5 text-sm text-slate-900 placeholder:text-slate-400 focus:border-brand-primary focus:outline-none focus:ring-2 focus:ring-brand-primary/20"
            />
            <div className="mt-3 flex justify-end">
              <button
                type="submit"
                disabled={submittingComment || !commentBody.trim()}
                className="inline-flex items-center gap-2 rounded-lg bg-brand-primary px-4 py-2 text-sm font-semibold text-white shadow-sm hover:bg-brand-hover disabled:opacity-60 transition-colors"
              >
                {submittingComment ? (
                  <Loader2 className="w-4 h-4 animate-spin" />
                ) : (
                  <Send className="w-4 h-4" />
                )}
                <span>Post Comment</span>
              </button>
            </div>
          </form>
        )}
      </section>
    </div>
  );
};
