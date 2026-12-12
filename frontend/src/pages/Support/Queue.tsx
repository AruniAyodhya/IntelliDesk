import React, { useEffect, useMemo, useState } from "react";
import { Link } from "react-router-dom";
import {
  ArrowRight,
  Loader2,
  Search,
  Sparkles,
} from "lucide-react";
import apiClient from "../../api/apiClient";
import { PriorityBadge, StatusBadge } from "../../components/Common/Badges";
import type { PagedResult, TicketSummary } from "../../types/ticket";

const STATUS_TABS = [
  "All",
  "New",
  "Triaged",
  "Assigned",
  "In Progress",
  "Resolved",
  "Closed",
] as const;

interface QueueTicket extends TicketSummary {
  latestAiConfidence?: number | null;
}

const getConfidencePill = (confidence?: number | null) => {
  if (confidence === undefined || confidence === null) {
    return (
      <span className="inline-flex items-center gap-1 rounded-full border border-slate-200 bg-slate-50 px-2.5 py-0.5 text-xs font-medium text-slate-500">
        Pending
      </span>
    );
  }
  const pct = Math.round(confidence * 100);
  if (confidence >= 0.8) {
    return (
      <span className="inline-flex items-center gap-1 rounded-full border border-ai-border/40 bg-ai-bg px-2.5 py-0.5 text-xs font-semibold text-ai-primary">
        <Sparkles className="w-3 h-3" />
        {pct}% High
      </span>
    );
  }
  if (confidence >= 0.6) {
    return (
      <span className="inline-flex items-center gap-1 rounded-full border border-amber-200 bg-amber-50 px-2.5 py-0.5 text-xs font-semibold text-amber-700">
        {pct}% Med
      </span>
    );
  }
  return (
    <span className="inline-flex items-center gap-1 rounded-full border border-slate-200 bg-slate-100 px-2.5 py-0.5 text-xs font-medium text-slate-600">
      {pct}% Low
    </span>
  );
};

export const SupportQueue: React.FC = () => {
  const [activeStatus, setActiveStatus] = useState<string>("All");
  const [searchQuery, setSearchQuery] = useState("");
  const [tickets, setTickets] = useState<QueueTicket[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    setLoading(true);

    apiClient
      .get<PagedResult<QueueTicket>>("/tickets", {
        params: {
          status: activeStatus === "All" ? undefined : activeStatus,
          page: 1,
          pageSize: 50,
        },
      })
      .then((res) => {
        if (active) {
          setTickets(res.data.items);
          setTotalCount(res.data.totalCount);
          setError(null);
        }
      })
      .catch(() => {
        if (active) setError("Unable to load ticket queue.");
      })
      .finally(() => {
        if (active) setLoading(false);
      });

    return () => {
      active = false;
    };
  }, [activeStatus]);

  const filteredTickets = useMemo(() => {
    const q = searchQuery.trim().toLowerCase();
    if (!q) return tickets;
    return tickets.filter(
      (t) =>
        t.ticketRef.toLowerCase().includes(q) ||
        t.title.toLowerCase().includes(q) ||
        t.requesterName.toLowerCase().includes(q) ||
        t.categoryName.toLowerCase().includes(q)
    );
  }, [tickets, searchQuery]);

  return (
    <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-6 space-y-6">
      {/* Page Header & Search */}
      <div className="flex flex-col md:flex-row md:items-center md:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-[#1E3A8A]">IT Support Ticket Queue</h1>
          <p className="mt-1 text-sm text-slate-500">
            Triage incoming requests, review AI recommendations, and manage assignments ({totalCount} total).
          </p>
        </div>

        <div className="relative w-full md:w-80">
          <Search className="w-4 h-4 text-slate-400 absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none" />
          <input
            type="text"
            value={searchQuery}
            onChange={(e) => setSearchQuery(e.target.value)}
            placeholder="Search ref, title, requester..."
            className="w-full h-10 rounded-lg border border-slate-300 bg-white pl-9 pr-3 text-sm text-slate-900 placeholder:text-slate-400 focus:border-brand-primary focus:outline-none focus:ring-2 focus:ring-brand-primary/20"
          />
        </div>
      </div>

      {/* Status Filter Tabs */}
      <div className="flex items-center gap-1.5 overflow-x-auto pb-1">
        {STATUS_TABS.map((status) => {
          const isActive = activeStatus === status;
          return (
            <button
              key={status}
              type="button"
              onClick={() => setActiveStatus(status)}
              className={`px-3.5 py-1.5 rounded-lg text-sm font-medium whitespace-nowrap transition-colors border ${
                isActive
                  ? "bg-brand-primary text-white border-brand-primary shadow-sm"
                  : "bg-surface text-slate-600 border-slate-200 hover:bg-slate-50 hover:text-brand-navy"
              }`}
            >
              {status}
            </button>
          );
        })}
      </div>

      {/* Tickets Table */}
      <div className="bg-surface border border-slate-200 rounded-xl shadow-sm overflow-hidden">
        {loading ? (
          <div className="p-12 flex items-center justify-center text-slate-500 gap-2 text-sm">
            <Loader2 className="w-5 h-5 animate-spin text-brand-primary" />
            <span>Loading ticket queue...</span>
          </div>
        ) : error ? (
          <div className="p-6 text-sm text-red-600">{error}</div>
        ) : filteredTickets.length === 0 ? (
          <div className="p-12 text-center text-sm text-slate-500">
            No tickets match the current filter.
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-200 text-sm">
              <thead className="bg-slate-50 text-xs font-semibold uppercase tracking-wider text-slate-500">
                <tr>
                  <th className="px-5 py-3.5 text-left">Ticket Ref</th>
                  <th className="px-5 py-3.5 text-left">Title</th>
                  <th className="px-5 py-3.5 text-left">Requester</th>
                  <th className="px-5 py-3.5 text-left">Category</th>
                  <th className="px-5 py-3.5 text-left">Priority</th>
                  <th className="px-5 py-3.5 text-left">AI Confidence</th>
                  <th className="px-5 py-3.5 text-left">Assignee</th>
                  <th className="px-5 py-3.5 text-left">Status</th>
                  <th className="px-5 py-3.5 text-right">Action</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100 bg-white">
                {filteredTickets.map((t) => (
                  <tr key={t.ticketId} className="hover:bg-slate-50/80 transition-colors">
                    <td className="px-5 py-3.5 align-middle font-mono text-xs font-semibold text-brand-navy whitespace-nowrap">
                      {t.ticketRef}
                    </td>
                    <td className="px-5 py-3.5 align-middle font-medium text-slate-800 max-w-[220px] truncate">
                      {t.title}
                    </td>
                    <td className="px-5 py-3.5 align-middle text-xs text-slate-600 whitespace-nowrap">
                      {t.requesterName}
                    </td>
                    <td className="px-5 py-3.5 align-middle text-xs text-slate-600 whitespace-nowrap">
                      {t.categoryName}
                    </td>
                    <td className="px-5 py-3.5 align-middle whitespace-nowrap">
                      <PriorityBadge priority={t.priority} />
                    </td>
                    <td className="px-5 py-3.5 align-middle whitespace-nowrap">
                      {getConfidencePill(t.latestAiConfidence)}
                    </td>
                    <td className="px-5 py-3.5 align-middle text-xs text-slate-600 whitespace-nowrap">
                      {t.assigneeName || <span className="text-slate-400 italic">Unassigned</span>}
                    </td>
                    <td className="px-5 py-3.5 align-middle whitespace-nowrap">
                      <StatusBadge status={t.status} />
                    </td>
                    <td className="px-5 py-3.5 align-middle text-right whitespace-nowrap">
                      <Link
                        to={`/tickets/${t.ticketId}`}
                        className="inline-flex items-center gap-1 rounded-md border border-slate-200 bg-white px-2.5 py-1 text-xs font-semibold text-brand-primary hover:border-brand-primary/40 hover:bg-blue-50/50 transition-colors"
                      >
                        <span>Open</span>
                        <ArrowRight className="w-3.5 h-3.5" />
                      </Link>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </div>
  );
};
