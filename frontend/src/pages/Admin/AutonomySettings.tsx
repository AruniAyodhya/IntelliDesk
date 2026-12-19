import React, { useCallback, useEffect, useState } from "react";
import {
  AlertTriangle,
  CheckCircle2,
  Eye,
  Loader2,
  OctagonX,
  Shield,
  ShieldCheck,
  Sparkles,
  Zap,
} from "lucide-react";
import { getAutonomySettings, updateAutonomySettings } from "../../api/autonomyApi";
import { ShadowReadinessSection } from "../../components/Admin/ShadowReadinessSection";
import type { AgentSettings, AutonomyMode } from "../../types/autonomy";

const MODE_OPTIONS: {
  mode: AutonomyMode;
  label: string;
  description: string;
  icon: React.ReactNode;
  activeClass: string;
  badgeClass: string;
}[] = [
  {
    mode: "Off",
    label: "Off",
    description: "No proposals created; AI acts strictly as read-only advisory.",
    icon: <OctagonX className="w-4 h-4" />,
    activeClass: "border-slate-500 bg-slate-50 ring-1 ring-slate-400",
    badgeClass: "bg-slate-200 text-slate-700",
  },
  {
    mode: "Shadow",
    label: "Shadow",
    description: "Logs what the agent would do without modifying any tickets.",
    icon: <Eye className="w-4 h-4" />,
    activeClass: "border-[#2563EB] bg-blue-50/70 ring-1 ring-[#2563EB]",
    badgeClass: "bg-blue-100 text-[#1E3A8A]",
  },
  {
    mode: "Assisted",
    label: "Assisted",
    description: "Creates pending proposals requiring analyst Approve / Reject.",
    icon: <ShieldCheck className="w-4 h-4" />,
    activeClass: "border-indigo-500 bg-indigo-50/70 ring-1 ring-indigo-500",
    badgeClass: "bg-indigo-100 text-indigo-800",
  },
  {
    mode: "AutoTriage",
    label: "Auto-Triage",
    description: "Auto-executes passing Tier 0 actions; Tier 1/2 stay human-gated.",
    icon: <Zap className="w-4 h-4" />,
    activeClass: "border-emerald-500 bg-emerald-50/70 ring-1 ring-emerald-500",
    badgeClass: "bg-emerald-100 text-emerald-800",
  },
];

export const AutonomySettings: React.FC = () => {
  const [settings, setSettings] = useState<AgentSettings | null>(null);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [successMsg, setSuccessMsg] = useState<string | null>(null);

  const [confirmModal, setConfirmModal] = useState<{
    title: string;
    body: string;
    onConfirm: () => void;
  } | null>(null);

  const loadSettings = useCallback(async () => {
    setLoading(true);
    try {
      const data = await getAutonomySettings();
      setSettings(data);
      setError(null);
    } catch {
      setError("Failed to load AI autonomy settings.");
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    loadSettings();
  }, [loadSettings]);

  const persist = async (next: AgentSettings, toast = "Autonomy settings saved.") => {
    setSaving(true);
    setError(null);
    setSuccessMsg(null);
    try {
      const saved = await updateAutonomySettings({
        mode: next.mode,
        minAutoExecuteConfidence: next.minAutoExecuteConfidence,
        minAutoExecuteSimilarity: next.minAutoExecuteSimilarity,
        enableAutoCategoryPriority: next.enableAutoCategoryPriority,
        enableAutoAssign: next.enableAutoAssign,
        enableDuplicateLink: next.enableDuplicateLink,
        enableAutoAckReply: next.enableAutoAckReply,
      });
      setSettings(saved);
      setSuccessMsg(toast);
    } catch {
      setError("Failed to update autonomy settings.");
    } finally {
      setSaving(false);
    }
  };

  const handleModeSelect = (target: AutonomyMode) => {
    if (!settings || target === settings.mode) return;
    if (target === "AutoTriage") {
      setConfirmModal({
        title: "Enable Auto-Triage Mode?",
        body: "Tier 0 actions meeting your confidence, similarity, and evaluator gates will execute automatically on new tickets. Tier 1/2 and security-sensitive tickets remain strictly human-gated.",
        onConfirm: () => {
          setConfirmModal(null);
          setSettings({ ...settings, mode: target });
        },
      });
      return;
    }
    setSettings({ ...settings, mode: target });
  };

  const handleAckToggle = (checked: boolean) => {
    if (!settings) return;
    if (checked) {
      setConfirmModal({
        title: "Enable Auto-Post KB Acknowledgment Reply?",
        body: "When Auto-Triage mode is active and a ticket has verified KB citations, IntelliDesk may post a safe public acknowledgment citing only validated KB titles.",
        onConfirm: () => {
          setConfirmModal(null);
          setSettings({ ...settings, enableAutoAckReply: true });
        },
      });
      return;
    }
    setSettings({ ...settings, enableAutoAckReply: false });
  };

  const handleEmergencyPause = () => {
    if (!settings) return;
    persist({ ...settings, mode: "Off" }, "Emergency Pause activated — autonomy is now Off.");
  };

  if (loading || !settings) {
    return (
      <div className="mx-auto max-w-7xl px-4 sm:px-6 lg:px-8 py-6 flex items-center justify-center min-h-[300px]">
        <Loader2 className="w-6 h-6 animate-spin text-[#2563EB]" />
      </div>
    );
  }

  return (
    <div className="mx-auto max-w-7xl px-4 sm:px-6 lg:px-8 py-6 space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-[#1E3A8A] flex items-center gap-2">
            <Shield className="w-6 h-6 text-[#2563EB]" />
            <span>AI Autonomy Controls</span>
          </h1>
          <p className="text-sm text-slate-500 mt-1">
            Configure risk-tiered policy gates, autonomous triage thresholds, and emergency pause controls.
          </p>
        </div>

        {(settings.mode === "Assisted" || settings.mode === "AutoTriage") && (
          <button
            type="button"
            disabled={saving}
            onClick={handleEmergencyPause}
            className="inline-flex items-center gap-2 rounded-lg bg-rose-600 hover:bg-rose-700 text-white px-4 py-2 text-sm font-semibold shadow-sm transition-colors disabled:opacity-50"
          >
            <OctagonX className="w-4 h-4" />
            <span>Emergency Pause (Off)</span>
          </button>
        )}
      </div>

      {error && (
        <div className="flex items-center gap-2 rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-700">
          <AlertTriangle className="w-4 h-4 shrink-0" />
          <span>{error}</span>
        </div>
      )}

      {successMsg && (
        <div className="flex items-center gap-2 rounded-xl border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-700">
          <CheckCircle2 className="w-4 h-4 shrink-0" />
          <span>{successMsg}</span>
        </div>
      )}

      {/* Mode Selector */}
      <section className="rounded-xl border border-slate-200 bg-white p-6 shadow-sm space-y-4">
        <div className="flex items-center justify-between">
          <h2 className="text-sm font-bold uppercase tracking-wider text-slate-600">
            Global Execution Mode
          </h2>
          <span className="text-xs text-slate-400">
            Last updated: {new Date(settings.updatedAt).toLocaleString()}
          </span>
        </div>

        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
          {MODE_OPTIONS.map((opt) => {
            const active = settings.mode === opt.mode;
            return (
              <button
                key={opt.mode}
                type="button"
                onClick={() => handleModeSelect(opt.mode)}
                className={`text-left rounded-xl border p-4 transition-all ${
                  active
                    ? opt.activeClass
                    : "border-slate-200 bg-white hover:border-slate-300 hover:bg-slate-50"
                }`}
              >
                <div className="flex items-center justify-between mb-2">
                  <span className={`inline-flex items-center gap-1.5 rounded-full px-2.5 py-0.5 text-xs font-semibold ${opt.badgeClass}`}>
                    {opt.icon}
                    {opt.label}
                  </span>
                  {active && (
                    <span className="text-[10px] font-bold uppercase tracking-wider text-[#1E3A8A]">
                      Active
                    </span>
                  )}
                </div>
                <p className="text-xs text-slate-600 leading-relaxed">{opt.description}</p>
              </button>
            );
          })}
        </div>
      </section>

      {/* Thresholds & Action Toggles */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-6 items-start">
        <section className="lg:col-span-6 rounded-xl border border-slate-200 bg-white p-6 shadow-sm space-y-5">
          <h2 className="text-sm font-bold uppercase tracking-wider text-slate-600 flex items-center gap-2">
            <Sparkles className="w-4 h-4 text-[#2563EB]" />
            <span>Tier 0 Confidence & Similarity Gates</span>
          </h2>

          <div className="space-y-2">
            <div className="flex items-center justify-between text-sm">
              <label htmlFor="conf-slider" className="font-medium text-slate-700">
                Min Auto-Execute Confidence
              </label>
              <span className="font-semibold text-[#1E3A8A] tabular-nums">
                {settings.minAutoExecuteConfidence.toFixed(2)}
              </span>
            </div>
            <input
              id="conf-slider"
              type="range"
              min={0.5}
              max={0.99}
              step={0.01}
              value={settings.minAutoExecuteConfidence}
              onChange={(e) =>
                setSettings({ ...settings, minAutoExecuteConfidence: parseFloat(e.target.value) })
              }
              className="w-full accent-[#2563EB]"
            />
            <p className="text-xs text-slate-500">
              Minimum calibrated confidence required for Tier 0 autonomous execution (0.50–0.99).
            </p>
          </div>

          <div className="space-y-2">
            <div className="flex items-center justify-between text-sm">
              <label htmlFor="sim-slider" className="font-medium text-slate-700">
                Min Auto-Execute KB Similarity
              </label>
              <span className="font-semibold text-[#1E3A8A] tabular-nums">
                {settings.minAutoExecuteSimilarity.toFixed(2)}
              </span>
            </div>
            <input
              id="sim-slider"
              type="range"
              min={0.3}
              max={0.95}
              step={0.01}
              value={settings.minAutoExecuteSimilarity}
              onChange={(e) =>
                setSettings({ ...settings, minAutoExecuteSimilarity: parseFloat(e.target.value) })
              }
              className="w-full accent-[#2563EB]"
            />
            <p className="text-xs text-slate-500">
              Minimum dense KB retrieval similarity required before any autonomous action (0.30–0.95).
            </p>
          </div>
        </section>

        <section className="lg:col-span-6 rounded-xl border border-slate-200 bg-white p-6 shadow-sm space-y-4">
          <h2 className="text-sm font-bold uppercase tracking-wider text-slate-600">
            Action Eligibility Toggles
          </h2>

          <label className="flex items-start justify-between gap-4 rounded-lg border border-slate-100 p-3 hover:bg-slate-50 cursor-pointer">
            <div>
              <p className="text-sm font-semibold text-slate-800">Auto-Set Category & Priority</p>
              <p className="text-xs text-slate-500">Reversible triage update; never downgrades Critical/High tickets.</p>
            </div>
            <input
              type="checkbox"
              checked={settings.enableAutoCategoryPriority}
              onChange={(e) => setSettings({ ...settings, enableAutoCategoryPriority: e.target.checked })}
              className="mt-1 h-4 w-4 rounded accent-[#2563EB]"
            />
          </label>

          <label className="flex items-start justify-between gap-4 rounded-lg border border-slate-100 p-3 hover:bg-slate-50 cursor-pointer">
            <div>
              <p className="text-sm font-semibold text-slate-800">Auto-Assign Least-Loaded Analyst</p>
              <p className="text-xs text-slate-500">Reversible assignment to active IT_Support staff when unassigned.</p>
            </div>
            <input
              type="checkbox"
              checked={settings.enableAutoAssign}
              onChange={(e) => setSettings({ ...settings, enableAutoAssign: e.target.checked })}
              className="mt-1 h-4 w-4 rounded accent-[#2563EB]"
            />
          </label>

          <label className="flex items-start justify-between gap-4 rounded-lg border border-slate-100 p-3 hover:bg-slate-50 cursor-pointer">
            <div>
              <p className="text-sm font-semibold text-slate-800">Link Duplicate Tickets (Internal Note)</p>
              <p className="text-xs text-slate-500">Posts an internal-only analyst note referencing prior matching tickets.</p>
            </div>
            <input
              type="checkbox"
              checked={settings.enableDuplicateLink}
              onChange={(e) => setSettings({ ...settings, enableDuplicateLink: e.target.checked })}
              className="mt-1 h-4 w-4 rounded accent-[#2563EB]"
            />
          </label>

          <label className="flex items-start justify-between gap-4 rounded-lg border border-amber-200 bg-amber-50/40 p-3 hover:bg-amber-50 cursor-pointer">
            <div>
              <p className="text-sm font-semibold text-slate-800">Auto-Post KB Acknowledgment Reply</p>
              <p className="text-xs text-amber-800">Conservative opt-in: sends a public reply citing validated KB IDs only.</p>
            </div>
            <input
              type="checkbox"
              checked={settings.enableAutoAckReply}
              onChange={(e) => handleAckToggle(e.target.checked)}
              className="mt-1 h-4 w-4 rounded accent-[#2563EB]"
            />
          </label>
        </section>
      </div>

      <div className="flex justify-end">
        <button
          type="button"
          disabled={saving}
          onClick={() => persist(settings)}
          className="inline-flex items-center gap-2 rounded-lg bg-[#1E3A8A] hover:bg-[#172E6E] text-white px-5 py-2.5 text-sm font-semibold shadow-sm transition-colors disabled:opacity-50"
        >
          {saving && <Loader2 className="w-4 h-4 animate-spin" />}
          <span>Save Autonomy Settings</span>
        </button>
      </div>

      <ShadowReadinessSection />

      {confirmModal && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/40 backdrop-blur-xs p-4">
          <div className="w-full max-w-md rounded-2xl border border-slate-200 bg-white p-6 shadow-xl space-y-4">
            <div className="flex items-center gap-2 text-amber-700">
              <AlertTriangle className="w-5 h-5" />
              <h3 className="text-base font-bold">{confirmModal.title}</h3>
            </div>
            <p className="text-sm text-slate-600 leading-relaxed">{confirmModal.body}</p>
            <div className="flex justify-end gap-2 pt-2">
              <button
                type="button"
                onClick={() => setConfirmModal(null)}
                className="rounded-lg border border-slate-200 px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50"
              >
                Cancel
              </button>
              <button
                type="button"
                onClick={confirmModal.onConfirm}
                className="rounded-lg bg-[#1E3A8A] px-4 py-2 text-sm font-semibold text-white hover:bg-[#172E6E]"
              >
                Confirm
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
};
