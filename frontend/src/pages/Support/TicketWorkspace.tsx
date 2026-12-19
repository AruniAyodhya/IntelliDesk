import React, { useCallback, useEffect, useMemo, useState } from "react";
import { useNavigate, useParams } from "react-router-dom";
import {
  AlertCircle,
  ArrowLeft,
  Building2,
  Check,
  CheckCircle2,
  Clock,
  Copy,
  FileText,
  Loader2,
  Lock,
  MessageSquare,
  Paperclip,
  Play,
  RefreshCw,
  RotateCcw,
  Save,
  Send,
  Sparkles,
  User as UserIcon,
  XCircle,
} from "lucide-react";
import axios from "axios";
import { AutonomyActionsSection } from "../../components/Support/AutonomyActionsSection";
import { AgentTraceViewer } from "../../components/Support/AgentTraceViewer";
import apiClient from "../../api/apiClient";
import { PriorityBadge, StatusBadge } from "../../components/Common/Badges";
import { useAuth } from "../../context/AuthContext";
import type {
  CategoryOption,
  CitedArticleItem,
  SupportAgentOption,
  TicketDetail,
} from "../../types/ticket";

const NEXT_STATUS_MAP: Record<string, string> = {
  New: "Triaged",
  Triaged: "Assigned",
  Assigned: "In Progress",
  "In Progress": "Resolved",
  Resolved: "Closed",
};

function parseChecklistSteps(raw?: string | null): string[] {
  if (!raw || !raw.trim()) return [];
  // Split on newlines or inline numbered markers like " 2. "
  const normalized = raw.replace(/\s+(?=\d+\.\s)/g, "\n");
  return normalized
    .split(/\r?\n/)
    .map((line) => line.replace(/^\s*(?:[-*]|\d+[.)])\s*/, "").trim())
    .filter((line) => line.length > 0);
}

interface TimelineItem {
  id: string;
  kind: "history" | "comment";
  timestamp: string;
  actor: string;
  title: string;
  body?: string;
  isInternal?: boolean;
}

export const TicketWorkspace: React.FC = () => {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const { user } = useAuth();

  const [ticket, setTicket] = useState<TicketDetail | null>(null);
  const [categories, setCategories] = useState<CategoryOption[]>([]);
  const [supportAgents, setSupportAgents] = useState<SupportAgentOption[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [bannerMsg, setBannerMsg] = useState<string | null>(null);

  // Left panel metadata state
  const [selectedCategoryId, setSelectedCategoryId] = useState<number>(0);
  const [selectedPriority, setSelectedPriority] = useState<string>("Medium");
  const [selectedStatus, setSelectedStatus] = useState<string>("New");
  const [savingMeta, setSavingMeta] = useState(false);

  // Center panel comment state
  const [commentTab, setCommentTab] = useState<"public" | "internal">("public");
  const [commentBody, setCommentBody] = useState("");
  const [postingComment, setPostingComment] = useState(false);

  // Right panel AI advisory state
  const [editableDraft, setEditableDraft] = useState("");
  const [overrideCategoryId, setOverrideCategoryId] = useState<number | null>(null);
  const [overridePriority, setOverridePriority] = useState<string | null>(null);
  const [showOverrideControls, setShowOverrideControls] = useState(false);
  const [submittingReview, setSubmittingReview] = useState(false);
  const [runningAiAnalysis, setRunningAiAnalysis] = useState(false);
  const [sendingReply, setSendingReply] = useState(false);
  const [sentAnalysisIds, setSentAnalysisIds] = useState<number[]>([]);
  const [selectedSteps, setSelectedSteps] = useState<string[]>([]);

  // Resolve & Close modals
  const [resolveModalOpen, setResolveModalOpen] = useState(false);
  const [resolutionSummary, setResolutionSummary] = useState("");
  const [generatedResolveReply, setGeneratedResolveReply] = useState("");
  const [postResolutionAsReply, setPostResolutionAsReply] = useState(true);
  const [generatingResolution, setGeneratingResolution] = useState(false);

  const [closeModalOpen, setCloseModalOpen] = useState(false);
  const [closingMessage, setClosingMessage] = useState("");
  const [postClosingAsReply, setPostClosingAsReply] = useState(true);
  const [generatingClosing, setGeneratingClosing] = useState(false);
  const [activeCitation, setActiveCitation] = useState<CitedArticleItem | null>(null);

  const fetchWorkspaceData = useCallback(async () => {
    if (!id) return;
    setLoading(true);
    try {
      const [ticketRes, catRes, agentsRes] = await Promise.all([
        apiClient.get<TicketDetail>(`/tickets/${id}`),
        apiClient.get<CategoryOption[]>("/categories"),
        apiClient.get<SupportAgentOption[]>("/users/support-agents"),
      ]);
      const data = ticketRes.data;
      setTicket(data);
      setCategories(catRes.data);
      setSupportAgents(agentsRes.data);
      setSelectedCategoryId(data.categoryId);
      setSelectedPriority(data.priority);
      setSelectedStatus(data.status);

      if (data.latestAiAnalysis) {
        setEditableDraft(
          data.latestAiAnalysis.requesterReplyDraft || data.latestAiAnalysis.suggestedDraft || ""
        );
        setOverrideCategoryId(data.latestAiAnalysis.predictedCategoryId);
        setOverridePriority(data.latestAiAnalysis.predictedPriority);
      }
      setSelectedSteps([]);
      setError(null);
    } catch (err) {
      if (axios.isAxiosError(err)) {
        const msg = (err.response?.data as { message?: string } | undefined)?.message;
        setError(msg || "Unable to load ticket workspace.");
      } else {
        setError("Unable to load ticket workspace.");
      }
    } finally {
      setLoading(false);
    }
  }, [id]);

  useEffect(() => {
    fetchWorkspaceData();
  }, [fetchWorkspaceData]);

  const showSuccess = (msg: string) => {
    setBannerMsg(msg);
    setTimeout(() => setBannerMsg(null), 3000);
  };

  const timelineItems = useMemo<TimelineItem[]>(() => {
    if (!ticket) return [];
    const hItems: TimelineItem[] = ticket.history
      .filter((h) => h.fieldName !== "PublicReply")
      .map((h) => {
        let title: string;
        if (h.fieldName === "ResolutionSummary") {
          title = `recorded resolution summary: "${h.newValue}"`;
        } else if (h.fieldName === "ClosedAt") {
          title = "closed the ticket";
        } else if (h.oldValue) {
          title = `changed ${h.fieldName} from "${h.oldValue}" to "${h.newValue}"`;
        } else {
          title = `created ticket (${h.fieldName}: "${h.newValue}")`;
        }

        return {
          id: `h-${h.historyId}`,
          kind: "history",
          timestamp: h.changedAt,
          actor: h.changedByName,
          title,
        };
      });

    const cItems: TimelineItem[] = ticket.comments.map((c) => ({
      id: `c-${c.commentId}`,
      kind: "comment",
      timestamp: c.createdAt,
      actor: c.authorName,
      title: c.isInternal ? "added an internal note" : "posted a public reply",
      body: c.body,
      isInternal: c.isInternal,
    }));

    return [...hItems, ...cItems].sort(
      (a, b) => new Date(a.timestamp).getTime() - new Date(b.timestamp).getTime()
    );
  }, [ticket]);

  const handleSaveMetadata = async (customPayload?: Record<string, unknown>) => {
    if (!id || !ticket) return;
    setSavingMeta(true);
    setError(null);
    try {
      const payload = customPayload ?? {
        categoryId: selectedCategoryId !== ticket.categoryId ? selectedCategoryId : undefined,
        priority: selectedPriority !== ticket.priority ? selectedPriority : undefined,
        status: selectedStatus !== ticket.status ? selectedStatus : undefined,
      };
      await apiClient.patch(`/tickets/${id}`, payload);
      showSuccess("Ticket updated.");
      await fetchWorkspaceData();
    } catch (err) {
      if (axios.isAxiosError(err)) {
        const msg = (err.response?.data as { message?: string } | undefined)?.message;
        setError(msg || "Failed to update ticket.");
      }
    } finally {
      setSavingMeta(false);
    }
  };

  const handleAssignToMe = async () => {
    if (!user) return;
    await handleSaveMetadata({ assignedTo: user.userId });
  };

  const handleAssigneeChange = async (newAssigneeId: number) => {
    if (!newAssigneeId) return;
    await handleSaveMetadata({ assigneeId: newAssigneeId });
  };

  const handleStartProgress = async () => {
    await handleSaveMetadata({ status: "In Progress" });
  };

  const handleReopenTicket = async () => {
    await handleSaveMetadata({ status: "In Progress" });
  };

  const handleConfirmResolve = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!id || !resolutionSummary.trim()) return;
    setSavingMeta(true);
    setError(null);
    try {
      const summary = resolutionSummary.trim();
      await apiClient.patch(`/tickets/${id}`, {
        status: "Resolved",
        resolutionSummary: summary,
      });

      if (postResolutionAsReply) {
        await apiClient.post(`/tickets/${id}/comments`, {
          body: generatedResolveReply.trim() || summary,
          isInternal: false,
        });
      }

      setResolveModalOpen(false);
      setResolutionSummary("");
      setGeneratedResolveReply("");
      showSuccess("Ticket resolved and requester notified.");
      await fetchWorkspaceData();
    } catch (err) {
      if (axios.isAxiosError(err)) {
        const msg = (err.response?.data as { message?: string } | undefined)?.message;
        setError(msg || "Failed to resolve ticket.");
      }
    } finally {
      setSavingMeta(false);
    }
  };

  const handleGenerateResolution = async (actionType: "resolve" | "close") => {
    if (!id) return;
    if (actionType === "resolve") setGeneratingResolution(true);
    else setGeneratingClosing(true);
    setError(null);

    try {
      const { data } = await apiClient.post<{
        resolutionSummary: string;
        requesterMessage: string;
      }>(`/tickets/${id}/ai-generate-resolution`, {
        selectedSteps,
        actionType,
      });

      if (actionType === "resolve") {
        setResolutionSummary(data.resolutionSummary);
        setGeneratedResolveReply(data.requesterMessage);
      } else {
        setClosingMessage(data.requesterMessage);
      }
    } catch (err) {
      if (axios.isAxiosError(err)) {
        const msg = (err.response?.data as { message?: string } | undefined)?.message;
        setError(msg || "Unable to generate AI message. Ensure FastAPI is running.");
      }
    } finally {
      if (actionType === "resolve") setGeneratingResolution(false);
      else setGeneratingClosing(false);
    }
  };

  const handleOpenCloseModal = () => {
    setCloseModalOpen(true);
    if (!closingMessage.trim()) {
      void handleGenerateResolution("close");
    }
  };

  const handleConfirmClose = async () => {
    if (!id) return;
    setSavingMeta(true);
    setError(null);
    try {
      if (postClosingAsReply && closingMessage.trim()) {
        await apiClient.post(`/tickets/${id}/comments`, {
          body: closingMessage.trim(),
          isInternal: false,
        });
      }
      await apiClient.patch(`/tickets/${id}`, { status: "Closed" });
      setCloseModalOpen(false);
      setClosingMessage("");
      showSuccess("Ticket closed.");
      await fetchWorkspaceData();
    } catch (err) {
      if (axios.isAxiosError(err)) {
        const msg = (err.response?.data as { message?: string } | undefined)?.message;
        setError(msg || "Failed to close ticket.");
      }
    } finally {
      setSavingMeta(false);
    }
  };

  const handlePostComment = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!id || !commentBody.trim()) return;
    setPostingComment(true);
    setError(null);
    try {
      await apiClient.post(`/tickets/${id}/comments`, {
        body: commentBody.trim(),
        isInternal: commentTab === "internal",
      });
      setCommentBody("");
      showSuccess(commentTab === "internal" ? "Internal note added." : "Public reply posted.");
      await fetchWorkspaceData();
    } catch (err) {
      if (axios.isAxiosError(err)) {
        const msg = (err.response?.data as { message?: string } | undefined)?.message;
        setError(msg || "Failed to post comment.");
      }
    } finally {
      setPostingComment(false);
    }
  };

  const handleAiReview = async (reviewStatus: "Accepted" | "Edited" | "Rejected") => {
    if (!id || !ticket?.latestAiAnalysis) return;
    setSubmittingReview(true);
    setError(null);
    try {
      await apiClient.post(`/tickets/${id}/ai-review`, {
        reviewStatus,
        categoryId: reviewStatus === "Rejected" ? undefined : overrideCategoryId ?? undefined,
        priority: reviewStatus === "Rejected" ? undefined : overridePriority ?? undefined,
      });
      setShowOverrideControls(false);
      showSuccess(`AI recommendation marked as ${reviewStatus}.`);
      await fetchWorkspaceData();
    } catch (err) {
      if (axios.isAxiosError(err)) {
        const msg = (err.response?.data as { message?: string } | undefined)?.message;
        setError(msg || "Failed to submit AI review.");
      }
    } finally {
      setSubmittingReview(false);
    }
  };

  const handleRunAiAnalysis = async () => {
    if (!id) return;
    setRunningAiAnalysis(true);
    setError(null);
    try {
      await apiClient.post(`/tickets/${id}/ai-analyze`);
      showSuccess("AI analysis completed.");
      await fetchWorkspaceData();
    } catch (err) {
      if (axios.isAxiosError(err)) {
        const status = err.response?.status;
        const msg = (err.response?.data as { message?: string } | undefined)?.message;
        if (status === 404 && !msg) {
          setError("AI analyze endpoint not found (404). Please restart the .NET backend API so the latest build is active.");
        } else {
          setError(msg || "Unable to run AI analysis. Ensure the FastAPI AI service is running.");
        }
      } else {
        setError("Unable to run AI analysis.");
      }
    } finally {
      setRunningAiAnalysis(false);
    }
  };

  const handleSendReplyToRequester = async () => {
    if (!id || !editableDraft.trim() || !ticket || sendingReply) return;
    setSendingReply(true);
    setError(null);
    try {
      await apiClient.post(`/tickets/${id}/comments`, {
        body: editableDraft.trim(),
        isInternal: false,
      });

      const analysisId = ticket.latestAiAnalysis?.analysisId;
      if (analysisId) {
        setSentAnalysisIds((prev) => (prev.includes(analysisId) ? prev : [...prev, analysisId]));
      }

      const originalDraft =
        ticket.latestAiAnalysis?.requesterReplyDraft ||
        ticket.latestAiAnalysis?.suggestedDraft ||
        "";
      if (ticket.latestAiAnalysis?.reviewStatus === "Pending") {
        const wasEdited = editableDraft.trim() !== originalDraft.trim();
        await apiClient.post(`/tickets/${id}/ai-review`, {
          reviewStatus: wasEdited ? "Edited" : "Accepted",
          categoryId: overrideCategoryId ?? undefined,
          priority: overridePriority ?? undefined,
        });
      }

      showSuccess("Reply sent to requester");
      await fetchWorkspaceData();
    } catch (err) {
      if (axios.isAxiosError(err)) {
        const msg = (err.response?.data as { message?: string } | undefined)?.message;
        setError(msg || "Failed to send reply to requester.");
      }
    } finally {
      setSendingReply(false);
    }
  };

  if (loading) {
    return (
      <div className="py-16 flex items-center justify-center text-slate-500 gap-2 text-sm">
        <Loader2 className="w-5 h-5 animate-spin text-brand-primary" />
        <span>Loading ticket workspace...</span>
      </div>
    );
  }

  if (!ticket) {
    return (
      <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-6 space-y-4">
        <button
          type="button"
          onClick={() => navigate("/tickets")}
          className="inline-flex items-center gap-1.5 text-sm font-medium text-slate-600 hover:text-brand-navy"
        >
          <ArrowLeft className="w-4 h-4" />
          <span>Back to Queue</span>
        </button>
        <div className="rounded-xl border border-red-200 bg-red-50 p-6 text-sm text-red-700">
          {error || "Ticket not found."}
        </div>
      </div>
    );
  }

  const isClosed = ticket.status === "Closed";
  const nextLifecycleStatus = NEXT_STATUS_MAP[ticket.status];
  const ai = ticket.latestAiAnalysis;
  const aiPct = ai ? Math.round(ai.confidence * 100) : 0;
  const aiBandLabel =
    aiPct >= 80 ? "HIGH CONFIDENCE" : aiPct >= 60 ? "MEDIUM CONFIDENCE" : "LOW CONFIDENCE";

  const analystSteps = parseChecklistSteps(ai?.analystTroubleshootingSteps);
  const toggleStep = (step: string) => {
    setSelectedSteps((prev) =>
      prev.includes(step) ? prev.filter((s) => s !== step) : [...prev, step]
    );
  };

  const draftText = (ai?.requesterReplyDraft || ai?.suggestedDraft || "").trim();
  const isDraftSent = Boolean(
    ai &&
    (sentAnalysisIds.includes(ai.analysisId) ||
      ai.reviewStatus === "Accepted" ||
      ai.reviewStatus === "Edited" ||
      (draftText && ticket.comments.some((c) => !c.isInternal && c.body.trim() === draftText)))
  );

  return (
    <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-6 space-y-6">
      {/* Top Bar */}
      <div className="flex flex-wrap items-center justify-between gap-3">
        <button
          type="button"
          onClick={() => navigate("/tickets")}
          className="inline-flex items-center gap-1.5 text-sm font-medium text-slate-600 hover:text-brand-navy"
        >
          <ArrowLeft className="w-4 h-4" />
          <span>Back to Ticket Queue</span>
        </button>

        <div className="flex flex-wrap items-center gap-2">
          {!isClosed && !ticket.assignedTo && (
            <button
              type="button"
              onClick={handleAssignToMe}
              disabled={savingMeta}
              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 hover:bg-slate-50"
            >
              Assign to Me
            </button>
          )}

          {!isClosed && (
            <select
              aria-label="Assign technician"
              value={ticket.assignedTo ?? ""}
              disabled={savingMeta}
              onChange={(e) => handleAssigneeChange(Number(e.target.value))}
              className="rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-xs font-medium text-slate-700 focus:border-brand-primary focus:outline-none"
            >
              <option value="" disabled>
                Assign technician...
              </option>
              {supportAgents.map((agent) => (
                <option key={agent.userId} value={agent.userId}>
                  {agent.fullName}
                </option>
              ))}
            </select>
          )}

          {(ticket.status === "New" ||
            ticket.status === "Triaged" ||
            ticket.status === "Assigned") && (
              <button
                type="button"
                onClick={handleStartProgress}
                disabled={savingMeta}
                className="inline-flex items-center gap-1.5 rounded-lg bg-brand-primary px-3.5 py-1.5 text-xs font-semibold text-white hover:bg-brand-hover disabled:opacity-60"
              >
                <Play className="w-3.5 h-3.5" />
                <span>Start Progress</span>
              </button>
            )}

          {(ticket.status === "Assigned" || ticket.status === "In Progress") && (
            <button
              type="button"
              onClick={() => setResolveModalOpen(true)}
              disabled={savingMeta}
              className="inline-flex items-center gap-1.5 rounded-lg bg-emerald-600 px-3.5 py-1.5 text-xs font-semibold text-white hover:bg-emerald-700 disabled:opacity-60"
            >
              <CheckCircle2 className="w-3.5 h-3.5" />
              <span>Resolve Ticket</span>
            </button>
          )}

          {ticket.status === "Resolved" && (
            <>
              <button
                type="button"
                onClick={handleReopenTicket}
                disabled={savingMeta}
                className="inline-flex items-center gap-1.5 rounded-lg border border-amber-300 bg-amber-50 px-3 py-1.5 text-xs font-semibold text-amber-800 hover:bg-amber-100 disabled:opacity-60"
              >
                <RotateCcw className="w-3.5 h-3.5" />
                <span>Reopen</span>
              </button>
              <button
                type="button"
                onClick={handleOpenCloseModal}
                disabled={savingMeta}
                className="inline-flex items-center gap-1.5 rounded-lg bg-slate-700 px-3.5 py-1.5 text-xs font-semibold text-white hover:bg-slate-800 disabled:opacity-60"
              >
                <Lock className="w-3.5 h-3.5" />
                <span>Close Ticket</span>
              </button>
            </>
          )}

          {isClosed && (
            <div className="flex items-center gap-2">
              <span className="inline-flex items-center gap-1.5 rounded-lg border border-slate-300 bg-slate-100 px-3 py-1.5 text-xs font-semibold text-slate-600">
                <Lock className="w-3.5 h-3.5" />
                <span>Closed</span>
              </span>
              <button
                type="button"
                onClick={handleReopenTicket}
                disabled={savingMeta}
                className="inline-flex items-center gap-1.5 rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 hover:bg-slate-50 disabled:opacity-60"
              >
                <RotateCcw className="w-3.5 h-3.5" />
                <span>Reopen</span>
              </button>
            </div>
          )}
        </div>
      </div>

      {error && (
        <div className="flex items-start gap-2 rounded-lg border border-red-200 bg-red-50 p-3 text-sm text-red-700">
          <AlertCircle className="w-4 h-4 mt-0.5 shrink-0" />
          <span>{error}</span>
        </div>
      )}

      {bannerMsg && (
        <div className="flex items-start gap-2 rounded-lg border border-emerald-200 bg-emerald-50 p-3 text-sm text-emerald-700">
          <CheckCircle2 className="w-4 h-4 mt-0.5 shrink-0" />
          <span>{bannerMsg}</span>
        </div>
      )}

      {/* 3-Column Workspace */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-6 items-start">
        {/* LEFT PANEL: Requester, Metadata, Attachments */}
        <aside className="lg:col-span-3 space-y-5">
          {/* Requester Card */}
          <div className="bg-surface border border-slate-200 rounded-xl p-5 shadow-sm">
            <h2 className="text-xs font-semibold uppercase tracking-wider text-slate-500 mb-3">
              Requester
            </h2>
            <div className="flex items-center gap-3">
              <div className="flex h-10 w-10 items-center justify-center rounded-full bg-brand-navy text-xs font-bold text-white shrink-0">
                <UserIcon className="w-4 h-4" />
              </div>
              <div className="min-w-0">
                <p className="text-sm font-semibold text-slate-900 truncate">
                  {ticket.requesterName}
                </p>
                <p className="text-xs text-slate-500">Impact: {ticket.impact}</p>
              </div>
            </div>
            <div className="mt-3 pt-3 border-t border-slate-100 space-y-1 text-xs text-slate-500">
              <p>Created: {new Date(ticket.createdAt).toLocaleString()}</p>
              <p>Updated: {new Date(ticket.updatedAt).toLocaleString()}</p>
              {ticket.resolvedAt && (
                <p>Resolved: {new Date(ticket.resolvedAt).toLocaleString()}</p>
              )}
            </div>
          </div>

          {/* Triage & Metadata Controls */}
          <div className="bg-surface border border-slate-200 rounded-xl p-5 shadow-sm space-y-3.5">
            <h2 className="text-xs font-semibold uppercase tracking-wider text-slate-500">
              Ticket Properties
            </h2>

            <div>
              <label className="block text-xs font-medium text-slate-600 mb-1">Status</label>
              <select
                value={selectedStatus}
                disabled={isClosed}
                onChange={(e) => setSelectedStatus(e.target.value)}
                className="w-full rounded-lg border border-slate-300 bg-white px-2.5 py-2 text-xs text-slate-900 disabled:bg-slate-100"
              >
                <option value={ticket.status}>{ticket.status}</option>
                {nextLifecycleStatus && (
                  <option value={nextLifecycleStatus}>{nextLifecycleStatus}</option>
                )}
              </select>
            </div>

            <div>
              <label className="block text-xs font-medium text-slate-600 mb-1">Category</label>
              <select
                value={selectedCategoryId}
                disabled={isClosed}
                onChange={(e) => setSelectedCategoryId(Number(e.target.value))}
                className="w-full rounded-lg border border-slate-300 bg-white px-2.5 py-2 text-xs text-slate-900 disabled:bg-slate-100"
              >
                {categories.map((c) => (
                  <option key={c.categoryId} value={c.categoryId}>
                    {c.name}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label className="block text-xs font-medium text-slate-600 mb-1">Priority</label>
              <select
                value={selectedPriority}
                disabled={isClosed}
                onChange={(e) => setSelectedPriority(e.target.value)}
                className="w-full rounded-lg border border-slate-300 bg-white px-2.5 py-2 text-xs text-slate-900 disabled:bg-slate-100"
              >
                {["Low", "Medium", "High", "Critical"].map((p) => (
                  <option key={p} value={p}>
                    {p}
                  </option>
                ))}
              </select>
            </div>

            <div className="text-xs text-slate-600">
              <span className="font-medium">Assignee:</span>{" "}
              {ticket.assigneeName || <span className="text-slate-400 italic">Unassigned</span>}
            </div>

            {!isClosed && (
              <button
                type="button"
                onClick={() => handleSaveMetadata()}
                disabled={savingMeta}
                className="w-full inline-flex items-center justify-center gap-1.5 rounded-lg bg-brand-primary px-3 py-2 text-xs font-semibold text-white hover:bg-brand-hover disabled:opacity-60"
              >
                {savingMeta ? <Loader2 className="w-3.5 h-3.5 animate-spin" /> : <Save className="w-3.5 h-3.5" />}
                <span>Save Updates</span>
              </button>
            )}
          </div>

          {/* Attachments */}
          <div className="bg-surface border border-slate-200 rounded-xl p-5 shadow-sm">
            <h2 className="text-xs font-semibold uppercase tracking-wider text-slate-500 mb-2.5">
              Attachments ({ticket.attachments.length})
            </h2>
            {ticket.attachments.length === 0 ? (
              <p className="text-xs text-slate-400">No files attached.</p>
            ) : (
              <ul className="space-y-2">
                {ticket.attachments.map((att) => (
                  <li
                    key={att.attachmentId}
                    className="flex items-center justify-between gap-2 rounded-lg border border-slate-200 bg-slate-50 px-2.5 py-2 text-xs"
                  >
                    <div className="flex items-center gap-2 min-w-0">
                      <Paperclip className="w-3.5 h-3.5 text-brand-primary shrink-0" />
                      <span className="truncate font-medium text-slate-700">{att.fileName}</span>
                    </div>
                    <span className="text-[11px] text-slate-400 shrink-0">
                      {(att.sizeBytes / 1024).toFixed(0)}KB
                    </span>
                  </li>
                ))}
              </ul>
            )}
          </div>
        </aside>

        {/* CENTER PANEL: Description, Timeline & Comment Editor */}
        <section className="lg:col-span-5 space-y-4">
          <div className="bg-surface border border-slate-200 rounded-xl p-5 shadow-sm">
            <div className="flex flex-wrap items-center gap-2 mb-2.5">
              <span className="font-mono text-xs font-bold text-brand-navy bg-slate-100 px-2 py-0.5 rounded">
                {ticket.ticketRef}
              </span>
              <StatusBadge status={ticket.status} />
              <PriorityBadge priority={ticket.priority} />
            </div>
            <h1 className="text-lg font-bold text-brand-navy">{ticket.title}</h1>
            <p className="mt-3 text-sm text-slate-700 whitespace-pre-line leading-relaxed">
              {ticket.description}
            </p>
          </div>

          {/* Activity Timeline */}
          <div className="bg-surface border border-slate-200 rounded-xl p-5 shadow-sm">
            <h2 className="text-sm font-semibold text-brand-navy mb-4">Activity Timeline</h2>
            <ol className="relative border-l border-slate-200 ml-2.5 space-y-4">
              {timelineItems.map((ev) => (
                <li key={ev.id} className="ml-5">
                  <span
                    className={`absolute -left-2.5 flex h-5 w-5 items-center justify-center rounded-full ring-4 ring-white ${ev.isInternal
                        ? "bg-amber-100 text-amber-700"
                        : ev.kind === "comment"
                          ? "bg-blue-100 text-brand-primary"
                          : "bg-slate-100 text-slate-500"
                      }`}
                  >
                    {ev.isInternal ? (
                      <Lock className="w-2.5 h-2.5" />
                    ) : ev.kind === "comment" ? (
                      <MessageSquare className="w-2.5 h-2.5" />
                    ) : (
                      <Clock className="w-2.5 h-2.5" />
                    )}
                  </span>
                  <div className="flex flex-wrap items-baseline justify-between gap-1 text-xs">
                    <p className="text-slate-700">
                      <span className="font-semibold text-brand-navy">{ev.actor}</span> {ev.title}
                    </p>
                    <time className="text-[11px] text-slate-400">
                      {new Date(ev.timestamp).toLocaleString()}
                    </time>
                  </div>
                  {ev.body && (
                    <div
                      className={`mt-1.5 rounded-lg border p-3 text-xs whitespace-pre-line ${ev.isInternal
                          ? "border-amber-200 bg-amber-50/70 text-amber-950"
                          : "border-slate-200 bg-slate-50 text-slate-700"
                        }`}
                    >
                      {ev.isInternal && (
                        <span className="inline-block mb-1 text-[10px] font-bold uppercase tracking-wider text-amber-700">
                          Internal Note
                        </span>
                      )}
                      <p>{ev.body}</p>
                    </div>
                  )}
                </li>
              ))}
            </ol>

            {/* Tabbed Comment Editor */}
            {!isClosed && (
              <form onSubmit={handlePostComment} className="mt-5 pt-4 border-t border-slate-100">
                <div className="flex items-center gap-2 mb-2.5">
                  <button
                    type="button"
                    onClick={() => setCommentTab("public")}
                    className={`px-3 py-1.5 rounded-lg text-xs font-semibold transition-colors ${commentTab === "public"
                        ? "bg-blue-50 text-brand-primary border border-blue-200"
                        : "text-slate-600 hover:bg-slate-50 border border-transparent"
                      }`}
                  >
                    Public Reply
                  </button>
                  <button
                    type="button"
                    onClick={() => setCommentTab("internal")}
                    className={`inline-flex items-center gap-1 px-3 py-1.5 rounded-lg text-xs font-semibold transition-colors ${commentTab === "internal"
                        ? "bg-amber-50 text-amber-800 border border-amber-200"
                        : "text-slate-600 hover:bg-slate-50 border border-transparent"
                      }`}
                  >
                    <Lock className="w-3 h-3" />
                    <span>Internal Note</span>
                  </button>
                </div>

                <textarea
                  rows={4}
                  value={commentBody}
                  onChange={(e) => setCommentBody(e.target.value)}
                  placeholder={
                    commentTab === "internal"
                      ? "Add an internal troubleshooting note (hidden from employee)..."
                      : "Write a public reply to the requester..."
                  }
                  className={`block w-full rounded-lg border px-3 py-2 text-sm text-slate-900 placeholder:text-slate-400 focus:outline-none focus:ring-2 ${commentTab === "internal"
                      ? "border-amber-300 bg-amber-50/30 focus:border-amber-500 focus:ring-amber-500/20"
                      : "border-slate-300 bg-white focus:border-brand-primary focus:ring-brand-primary/20"
                    }`}
                />

                <div className="mt-3 flex items-center justify-end gap-2">
                  <button
                    type="submit"
                    disabled={postingComment || !commentBody.trim()}
                    className={`inline-flex items-center gap-1.5 rounded-lg px-4 py-2 text-xs font-semibold text-white shadow-sm disabled:opacity-60 ${commentTab === "internal"
                        ? "bg-amber-600 hover:bg-amber-700"
                        : "bg-brand-primary hover:bg-brand-hover"
                      }`}
                  >
                    {postingComment ? (
                      <Loader2 className="w-3.5 h-3.5 animate-spin" />
                    ) : (
                      <Send className="w-3.5 h-3.5" />
                    )}
                    <span>
                      {commentTab === "internal" ? "Post Internal Note" : "Post Public Reply"}
                    </span>
                  </button>
                </div>
              </form>
            )}
          </div>
        </section>

        {/* RIGHT PANEL: AI ADVISORY PANEL */}
        <aside className="lg:col-span-4">
          <div className="rounded-xl border border-ai-border/50 bg-ai-bg p-5 shadow-sm space-y-4">
            <div className="flex items-center justify-between gap-2">
              <div className="flex items-center gap-2">
                <Sparkles className="w-4 h-4 text-ai-primary" />
                <h2 className="text-xs font-bold uppercase tracking-wider text-ai-primary">
                  AI Advisory Panel
                </h2>
              </div>
              <button
                type="button"
                onClick={fetchWorkspaceData}
                title="Refresh AI analysis"
                className="text-ai-primary hover:text-indigo-800 p-1 rounded"
              >
                <RefreshCw className="w-3.5 h-3.5" />
              </button>
            </div>

            {ticket && (
              <>
                <AutonomyActionsSection
                  ticketId={ticket.ticketId}
                  refreshSignal={ticket.latestAiAnalysis?.analysisId ?? 0}
                  onActionApplied={fetchWorkspaceData}
                />
                <AgentTraceViewer
                  ticketId={ticket.ticketId}
                  refreshSignal={ticket.latestAiAnalysis?.analysisId ?? 0}
                />
              </>
            )}

            {!ai ? (
              <div className="rounded-lg border border-ai-border/30 bg-white/80 p-4 space-y-3">
                <p className="text-xs text-slate-600">
                  AI analysis is pending or unavailable for this ticket. Analysts can triage manually or trigger AI analysis now.
                </p>
                {!isClosed && (
                  <button
                    type="button"
                    disabled={runningAiAnalysis}
                    onClick={handleRunAiAnalysis}
                    className="w-full inline-flex items-center justify-center gap-2 rounded-lg bg-ai-primary px-3 py-2 text-xs font-semibold text-white shadow-sm hover:bg-indigo-600 disabled:opacity-60 transition-colors"
                  >
                    {runningAiAnalysis ? (
                      <>
                        <Loader2 className="w-3.5 h-3.5 animate-spin" />
                        <span>Analyzing Ticket...</span>
                      </>
                    ) : (
                      <>
                        <Sparkles className="w-3.5 h-3.5" />
                        <span>Run AI Analysis</span>
                      </>
                    )}
                  </button>
                )}
              </div>
            ) : (
              <>
                {/* Low KB Match / Abstention Warning Banner */}
                {(ai.lowKbMatch ||
                  ai.abstentionTriggered ||
                  (ai.maxSimilarity !== null &&
                    ai.maxSimilarity !== undefined &&
                    ai.maxSimilarity < 0.4)) && (
                  <div className="flex items-start gap-2 rounded-lg border border-amber-300 bg-amber-50 p-3 text-xs text-amber-900">
                    <AlertCircle className="w-4 h-4 mt-0.5 shrink-0 text-amber-600" />
                    <div>
                      <p className="font-semibold">Low KB Match — Verify Manually</p>
                      <p className="mt-0.5 text-[11px] text-amber-800">
                        {ai.abstentionTriggered
                          ? "No sufficiently grounded KB article matched this ticket. Manual triage is required."
                          : "Confidence is capped due to weak KB similarity. Review carefully before acting."}
                      </p>
                    </div>
                  </div>
                )}

                {/* Confidence Badge */}
                <div className="inline-flex items-center gap-2 rounded-full border border-ai-border/40 bg-white px-3 py-1 text-xs font-bold text-ai-primary shadow-sm">
                  <span className="h-2 w-2 rounded-full bg-ai-primary" />
                  <span>
                    {aiPct}% {aiBandLabel} ({ai.modelVersion})
                  </span>
                </div>

                {/* Review Status Indicator */}
                {ai.reviewStatus !== "Pending" && (
                  <div className="text-xs font-medium text-indigo-900 bg-white/70 border border-indigo-200 rounded-lg px-3 py-1.5">
                    Review status: <strong>{ai.reviewStatus}</strong>
                  </div>
                )}

                {/* Suggested Category & Priority */}
                <div className="space-y-2.5 bg-white rounded-lg border border-indigo-100 p-3.5">
                  <div className="flex items-center justify-between gap-2">
                    <div>
                      <p className="text-[11px] font-medium text-slate-500">Suggested Category</p>
                      <p className="text-xs font-semibold text-slate-900">
                        {ai.predictedCategoryName || "N/A"}
                      </p>
                    </div>
                    {ai.predictedCategoryId && (
                      <button
                        type="button"
                        onClick={() => {
                          setOverrideCategoryId(ai.predictedCategoryId);
                          setSelectedCategoryId(ai.predictedCategoryId!);
                          showSuccess("Suggested category selected.");
                        }}
                        className="inline-flex items-center gap-1 rounded-md border border-indigo-200 bg-ai-bg px-2 py-1 text-[11px] font-semibold text-ai-primary hover:bg-indigo-100"
                      >
                        <Check className="w-3 h-3" />
                        <span>Accept</span>
                      </button>
                    )}
                  </div>

                  <div className="border-t border-slate-100 pt-2.5 flex items-center justify-between gap-2">
                    <div>
                      <p className="text-[11px] font-medium text-slate-500">Suggested Priority</p>
                      <p className="text-xs font-semibold text-slate-900">
                        {ai.predictedPriority || "N/A"}
                      </p>
                    </div>
                    {ai.predictedPriority && (
                      <button
                        type="button"
                        onClick={() => {
                          setOverridePriority(ai.predictedPriority);
                          setSelectedPriority(ai.predictedPriority!);
                          showSuccess("Suggested priority selected.");
                        }}
                        className="inline-flex items-center gap-1 rounded-md border border-indigo-200 bg-ai-bg px-2 py-1 text-[11px] font-semibold text-ai-primary hover:bg-indigo-100"
                      >
                        <Check className="w-3 h-3" />
                        <span>Accept</span>
                      </button>
                    )}
                  </div>

                  <div className="border-t border-slate-100 pt-2.5 flex items-center gap-2">
                    <Building2 className="w-3.5 h-3.5 text-ai-primary shrink-0" />
                    <div>
                      <p className="text-[11px] font-medium text-slate-500">Recommended Department</p>
                      <p className="text-xs font-semibold text-slate-900">
                        {ai.recommendedDepartmentName || "IT Service Desk"}
                      </p>
                    </div>
                  </div>
                </div>

                {/* Optional Override Controls */}
                {showOverrideControls && (
                  <div className="bg-white rounded-lg border border-indigo-200 p-3 space-y-2.5">
                    <p className="text-[11px] font-semibold uppercase tracking-wider text-ai-primary">
                      Edit / Override Values
                    </p>
                    <select
                      value={overrideCategoryId ?? ""}
                      onChange={(e) => setOverrideCategoryId(Number(e.target.value))}
                      className="w-full rounded-md border border-slate-300 px-2.5 py-1.5 text-xs"
                    >
                      {categories.map((c) => (
                        <option key={c.categoryId} value={c.categoryId}>
                          {c.name}
                        </option>
                      ))}
                    </select>
                    <select
                      value={overridePriority ?? "Medium"}
                      onChange={(e) => setOverridePriority(e.target.value)}
                      className="w-full rounded-md border border-slate-300 px-2.5 py-1.5 text-xs"
                    >
                      {["Low", "Medium", "High", "Critical"].map((p) => (
                        <option key={p} value={p}>
                          {p}
                        </option>
                      ))}
                    </select>
                    <button
                      type="button"
                      disabled={submittingReview}
                      onClick={() => handleAiReview("Edited")}
                      className="w-full rounded-md bg-ai-primary px-3 py-1.5 text-xs font-semibold text-white hover:bg-indigo-600"
                    >
                      Save Edited Review
                    </button>
                  </div>
                )}

                {/* Cited Knowledge Sources */}
                <div className="bg-white rounded-lg border border-indigo-100 p-3.5 space-y-2.5">
                  <p className="text-[11px] font-semibold uppercase tracking-wider text-slate-500">
                    Cited Knowledge Sources
                  </p>
                  {ai.citedArticles && ai.citedArticles.length > 0 && (
                    <div className="flex flex-wrap gap-1.5">
                      {ai.citedArticles.map((cit) => (
                        <button
                          key={`${cit.kbId}-${cit.section}`}
                          type="button"
                          onClick={() => setActiveCitation(cit)}
                          className="inline-flex items-center gap-1 rounded-md border border-indigo-200 bg-ai-bg px-2 py-1 text-[11px] font-semibold text-ai-primary hover:bg-indigo-100 transition-colors"
                        >
                          <FileText className="w-3 h-3" />
                          <span>{cit.kbId}</span>
                        </button>
                      ))}
                    </div>
                  )}
                  {ai.sources.length === 0 ? (
                    <p className="text-xs text-slate-400">No KB sources cited.</p>
                  ) : (
                    <ul className="space-y-1.5">
                      {ai.sources.map((src) => {
                        const matchedCit = ai.citedArticles?.find((c) => c.articleId === src.articleId);
                        return (
                          <li
                            key={src.articleId}
                            className="flex items-center justify-between gap-2 text-xs text-slate-700"
                          >
                            <button
                              type="button"
                              onClick={() =>
                                setActiveCitation(
                                  matchedCit ?? {
                                    kbId: `KB-${String(src.articleId).padStart(3, "0")}`,
                                    articleId: src.articleId,
                                    title: src.articleTitle,
                                    section: "full_body",
                                    excerpt: "Open Knowledge Base for full article details.",
                                  }
                                )
                              }
                              className="flex items-center gap-1.5 min-w-0 text-left hover:text-ai-primary transition-colors"
                            >
                              <FileText className="w-3.5 h-3.5 text-ai-primary shrink-0" />
                              <span className="truncate">{src.articleTitle}</span>
                            </button>
                            <span className="shrink-0 font-mono text-[11px] font-semibold text-ai-primary">
                              {Math.round(src.similarityScore * 100)}%
                            </span>
                          </li>
                        );
                      })}
                    </ul>
                  )}
                </div>

                {/* 1. Analyst Troubleshooting Guide (Internal Only) */}
                <div className="bg-amber-50/70 rounded-lg border border-amber-200 p-3.5 space-y-2.5">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <span className="inline-flex items-center gap-1.5 text-[11px] font-bold uppercase tracking-wider text-amber-800">
                      <Lock className="w-3 h-3" />
                      <span>1. Analyst Troubleshooting Guide (Internal Only)</span>
                    </span>
                    {analystSteps.length > 0 && (
                      <span className="rounded-full bg-amber-100 px-2 py-0.5 text-[10px] font-semibold text-amber-800">
                        {selectedSteps.filter((s) => analystSteps.includes(s)).length} of {analystSteps.length} steps selected
                      </span>
                    )}
                  </div>

                  {analystSteps.length === 0 ? (
                    <p className="text-xs text-amber-950">
                      No internal troubleshooting steps available for this analysis.
                    </p>
                  ) : (
                    <ul className="space-y-2">
                      {analystSteps.map((step, idx) => {
                        const checked = selectedSteps.includes(step);
                        return (
                          <li key={idx}>
                            <label className="flex items-start gap-2 cursor-pointer rounded-md p-1.5 hover:bg-amber-100/50 transition-colors">
                              <input
                                type="checkbox"
                                checked={checked}
                                onChange={() => toggleStep(step)}
                                className="mt-0.5 rounded border-amber-400 text-ai-primary focus:ring-ai-primary"
                              />
                              <span
                                className={`text-xs leading-relaxed ${
                                  checked ? "text-amber-900/70 line-through" : "text-amber-950"
                                }`}
                              >
                                <strong className="mr-1">{idx + 1}.</strong>
                                {step}
                              </span>
                            </label>
                          </li>
                        );
                      })}
                    </ul>
                  )}
                </div>

                {/* 2. Requester Email Draft */}
                <div className="bg-white rounded-lg border border-indigo-200 p-3.5 space-y-2.5">
                  <div className="flex items-center justify-between gap-2">
                    <label className="block text-[11px] font-bold uppercase tracking-wider text-ai-primary">
                      2. Requester Email Draft
                    </label>
                    {isDraftSent && (
                      <span className="inline-flex items-center gap-1 rounded-full border border-emerald-200 bg-emerald-50 px-2.5 py-0.5 text-[11px] font-semibold text-emerald-700">
                        <Check className="w-3 h-3" />
                        <span>Reply sent to requester</span>
                      </span>
                    )}
                  </div>
                  <textarea
                    rows={5}
                    value={editableDraft}
                    onChange={(e) => setEditableDraft(e.target.value)}
                    readOnly={isClosed || isDraftSent}
                    disabled={isClosed || isDraftSent}
                    className="w-full rounded-lg border border-indigo-200 bg-white p-2.5 text-xs text-slate-800 leading-relaxed focus:border-ai-primary focus:outline-none focus:ring-2 focus:ring-ai-primary/20 disabled:bg-slate-50 disabled:text-slate-600"
                  />
                  {!isClosed && !isDraftSent && (
                    <div className="flex flex-wrap items-center gap-2">
                      <button
                        type="button"
                        disabled={sendingReply || !editableDraft.trim()}
                        onClick={handleSendReplyToRequester}
                        className="flex-1 inline-flex items-center justify-center gap-1.5 rounded-lg bg-brand-primary px-3 py-2 text-xs font-semibold text-white shadow-sm hover:bg-brand-hover disabled:opacity-60 transition-colors"
                      >
                        {sendingReply ? (
                          <Loader2 className="w-3.5 h-3.5 animate-spin" />
                        ) : (
                          <Send className="w-3.5 h-3.5" />
                        )}
                        <span>{sendingReply ? "Sending..." : "Send Reply to Requester"}</span>
                      </button>
                      <button
                        type="button"
                        disabled={sendingReply}
                        onClick={() => {
                          setCommentTab("public");
                          setCommentBody(editableDraft);
                          showSuccess("Draft copied to Public Reply box.");
                        }}
                        className="inline-flex items-center gap-1 rounded-lg border border-indigo-200 bg-ai-bg px-3 py-2 text-xs font-semibold text-ai-primary hover:bg-indigo-100 disabled:opacity-60 transition-colors"
                      >
                        <Copy className="w-3 h-3" />
                        <span>Copy to Reply Box</span>
                      </button>
                    </div>
                  )}
                </div>

                {/* Action Bar */}
                {!isClosed && (
                  <div className="space-y-2 pt-1">
                    <button
                      type="button"
                      disabled={submittingReview}
                      onClick={() => handleAiReview("Accepted")}
                      className="w-full inline-flex items-center justify-center gap-1.5 rounded-lg bg-ai-primary px-3 py-2 text-xs font-semibold text-white shadow-sm hover:bg-indigo-600 disabled:opacity-60"
                    >
                      {submittingReview ? (
                        <Loader2 className="w-3.5 h-3.5 animate-spin" />
                      ) : (
                        <CheckCircle2 className="w-3.5 h-3.5" />
                      )}
                      <span>Accept AI Recommendation</span>
                    </button>

                    <div className="grid grid-cols-2 gap-2">
                      <button
                        type="button"
                        disabled={submittingReview}
                        onClick={() => setShowOverrideControls((prev) => !prev)}
                        className="rounded-lg border border-indigo-200 bg-white px-3 py-1.5 text-xs font-semibold text-ai-primary hover:bg-indigo-50"
                      >
                        Edit / Override
                      </button>
                      <button
                        type="button"
                        disabled={submittingReview}
                        onClick={() => handleAiReview("Rejected")}
                        className="inline-flex items-center justify-center gap-1 rounded-lg border border-red-200 bg-white px-3 py-1.5 text-xs font-semibold text-red-600 hover:bg-red-50"
                      >
                        <XCircle className="w-3.5 h-3.5" />
                        <span>Reject</span>
                      </button>
                    </div>
                  </div>
                )}
              </>
            )}
          </div>
        </aside>
      </div>

      {/* Resolve Ticket Modal */}
      {resolveModalOpen && (
        <div className="fixed inset-0 z-50 bg-slate-900/40 flex items-center justify-center p-4">
          <div className="bg-surface border border-slate-200 rounded-xl shadow-xl max-w-md w-full p-6">
            <h2 className="text-lg font-bold text-brand-navy">Resolve Ticket {ticket.ticketRef}</h2>
            <p className="mt-1 text-xs text-slate-600">
              Provide a clear resolution summary. This will be recorded in ticket history and notify the requester.
            </p>
            <form onSubmit={handleConfirmResolve} className="mt-4 space-y-4">
              <div>
                <div className="flex items-center justify-between gap-2 mb-1.5">
                  <label className="block text-xs font-semibold text-slate-700">
                    Resolution Summary <span className="text-red-500">*</span>
                  </label>
                  <button
                    type="button"
                    disabled={generatingResolution}
                    onClick={() => handleGenerateResolution("resolve")}
                    className="inline-flex items-center gap-1.5 rounded-md border border-ai-border/40 bg-ai-bg px-2.5 py-1 text-[11px] font-semibold text-ai-primary hover:bg-indigo-100 disabled:opacity-60 transition-colors"
                  >
                    {generatingResolution ? (
                      <Loader2 className="w-3 h-3 animate-spin" />
                    ) : (
                      <Sparkles className="w-3 h-3" />
                    )}
                    <span>{generatingResolution ? "Generating..." : "Generate with AI"}</span>
                  </button>
                </div>
                <textarea
                  rows={4}
                  required
                  value={resolutionSummary}
                  onChange={(e) => setResolutionSummary(e.target.value)}
                  placeholder="Describe the root cause and steps taken to resolve the issue..."
                  className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm text-slate-900 focus:border-brand-primary focus:outline-none focus:ring-2 focus:ring-brand-primary/20"
                />
              </div>

              <label className="flex items-center gap-2 text-xs text-slate-700 cursor-pointer">
                <input
                  type="checkbox"
                  checked={postResolutionAsReply}
                  onChange={(e) => setPostResolutionAsReply(e.target.checked)}
                  className="rounded border-slate-300 text-brand-primary focus:ring-brand-primary"
                />
                <span>Also post resolution summary as a public reply to the requester</span>
              </label>

              <div className="flex justify-end gap-2 pt-2">
                <button
                  type="button"
                  onClick={() => setResolveModalOpen(false)}
                  disabled={savingMeta}
                  className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50"
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  disabled={savingMeta || !resolutionSummary.trim()}
                  className="inline-flex items-center gap-1.5 rounded-lg bg-emerald-600 px-4 py-2 text-sm font-semibold text-white hover:bg-emerald-700 disabled:opacity-60"
                >
                  {savingMeta ? <Loader2 className="w-4 h-4 animate-spin" /> : <CheckCircle2 className="w-4 h-4" />}
                  <span>Confirm Resolve</span>
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Smart Close Ticket Modal */}
      {closeModalOpen && (
        <div className="fixed inset-0 z-50 bg-slate-900/40 flex items-center justify-center p-4">
          <div className="bg-surface border border-slate-200 rounded-xl shadow-xl max-w-md w-full p-6">
            <h2 className="text-lg font-bold text-brand-navy">Close Ticket {ticket.ticketRef}</h2>
            <p className="mt-1 text-xs text-slate-600">
              Closing marks this ticket as completed and read-only. You can send a final closing message to the requester.
            </p>

            <div className="mt-4 space-y-4">
              <div>
                <div className="flex items-center justify-between gap-2 mb-1.5">
                  <label className="block text-xs font-semibold text-slate-700">
                    Closing Message
                  </label>
                  <button
                    type="button"
                    disabled={generatingClosing}
                    onClick={() => handleGenerateResolution("close")}
                    className="inline-flex items-center gap-1.5 rounded-md border border-ai-border/40 bg-ai-bg px-2.5 py-1 text-[11px] font-semibold text-ai-primary hover:bg-indigo-100 disabled:opacity-60 transition-colors"
                  >
                    {generatingClosing ? (
                      <Loader2 className="w-3 h-3 animate-spin" />
                    ) : (
                      <Sparkles className="w-3 h-3" />
                    )}
                    <span>{generatingClosing ? "Generating..." : "Generate Closing Message"}</span>
                  </button>
                </div>
                <textarea
                  rows={4}
                  value={closingMessage}
                  onChange={(e) => setClosingMessage(e.target.value)}
                  placeholder="Write or generate a polite closing message for the requester..."
                  className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm text-slate-900 focus:border-brand-primary focus:outline-none focus:ring-2 focus:ring-brand-primary/20"
                />
              </div>

              <label className="flex items-center gap-2 text-xs text-slate-700 cursor-pointer">
                <input
                  type="checkbox"
                  checked={postClosingAsReply}
                  onChange={(e) => setPostClosingAsReply(e.target.checked)}
                  className="rounded border-slate-300 text-brand-primary focus:ring-brand-primary"
                />
                <span>Post closing message as a public reply to the requester</span>
              </label>

              <div className="flex justify-end gap-2 pt-2">
                <button
                  type="button"
                  onClick={() => setCloseModalOpen(false)}
                  disabled={savingMeta}
                  className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50"
                >
                  Cancel
                </button>
                <button
                  type="button"
                  onClick={handleConfirmClose}
                  disabled={savingMeta}
                  className="inline-flex items-center gap-1.5 rounded-lg bg-slate-700 px-4 py-2 text-sm font-semibold text-white hover:bg-slate-800 disabled:opacity-60"
                >
                  {savingMeta ? <Loader2 className="w-4 h-4 animate-spin" /> : <Lock className="w-4 h-4" />}
                  <span>Confirm Close</span>
                </button>
              </div>
            </div>
          </div>
        </div>
      )}

      {/* Cited KB Article Excerpt Modal */}
      {activeCitation && (
        <div
          onClick={() => setActiveCitation(null)}
          className="fixed inset-0 z-50 bg-slate-900/40 flex items-center justify-center p-4"
        >
          <div
            onClick={(e) => e.stopPropagation()}
            className="bg-surface border border-slate-200 rounded-xl shadow-xl max-w-lg w-full p-6 space-y-3"
          >
            <div className="flex items-center justify-between gap-2">
              <span className="inline-flex items-center gap-1.5 rounded-full border border-indigo-200 bg-ai-bg px-2.5 py-0.5 text-xs font-semibold text-ai-primary">
                <FileText className="w-3.5 h-3.5" />
                <span>{activeCitation.kbId}</span>
              </span>
              <span className="text-xs text-slate-500">Section: {activeCitation.section}</span>
            </div>
            <h3 className="text-base font-bold text-brand-navy">{activeCitation.title}</h3>
            <div className="rounded-lg border border-slate-200 bg-slate-50 p-3.5 text-xs text-slate-700 whitespace-pre-line leading-relaxed max-h-64 overflow-y-auto">
              {activeCitation.excerpt}
            </div>
            <div className="flex justify-end pt-1">
              <button
                type="button"
                onClick={() => setActiveCitation(null)}
                className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-xs font-semibold text-slate-700 hover:bg-slate-50"
              >
                Close
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
};
