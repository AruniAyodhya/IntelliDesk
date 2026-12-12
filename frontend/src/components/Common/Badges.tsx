import React from "react";

const STATUS_STYLES: Record<string, string> = {
  New: "bg-status-new-bg text-status-new-text border-status-new-border",
  Triaged: "bg-status-triaged-bg text-status-triaged-text border-status-triaged-border",
  Assigned: "bg-status-assigned-bg text-status-assigned-text border-status-assigned-border",
  "In Progress": "bg-status-inProgress-bg text-status-inProgress-text border-status-inProgress-border",
  Resolved: "bg-status-resolved-bg text-status-resolved-text border-status-resolved-border",
  Closed: "bg-status-closed-bg text-status-closed-text border-status-closed-border",
};

const PRIORITY_STYLES: Record<string, string> = {
  Low: "bg-slate-100 text-slate-700 border-slate-200",
  Medium: "bg-blue-50 text-blue-700 border-blue-200",
  High: "bg-amber-50 text-amber-700 border-amber-200",
  Critical: "bg-red-50 text-red-700 border-red-200",
};

export const StatusBadge: React.FC<{ status: string }> = ({ status }) => {
  const classes = STATUS_STYLES[status] ?? "bg-slate-100 text-slate-700 border-slate-200";
  return (
    <span
      className={`inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-medium border ${classes}`}
    >
      {status}
    </span>
  );
};

export const PriorityBadge: React.FC<{ priority: string }> = ({ priority }) => {
  const classes = PRIORITY_STYLES[priority] ?? "bg-slate-100 text-slate-700 border-slate-200";
  return (
    <span
      className={`inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-medium border ${classes}`}
    >
      {priority}
    </span>
  );
};
