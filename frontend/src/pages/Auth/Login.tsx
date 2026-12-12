import React, { useEffect, useRef, useState } from "react";
import { Navigate, useLocation, useNavigate } from "react-router-dom";
import {
  AlertCircle,
  ArrowRight,
  Check,
  Clock,
  Eye,
  EyeOff,
  FileText,
  Loader2,
  Lock,
  Mail,
  ShieldCheck,
  Sparkles,
  Ticket,
  X,
  Zap,
} from "lucide-react";
import axios from "axios";
import { useAuth } from "../../context/AuthContext";

export const Login: React.FC = () => {
  const { user, login, isLoading } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();

  const [isLoginModalOpen, setIsLoginModalOpen] = useState(false);
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [showPassword, setShowPassword] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const emailInputRef = useRef<HTMLInputElement>(null);

  const fromPath =
    (location.state as { from?: { pathname?: string } } | null)?.from?.pathname || "/tickets";

  useEffect(() => {
    if (!isLoginModalOpen) return;

    const focusTimer = setTimeout(() => {
      emailInputRef.current?.focus();
    }, 20);

    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === "Escape") {
        setIsLoginModalOpen(false);
      }
    };

    window.addEventListener("keydown", handleKeyDown);
    return () => {
      clearTimeout(focusTimer);
      window.removeEventListener("keydown", handleKeyDown);
    };
  }, [isLoginModalOpen]);

  if (!isLoading && user) {
    return <Navigate to={fromPath} replace />;
  }

  const validate = (): string | null => {
    const trimmed = email.trim();
    if (!trimmed) return "Email address is required.";
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(trimmed)) {
      return "Please enter a valid email address.";
    }
    if (!password) return "Password is required.";
    return null;
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);

    const validationError = validate();
    if (validationError) {
      setError(validationError);
      return;
    }

    setSubmitting(true);
    try {
      await login(email, password);
      navigate(fromPath, { replace: true });
    } catch (err) {
      if (axios.isAxiosError(err)) {
        const apiMessage = (err.response?.data as { message?: string } | undefined)?.message;
        setError(apiMessage || "Invalid email or password. Please try again.");
      } else {
        setError("Unable to reach the server. Please check your connection.");
      }
    } finally {
      setSubmitting(false);
    }
  };

  const openLoginModal = () => {
    setError(null);
    setIsLoginModalOpen(true);
  };

  return (
    <div className="min-h-screen bg-gradient-to-br from-slate-50 via-blue-50/70 to-indigo-50/50 flex flex-col">
      {/* Top Navigation Bar */}
      <header className="border-b border-slate-200/80 bg-white/70 backdrop-blur-md">
        <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 h-16 flex items-center justify-between gap-4">
          <div className="flex items-center gap-3 min-w-0">
            <img
              src="/logo.png"
              alt="IntelliDesk"
              className="h-9 w-9 rounded-lg object-contain shrink-0"
            />
            <div className="flex items-center gap-2.5 min-w-0">
              <span className="text-base font-bold tracking-tight text-[#1E3A8A]">
                INTELLIDESK
              </span>
              <span className="hidden sm:inline-block h-4 w-px bg-slate-200" />
              <span className="hidden sm:inline text-xs font-semibold text-[#2563EB] tracking-wide">
                AI-Powered ITSM
              </span>
            </div>
          </div>

          <button
            type="button"
            onClick={openLoginModal}
            className="bg-white hover:bg-slate-50 text-slate-800 border border-slate-300 px-4 py-2 rounded-lg text-sm font-medium shadow-sm transition-colors shrink-0"
          >
            Sign In
          </button>
        </div>
      </header>

      {/* Main Hero & Product Overview */}
      <main className="flex-1 max-w-7xl w-full mx-auto px-4 sm:px-6 lg:px-8 py-8 lg:py-12 grid grid-cols-1 lg:grid-cols-12 gap-10 items-center">
        {/* Left Hero Column */}
        <div className="lg:col-span-6 space-y-5">
          <p className="text-sm font-medium text-[#2563EB]">
            Lanka Distribution Services • Internal IT Service Desk
          </p>

          <h1 className="text-3xl sm:text-4xl font-bold text-[#1E3A8A] leading-tight tracking-tight">
            Faster IT Resolution with Human-in-the-Loop AI
          </h1>

          <p className="text-slate-600 text-base leading-relaxed">
            Streamline employee incident reporting, auto-triage issues with RAG-backed diagnostics, and resolve tickets faster with guided checklists.
          </p>

          <div>
            <button
              type="button"
              onClick={openLoginModal}
              className="bg-[#1E3A8A] hover:bg-[#172E6E] text-white px-6 py-3 rounded-xl text-sm font-medium shadow-sm inline-flex items-center gap-2 transition-colors"
            >
              <span>Sign In to Portal</span>
              <ArrowRight className="w-4 h-4" />
            </button>
          </div>

          {/* 3 Elevated Feature Cards */}
          <div className="space-y-3 pt-1">
            <div className="bg-white/85 backdrop-blur border border-slate-200/90 rounded-xl p-3.5 shadow-sm flex items-start gap-3.5">
              <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg bg-blue-50 border border-blue-100 text-[#2563EB]">
                <Ticket className="w-4 h-4" />
              </div>
              <div>
                <h2 className="text-sm font-semibold text-[#1E3A8A]">Employee Self-Service</h2>
                <p className="text-xs text-slate-600 mt-0.5">
                  Submit tickets with attachments and track live resolution.
                </p>
              </div>
            </div>

            <div className="bg-white/85 backdrop-blur border border-slate-200/90 rounded-xl p-3.5 shadow-sm flex items-start gap-3.5">
              <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg bg-ai-bg border border-indigo-200/70 text-ai-primary">
                <Sparkles className="w-4 h-4" />
              </div>
              <div>
                <h2 className="text-sm font-semibold text-[#1E3A8A]">
                  AI Advisory &amp; Guided Triage
                </h2>
                <p className="text-xs text-slate-600 mt-0.5">
                  RAG-cited troubleshooting checklists and tailored reply drafts.
                </p>
              </div>
            </div>

            <div className="bg-white/85 backdrop-blur border border-slate-200/90 rounded-xl p-3.5 shadow-sm flex items-start gap-3.5">
              <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg bg-sky-50 border border-sky-200/70 text-sky-600">
                <ShieldCheck className="w-4 h-4" />
              </div>
              <div>
                <h2 className="text-sm font-semibold text-[#1E3A8A]">
                  Governance &amp; SLA Analytics
                </h2>
                <p className="text-xs text-slate-600 mt-0.5">
                  Manage user provisioning, internal knowledge, and SLA metrics.
                </p>
              </div>
            </div>
          </div>

          {/* Bottom Highlight Strip */}
          <div className="pt-1">
            <div className="inline-flex flex-wrap items-center gap-3 px-4 py-2 rounded-xl bg-white/80 border border-slate-200/80 text-xs font-medium text-slate-600 shadow-sm">
              <span className="inline-flex items-center gap-1 text-slate-700">
                <Zap className="w-3.5 h-3.5 text-amber-500" />
                Faster MTTR
              </span>
              <span className="text-slate-300">•</span>
              <span className="inline-flex items-center gap-1 text-slate-700">
                <Check className="w-3.5 h-3.5 text-emerald-600" />
                KB-Cited Triage
              </span>
              <span className="text-slate-300">•</span>
              <span className="inline-flex items-center gap-1 text-slate-700">
                <Sparkles className="w-3.5 h-3.5 text-ai-primary" />
                RAG-Grounded
              </span>
            </div>
          </div>
        </div>

        {/* Right Column: Layered Multi-Card Workspace Preview */}
        <div className="lg:col-span-6 relative">
          <div className="select-none pointer-events-none">
            {/* Base Workspace Card */}
            <div className="bg-white border border-slate-200/90 rounded-2xl shadow-lg p-5 lg:mr-10 space-y-4">
              <div className="flex items-center justify-between gap-2 pb-3 border-b border-slate-100">
                <span className="text-xs font-semibold text-slate-500">
                  IntelliDesk Ticket Workspace
                </span>
                <div className="flex items-center gap-1.5">
                  <span className="inline-flex items-center rounded-full border border-blue-200 bg-blue-50 px-2.5 py-0.5 text-[11px] font-semibold text-blue-700">
                    In Progress
                  </span>
                  <span className="inline-flex items-center rounded-full border border-amber-200 bg-amber-50 px-2.5 py-0.5 text-[11px] font-semibold text-amber-700">
                    High
                  </span>
                </div>
              </div>

              <div>
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <h3 className="text-sm font-bold text-[#1E3A8A]">
                    INC-2026-014 — Corporate VPN Timeout
                  </h3>
                  <span className="rounded-md bg-slate-100 px-2 py-0.5 text-[11px] font-medium text-slate-600">
                    IT Support
                  </span>
                </div>
              </div>

              {/* Compact Mock Timeline */}
              <div className="space-y-2.5 rounded-xl bg-slate-50/80 border border-slate-100 p-3">
                <div className="flex items-start gap-2.5 text-xs">
                  <span className="mt-1 h-2 w-2 rounded-full bg-blue-500 shrink-0" />
                  <p className="text-slate-600">
                    <strong className="text-slate-800">Nimali Silva</strong> reported VPN timeout error 809
                  </p>
                </div>
                <div className="flex items-start gap-2.5 text-xs">
                  <span className="mt-1 h-2 w-2 rounded-full bg-emerald-500 shrink-0" />
                  <p className="text-slate-600">
                    <strong className="text-slate-800">Kamal Perera</strong> started remote diagnostics
                  </p>
                </div>
              </div>

              {/* Compact Stat Chips */}
              <div className="flex flex-wrap items-center gap-2 pt-1">
                <span className="inline-flex items-center gap-1.5 rounded-lg border border-slate-200 bg-slate-50 px-2.5 py-1 text-[11px] font-medium text-slate-600">
                  <Clock className="w-3.5 h-3.5 text-amber-600" />
                  SLA: 42m remaining
                </span>
                <span className="inline-flex items-center gap-1.5 rounded-lg border border-slate-200 bg-slate-50 px-2.5 py-1 text-[11px] font-medium text-slate-600">
                  <FileText className="w-3.5 h-3.5 text-[#2563EB]" />
                  3 KB Citations
                </span>
              </div>
            </div>

            {/* Top-Right Overlapping Floating Card: AI Advisory Panel */}
            <div className="lg:-mt-36 lg:ml-36 mt-4 relative z-10 bg-white border border-slate-200 rounded-xl shadow-xl p-4 space-y-2.5">
              <div className="flex items-center justify-between gap-2">
                <span className="inline-flex items-center gap-1.5 text-xs font-bold text-[#1E3A8A]">
                  <Sparkles className="w-3.5 h-3.5 text-ai-primary" />
                  <span>AI Advisory Panel</span>
                </span>
                <span className="inline-flex items-center rounded-full border border-ai-border/40 bg-ai-bg px-2.5 py-0.5 text-[11px] font-semibold text-ai-primary">
                  94% AI Confidence
                </span>
              </div>

              <ul className="space-y-1.5 text-xs text-slate-700">
                <li className="flex items-center gap-2">
                  <span className="flex h-4 w-4 shrink-0 items-center justify-center rounded bg-emerald-600 text-white">
                    <Check className="w-3 h-3" />
                  </span>
                  <span>Verify active VPN client &amp; MFA approval</span>
                </li>
                <li className="flex items-center gap-2">
                  <span className="flex h-4 w-4 shrink-0 items-center justify-center rounded bg-emerald-600 text-white">
                    <Check className="w-3 h-3" />
                  </span>
                  <span>Confirm virtual IP &amp; flush local DNS cache</span>
                </li>
                <li className="flex items-center gap-2">
                  <span className="flex h-4 w-4 shrink-0 items-center justify-center rounded bg-emerald-600 text-white">
                    <Check className="w-3 h-3" />
                  </span>
                  <span>Verify user security group permissions</span>
                </li>
              </ul>
            </div>

            {/* Bottom-Right Overlapping Floating Card: Tailored Requester Reply Draft */}
            <div className="lg:ml-28 mt-3 relative z-10 bg-white border border-slate-200 rounded-xl shadow-xl p-4 space-y-2.5">
              <div className="flex items-center justify-between gap-2">
                <span className="text-xs font-bold text-[#1E3A8A]">
                  Tailored Requester Reply Draft
                </span>
                <span className="text-[11px] font-semibold text-emerald-700">
                  Ready to send
                </span>
              </div>

              <div className="bg-slate-50 border border-slate-200/80 rounded-lg p-2.5 text-xs text-slate-600 leading-relaxed">
                &ldquo;Hi Nimali, thank you for reporting the VPN issue. We&apos;ve verified your account and are ready to assist you via Quick Assist.&rdquo;
              </div>

              <div className="flex justify-end">
                <span className="inline-flex items-center rounded-lg bg-[#2563EB] px-3 py-1.5 text-[11px] font-semibold text-white shadow-sm">
                  Send Reply to Requester
                </span>
              </div>
            </div>
          </div>
        </div>
      </main>

      {/* Minimal Footer */}
      <footer className="text-xs text-slate-400 py-4 text-center">
        Lanka Distribution Services — Internal Enterprise ITSM Portal
      </footer>

      {/* Sign-In Modal Overlay */}
      {isLoginModalOpen && (
        <div
          onClick={() => setIsLoginModalOpen(false)}
          className="fixed inset-0 z-50 bg-slate-900/35 backdrop-blur-sm flex items-center justify-center p-4"
        >
          <div
            role="dialog"
            aria-modal="true"
            aria-labelledby="login-modal-title"
            onClick={(e) => e.stopPropagation()}
            className="bg-white rounded-2xl border border-slate-200 shadow-2xl max-w-md w-full p-7 relative"
          >
            <button
              type="button"
              onClick={() => setIsLoginModalOpen(false)}
              aria-label="Close sign in dialog"
              className="absolute right-4 top-4 rounded-lg p-1.5 text-slate-400 hover:bg-slate-100 hover:text-slate-600 transition-colors"
            >
              <X className="w-4 h-4" />
            </button>

            <div className="text-center mb-6">
              <img
                src="/logo.png"
                alt="IntelliDesk"
                className="mx-auto h-12 w-12 rounded-xl object-contain mb-3"
              />
              <h2 id="login-modal-title" className="text-xl font-bold text-[#1E3A8A]">
                Sign in to IntelliDesk
              </h2>
              <p className="mt-1 text-xs text-slate-500">
                Use your corporate LDS credentials
              </p>
            </div>

            {error && (
              <div
                role="alert"
                className="mb-4 flex items-start gap-2.5 rounded-lg border border-red-200 bg-red-50 p-3 text-sm text-red-700"
              >
                <AlertCircle className="w-4 h-4 mt-0.5 shrink-0 text-red-600" />
                <span>{error}</span>
              </div>
            )}

            <form onSubmit={handleSubmit} noValidate className="space-y-4">
              <div>
                <label htmlFor="email" className="block text-sm font-medium text-slate-700 mb-1.5">
                  Work Email
                </label>
                <div className="relative">
                  <Mail className="w-4 h-4 text-slate-400 absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none" />
                  <input
                    ref={emailInputRef}
                    id="email"
                    name="email"
                    type="email"
                    autoComplete="email"
                    required
                    value={email}
                    onChange={(e) => setEmail(e.target.value)}
                    placeholder="name@lds.lk"
                    className="block w-full h-10 rounded-lg border border-slate-300 bg-white pl-10 pr-3 text-sm text-slate-900 placeholder:text-slate-400 focus:border-brand-primary focus:outline-none focus:ring-2 focus:ring-brand-primary/20"
                  />
                </div>
              </div>

              <div>
                <label htmlFor="password" className="block text-sm font-medium text-slate-700 mb-1.5">
                  Password
                </label>
                <div className="relative">
                  <Lock className="w-4 h-4 text-slate-400 absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none" />
                  <input
                    id="password"
                    name="password"
                    type={showPassword ? "text" : "password"}
                    autoComplete="current-password"
                    required
                    value={password}
                    onChange={(e) => setPassword(e.target.value)}
                    placeholder="Enter your password"
                    className="block w-full h-10 rounded-lg border border-slate-300 bg-white pl-10 pr-10 text-sm text-slate-900 placeholder:text-slate-400 focus:border-brand-primary focus:outline-none focus:ring-2 focus:ring-brand-primary/20"
                  />
                  <button
                    type="button"
                    onClick={() => setShowPassword((prev) => !prev)}
                    aria-label={showPassword ? "Hide password" : "Show password"}
                    className="absolute right-3 top-1/2 -translate-y-1/2 text-slate-400 hover:text-slate-600"
                  >
                    {showPassword ? <EyeOff className="w-4 h-4" /> : <Eye className="w-4 h-4" />}
                  </button>
                </div>
              </div>

              <button
                type="submit"
                disabled={submitting}
                className="w-full h-10 flex items-center justify-center gap-2 rounded-lg bg-[#2563EB] hover:bg-[#1D4ED8] px-4 text-sm font-semibold text-white shadow-sm focus:outline-none focus:ring-2 focus:ring-brand-primary/40 disabled:opacity-60 disabled:cursor-not-allowed transition-colors"
              >
                {submitting ? (
                  <>
                    <Loader2 className="w-4 h-4 animate-spin" />
                    <span>Signing in...</span>
                  </>
                ) : (
                  <span>Sign In</span>
                )}
              </button>
            </form>

            <div className="mt-5 pt-4 border-t border-slate-100">
              <p className="text-xs font-medium text-slate-500 mb-2">
                Demo Accounts (Password@123)
              </p>
              <div className="grid grid-cols-3 gap-2 text-xs">
                {[
                  { label: "Employee", email: "employee@lds.lk" },
                  { label: "IT Support", email: "support@lds.lk" },
                  { label: "Admin", email: "admin@lds.lk" },
                ].map((demo) => (
                  <button
                    key={demo.email}
                    type="button"
                    onClick={() => {
                      setEmail(demo.email);
                      setPassword("Password@123");
                      setError(null);
                    }}
                    className="rounded-md border border-slate-200 bg-slate-50 px-2 py-1.5 text-slate-700 hover:border-brand-primary/40 hover:bg-blue-50/50 hover:text-brand-primary transition-colors font-medium"
                  >
                    {demo.label}
                  </button>
                ))}
              </div>
              <p className="mt-4 text-center text-[11px] text-slate-400">
                Internal Enterprise Portal • Contact IT Administration for account access.
              </p>
            </div>
          </div>
        </div>
      )}
    </div>
  );
};
