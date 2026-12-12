import React, { useEffect, useState } from "react";
import {
  Bar,
  BarChart,
  CartesianGrid,
  Cell,
  Legend,
  Pie,
  PieChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from "recharts";
import { CheckCircle2, Clock, FolderKanban, Loader2, Ticket } from "lucide-react";
import apiClient from "../../api/apiClient";

interface NamedCount {
  name: string;
  count: number;
}

interface ReportSummary {
  totalTickets: number;
  averageResolutionHours: number;
  byStatus: NamedCount[];
  byCategory: NamedCount[];
  byPriority: NamedCount[];
}

const STATUS_COLORS: Record<string, string> = {
  New: "#2563EB",
  Triaged: "#7C3AED",
  Assigned: "#059669",
  "In Progress": "#D97706",
  Resolved: "#16A34A",
  Closed: "#64748B",
};

const FALLBACK_COLORS = ["#2563EB", "#6366F1", "#10B981", "#F59E0B", "#EF4444", "#64748B"];

export const ReportsDashboard: React.FC = () => {
  const [summary, setSummary] = useState<ReportSummary | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    apiClient
      .get<ReportSummary>("/reports/summary")
      .then((res) => {
        if (active) {
          setSummary(res.data);
          setError(null);
        }
      })
      .catch(() => {
        if (active) setError("Unable to load operational reports.");
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, []);

  if (loading) {
    return (
      <div className="py-16 flex items-center justify-center text-slate-500 gap-2 text-sm">
        <Loader2 className="w-5 h-5 animate-spin text-brand-primary" />
        <span>Loading operational reports...</span>
      </div>
    );
  }

  if (error || !summary) {
    return (
      <div className="rounded-xl border border-red-200 bg-red-50 p-6 text-sm text-red-700">
        {error || "No report data available."}
      </div>
    );
  }

  const resolvedCount = summary.byStatus
    .filter((s) => s.name === "Resolved" || s.name === "Closed")
    .reduce((acc, s) => acc + s.count, 0);
  const activeCount = Math.max(0, summary.totalTickets - resolvedCount);

  return (
    <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-6 space-y-6">
      {/* Page Header */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-[#1E3A8A]">Operational Reports &amp; Analytics</h1>
          <p className="mt-1 text-sm text-slate-500">
            Real-time service desk volume, category breakdown, and resolution performance.
          </p>
        </div>
      </div>

      {/* KPI Summary Cards */}
      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
        <div className="bg-surface border border-slate-200 rounded-xl p-5 shadow-sm flex items-center justify-between">
          <div>
            <p className="text-xs font-medium uppercase tracking-wider text-slate-500">
              Total Tickets
            </p>
            <p className="mt-1 text-2xl font-bold text-brand-navy">{summary.totalTickets}</p>
          </div>
          <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-blue-50 text-brand-primary">
            <Ticket className="w-5 h-5" />
          </div>
        </div>

        <div className="bg-surface border border-slate-200 rounded-xl p-5 shadow-sm flex items-center justify-between">
          <div>
            <p className="text-xs font-medium uppercase tracking-wider text-slate-500">
              Avg Resolution
            </p>
            <p className="mt-1 text-2xl font-bold text-brand-navy">
              {summary.averageResolutionHours} <span className="text-sm font-normal text-slate-500">hrs</span>
            </p>
          </div>
          <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-indigo-50 text-ai-primary">
            <Clock className="w-5 h-5" />
          </div>
        </div>

        <div className="bg-surface border border-slate-200 rounded-xl p-5 shadow-sm flex items-center justify-between">
          <div>
            <p className="text-xs font-medium uppercase tracking-wider text-slate-500">
              Open / Active
            </p>
            <p className="mt-1 text-2xl font-bold text-amber-600">{activeCount}</p>
          </div>
          <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-amber-50 text-amber-600">
            <FolderKanban className="w-5 h-5" />
          </div>
        </div>

        <div className="bg-surface border border-slate-200 rounded-xl p-5 shadow-sm flex items-center justify-between">
          <div>
            <p className="text-xs font-medium uppercase tracking-wider text-slate-500">
              Resolved / Closed
            </p>
            <p className="mt-1 text-2xl font-bold text-emerald-700">{resolvedCount}</p>
          </div>
          <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-emerald-50 text-emerald-600">
            <CheckCircle2 className="w-5 h-5" />
          </div>
        </div>
      </div>

      {/* Charts */}
      <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
        {/* Bar Chart: Tickets by Category */}
        <section className="bg-surface border border-slate-200 rounded-xl p-6 shadow-sm">
          <h2 className="text-base font-semibold text-brand-navy mb-4">Tickets by Category</h2>
          {summary.byCategory.length === 0 ? (
            <p className="py-16 text-center text-sm text-slate-500">No ticket data available yet.</p>
          ) : (
            <div className="h-72 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <BarChart data={summary.byCategory} margin={{ top: 10, right: 16, left: 0, bottom: 24 }}>
                  <CartesianGrid strokeDasharray="3 3" stroke="#E2E8F0" />
                  <XAxis
                    dataKey="name"
                    tick={{ fontSize: 11, fill: "#475569" }}
                    interval={0}
                    angle={-15}
                    textAnchor="end"
                  />
                  <YAxis allowDecimals={false} tick={{ fontSize: 12, fill: "#475569" }} />
                  <Tooltip />
                  <Bar dataKey="count" name="Tickets" fill="#2563EB" radius={[6, 6, 0, 0]} />
                </BarChart>
              </ResponsiveContainer>
            </div>
          )}
        </section>

        {/* Donut Chart: Status Breakdown */}
        <section className="bg-surface border border-slate-200 rounded-xl p-6 shadow-sm">
          <h2 className="text-base font-semibold text-brand-navy mb-4">Status Breakdown</h2>
          {summary.byStatus.length === 0 ? (
            <p className="py-16 text-center text-sm text-slate-500">No ticket data available yet.</p>
          ) : (
            <div className="h-72 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <PieChart>
                  <Pie
                    data={summary.byStatus}
                    dataKey="count"
                    nameKey="name"
                    cx="50%"
                    cy="50%"
                    innerRadius={60}
                    outerRadius={95}
                    paddingAngle={3}
                  >
                    {summary.byStatus.map((entry, idx) => (
                      <Cell
                        key={entry.name}
                        fill={STATUS_COLORS[entry.name] ?? FALLBACK_COLORS[idx % FALLBACK_COLORS.length]}
                      />
                    ))}
                  </Pie>
                  <Tooltip />
                  <Legend wrapperStyle={{ fontSize: "12px" }} />
                </PieChart>
              </ResponsiveContainer>
            </div>
          )}
        </section>
      </div>
    </div>
  );
};
