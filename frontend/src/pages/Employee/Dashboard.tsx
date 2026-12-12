import React, { useEffect, useMemo, useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import {
  ArrowRight,
  CheckCircle2,
  Clock,
  FileEdit,
  Loader2,
  Plus,
  Ticket as TicketIcon,
} from "lucide-react";
import apiClient from "../../api/apiClient";
import { PriorityBadge, StatusBadge } from "../../components/Common/Badges";
import { useAuth } from "../../context/AuthContext";
import type { PagedResult, TicketSummary } from "../../types/ticket";

const DRAFT_STORAGE_KEY = "intellidesk_ticket_draft";

export const EmployeeDashboard: React.FC = () => {
  const { user } = useAuth();
  const navigate = useNavigate();

  const [tickets, setTickets] = useState<TicketSummary[]>([]);
  const [loadingTickets, setLoadingTickets] = useState(true);
  const [ticketError, setTicketError] = useState<string | null>(null);

  const hasLocalDraft = useMemo(() => {
    try {
      const raw = localStorage.getItem(DRAFT_STORAGE_KEY);
      if (!raw) return false;
      const parsed = JSON.parse(raw) as { title?: string; description?: string };
      return Boolean(parsed.title?.trim() || parsed.description?.trim());
    } catch {
      return false;
    }
  }, []);

  useEffect(() => {
    let active = true;
    setLoadingTickets(true);
    apiClient
      .get<PagedResult<TicketSummary>>("/tickets", {
        params: { page: 1, pageSize: 20 },
      })
      .then((res) => {
        if (active) {
          setTickets(res.data.items);
          setTicketError(null);
        }
      })
      .catch(() => {
        if (active) setTicketError("Unable to load your tickets right now.");
      })
      .finally(() => {
        if (active) setLoadingTickets(false);
      });

    return () => {
      active = false;
    };
  }, []);

  const activeCount = tickets.filter(
    (t) => !["Resolved", "Closed"].includes(t.status)
  ).length;
  const resolvedCount = tickets.filter((t) =>
    ["Resolved", "Closed"].includes(t.status)
  ).length;
  const draftCount = hasLocalDraft ? 1 : 0;

  return (
    <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-6 space-y-6">
      {/* Page Header */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-[#1E3A8A]">
            Welcome back, {user?.fullName || "Employee"}
          </h1>
          <p className="mt-1 text-sm text-slate-500">
            Track your IT support requests, view updates, or submit a new ticket.
          </p>
        </div>

        <button
          type="button"
          onClick={() => navigate("/tickets/new")}
          className="inline-flex items-center justify-center gap-2 rounded-lg bg-brand-primary px-4 py-2.5 text-sm font-semibold text-white shadow-sm hover:bg-brand-hover transition-colors shrink-0"
        >
          <Plus className="w-4 h-4" />
          <span>Submit New Ticket</span>
        </button>
      </div>

      {/* Quick Stats Cards */}
      <section className="grid grid-cols-1 sm:grid-cols-3 gap-4">
        <div className="bg-surface border border-slate-200 rounded-xl p-5 shadow-sm flex items-center justify-between">
          <div>
            <p className="text-xs font-medium uppercase tracking-wider text-slate-500">
              Active Tickets
            </p>
            <p className="mt-1 text-2xl font-bold text-brand-navy">{activeCount}</p>
            <p className="mt-0.5 text-xs text-slate-500">Open or in progress</p>
          </div>
          <div className="flex h-11 w-11 items-center justify-center rounded-lg bg-blue-50 text-brand-primary">
            <Clock className="w-5 h-5" />
          </div>
        </div>

        <div className="bg-surface border border-slate-200 rounded-xl p-5 shadow-sm flex items-center justify-between">
          <div>
            <p className="text-xs font-medium uppercase tracking-wider text-slate-500">
              Resolved
            </p>
            <p className="mt-1 text-2xl font-bold text-emerald-700">{resolvedCount}</p>
            <p className="mt-0.5 text-xs text-slate-500">Completed requests</p>
          </div>
          <div className="flex h-11 w-11 items-center justify-center rounded-lg bg-emerald-50 text-emerald-600">
            <CheckCircle2 className="w-5 h-5" />
          </div>
        </div>

        <div
          onClick={() => draftCount > 0 && navigate("/tickets/new")}
          className={`bg-surface border border-slate-200 rounded-xl p-5 shadow-sm flex items-center justify-between ${
            draftCount > 0 ? "cursor-pointer hover:border-brand-primary/50 transition-colors" : ""
          }`}
        >
          <div>
            <p className="text-xs font-medium uppercase tracking-wider text-slate-500">
              Drafts
            </p>
            <p className="mt-1 text-2xl font-bold text-slate-800">{draftCount}</p>
            <p className="mt-0.5 text-xs text-slate-500">
              {draftCount > 0 ? "Resume saved draft" : "No unsaved drafts"}
            </p>
          </div>
          <div className="flex h-11 w-11 items-center justify-center rounded-lg bg-slate-100 text-slate-600">
            <FileEdit className="w-5 h-5" />
          </div>
        </div>
      </section>

      {/* My Recent Tickets Table */}
      <section className="bg-surface border border-slate-200 rounded-xl shadow-sm overflow-hidden">
          <div className="px-6 py-4 border-b border-slate-200 flex items-center justify-between">
            <div className="flex items-center gap-2">
              <TicketIcon className="w-4 h-4 text-brand-primary" />
              <h2 className="text-base font-semibold text-brand-navy">My Recent Tickets</h2>
            </div>
            <span className="text-xs text-slate-500">{tickets.length} shown</span>
          </div>

          {loadingTickets ? (
            <div className="p-10 flex items-center justify-center text-slate-500 gap-2 text-sm">
              <Loader2 className="w-4 h-4 animate-spin text-brand-primary" />
              <span>Loading your tickets...</span>
            </div>
          ) : ticketError ? (
            <div className="p-6 text-sm text-red-600">{ticketError}</div>
          ) : tickets.length === 0 ? (
            <div className="p-10 text-center">
              <p className="text-sm font-medium text-slate-700">No tickets submitted yet</p>
              <p className="mt-1 text-xs text-slate-500">
                Need help with hardware, VPN, email, or business systems?
              </p>
              <button
                type="button"
                onClick={() => navigate("/tickets/new")}
                className="mt-4 inline-flex items-center gap-1.5 rounded-lg bg-brand-primary px-3.5 py-2 text-xs font-semibold text-white hover:bg-brand-hover"
              >
                <Plus className="w-3.5 h-3.5" />
                <span>Create your first ticket</span>
              </button>
            </div>
          ) : (
            <div className="overflow-x-auto">
              <table className="min-w-full divide-y divide-slate-200 text-sm">
                <thead className="bg-slate-50 text-xs font-semibold uppercase tracking-wider text-slate-500">
                  <tr>
                    <th className="px-5 py-3.5 text-left">Ticket Ref</th>
                    <th className="px-5 py-3.5 text-left">Title</th>
                    <th className="px-5 py-3.5 text-left">Created</th>
                    <th className="px-5 py-3.5 text-left">Category</th>
                    <th className="px-5 py-3.5 text-left">Priority</th>
                    <th className="px-5 py-3.5 text-left">Status</th>
                    <th className="px-5 py-3.5 text-right">Action</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100 bg-white">
                  {tickets.map((t) => (
                    <tr key={t.ticketId} className="hover:bg-slate-50/80 transition-colors">
                      <td className="px-5 py-3.5 align-middle font-mono text-xs font-semibold text-brand-navy whitespace-nowrap">
                        {t.ticketRef}
                      </td>
                      <td className="px-5 py-3.5 align-middle font-medium text-slate-800 max-w-[240px] truncate">
                        {t.title}
                      </td>
                      <td className="px-5 py-3.5 align-middle text-xs text-slate-500 whitespace-nowrap">
                        {new Date(t.createdAt).toLocaleDateString()}
                      </td>
                      <td className="px-5 py-3.5 align-middle text-xs text-slate-600 whitespace-nowrap">
                        {t.categoryName}
                      </td>
                      <td className="px-5 py-3.5 align-middle whitespace-nowrap">
                        <PriorityBadge priority={t.priority} />
                      </td>
                      <td className="px-5 py-3.5 align-middle whitespace-nowrap">
                        <StatusBadge status={t.status} />
                      </td>
                      <td className="px-5 py-3.5 align-middle text-right whitespace-nowrap">
                        <Link
                          to={`/tickets/${t.ticketId}`}
                          className="inline-flex items-center gap-1 text-xs font-semibold text-brand-primary hover:text-brand-hover"
                        >
                          <span>View</span>
                          <ArrowRight className="w-3.5 h-3.5" />
                        </Link>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </section>
    </div>
  );
};
