import React, { useEffect, useRef, useState } from "react";
import { useNavigate } from "react-router-dom";
import {
  AlertCircle,
  ArrowLeft,
  CheckCircle2,
  FileText,
  Loader2,
  Paperclip,
  Trash2,
  UploadCloud,
} from "lucide-react";
import axios from "axios";
import apiClient from "../../api/apiClient";
import type { CategoryOption, TicketDetail } from "../../types/ticket";

const MAX_FILE_BYTES = 5 * 1024 * 1024; // 5 MB
const ALLOWED_EXTENSIONS = [".png", ".jpg", ".pdf", ".txt", ".docx"];
const DRAFT_STORAGE_KEY = "intellidesk_ticket_draft";

export const CreateTicket: React.FC = () => {
  const navigate = useNavigate();
  const fileInputRef = useRef<HTMLInputElement>(null);

  const [categories, setCategories] = useState<CategoryOption[]>([]);
  const [title, setTitle] = useState("");
  const [categoryId, setCategoryId] = useState<number>(0);
  const [impact, setImpact] = useState<"Low" | "Medium" | "High">("Medium");
  const [description, setDescription] = useState("");
  const [files, setFiles] = useState<File[]>([]);
  const [isDragging, setIsDragging] = useState(false);

  const [error, setError] = useState<string | null>(null);
  const [successMsg, setSuccessMsg] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  useEffect(() => {
    try {
      const saved = localStorage.getItem(DRAFT_STORAGE_KEY);
      if (saved) {
        const parsed = JSON.parse(saved) as {
          title?: string;
          categoryId?: number;
          impact?: "Low" | "Medium" | "High";
          description?: string;
        };
        if (parsed.title) setTitle(parsed.title);
        if (parsed.categoryId) setCategoryId(parsed.categoryId);
        if (parsed.impact) setImpact(parsed.impact);
        if (parsed.description) setDescription(parsed.description);
      }
    } catch {
      // ignore invalid draft
    }
  }, []);

  useEffect(() => {
    let active = true;
    apiClient
      .get<CategoryOption[]>("/categories")
      .then((res) => {
        if (!active) return;
        setCategories(res.data);
        if (res.data.length > 0) {
          setCategoryId((prev) => (prev > 0 ? prev : res.data[0].categoryId));
        }
      })
      .catch(() => {
        if (active) setError("Unable to load ticket categories.");
      });
    return () => {
      active = false;
    };
  }, []);

  const handleFilesSelected = (incoming: FileList | null) => {
    if (!incoming || incoming.length === 0) return;
    setError(null);

    const accepted: File[] = [];
    for (const file of Array.from(incoming)) {
      const ext = file.name.slice(file.name.lastIndexOf(".")).toLowerCase();
      if (!ALLOWED_EXTENSIONS.includes(ext)) {
        setError(
          `File "${file.name}" has an unsupported type. Allowed: ${ALLOWED_EXTENSIONS.join(", ")}.`
        );
        return;
      }
      if (file.size > MAX_FILE_BYTES) {
        setError(`File "${file.name}" exceeds the 5 MB size limit.`);
        return;
      }
      accepted.push(file);
    }

    setFiles((prev) => [...prev, ...accepted]);
  };

  const handleSaveDraft = () => {
    localStorage.setItem(
      DRAFT_STORAGE_KEY,
      JSON.stringify({ title, categoryId, impact, description })
    );
    setSuccessMsg("Draft saved locally.");
    setTimeout(() => setSuccessMsg(null), 2500);
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);

    if (!title.trim()) {
      setError("Ticket title is required.");
      return;
    }
    if (title.trim().length > 200) {
      setError("Title cannot exceed 200 characters.");
      return;
    }
    if (!categoryId) {
      setError("Please select a category.");
      return;
    }
    if (!description.trim()) {
      setError("Please describe your issue.");
      return;
    }

    setSubmitting(true);
    try {
      const { data: created } = await apiClient.post<TicketDetail>("/tickets", {
        title: title.trim(),
        categoryId,
        impact,
        priority: impact === "High" ? "High" : "Medium",
        description: description.trim(),
      });

      for (const file of files) {
        const formData = new FormData();
        formData.append("file", file);
        await apiClient.post(`/tickets/${created.ticketId}/attachments`, formData, {
          headers: { "Content-Type": "multipart/form-data" },
        });
      }

      localStorage.removeItem(DRAFT_STORAGE_KEY);
      setSuccessMsg(`Ticket ${created.ticketRef} created successfully! Redirecting...`);
      setTimeout(() => {
        navigate(`/tickets/${created.ticketId}`, { replace: true });
      }, 900);
    } catch (err) {
      if (axios.isAxiosError(err)) {
        const msg = (err.response?.data as { message?: string } | undefined)?.message;
        setError(msg || "Failed to submit ticket. Please verify your inputs.");
      } else {
        setError("An unexpected error occurred while submitting the ticket.");
      }
      setSubmitting(false);
    }
  };

  return (
    <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-6 space-y-6">
      <div className="max-w-3xl mx-auto space-y-6">
        <div className="flex items-center justify-between">
        <button
          type="button"
          onClick={() => navigate("/tickets")}
          className="inline-flex items-center gap-1.5 text-sm font-medium text-slate-600 hover:text-brand-navy"
        >
          <ArrowLeft className="w-4 h-4" />
          <span>Back to Dashboard</span>
        </button>
      </div>

      <div className="bg-surface border border-slate-200 rounded-xl shadow-sm p-6 sm:p-8">
        <div className="mb-6">
          <h1 className="text-xl font-bold text-brand-navy">Submit New IT Support Ticket</h1>
          <p className="mt-1 text-sm text-slate-600">
            Provide clear details and screenshots so IT Support can triage and assist quickly.
          </p>
        </div>

        {error && (
          <div
            role="alert"
            className="mb-5 flex items-start gap-2.5 rounded-lg border border-red-200 bg-red-50 p-3.5 text-sm text-red-700"
          >
            <AlertCircle className="w-4 h-4 mt-0.5 shrink-0 text-red-600" />
            <span>{error}</span>
          </div>
        )}

        {successMsg && (
          <div className="mb-5 flex items-start gap-2.5 rounded-lg border border-emerald-200 bg-emerald-50 p-3.5 text-sm text-emerald-700">
            <CheckCircle2 className="w-4 h-4 mt-0.5 shrink-0 text-emerald-600" />
            <span>{successMsg}</span>
          </div>
        )}

        <form onSubmit={handleSubmit} className="space-y-5">
          <div>
            <label htmlFor="ticket-title" className="block text-sm font-medium text-slate-700 mb-1.5">
              Title <span className="text-red-500">*</span>
            </label>
            <input
              id="ticket-title"
              type="text"
              maxLength={200}
              value={title}
              onChange={(e) => setTitle(e.target.value)}
              placeholder="e.g., Unable to connect to LDS Corporate VPN from home"
              className="block w-full rounded-lg border border-slate-300 bg-white px-3.5 py-2.5 text-sm text-slate-900 placeholder:text-slate-400 focus:border-brand-primary focus:outline-none focus:ring-2 focus:ring-brand-primary/20"
            />
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-5">
            <div>
              <label htmlFor="ticket-category" className="block text-sm font-medium text-slate-700 mb-1.5">
                Category <span className="text-red-500">*</span>
              </label>
              <select
                id="ticket-category"
                value={categoryId}
                onChange={(e) => setCategoryId(Number(e.target.value))}
                className="block w-full rounded-lg border border-slate-300 bg-white px-3.5 py-2.5 text-sm text-slate-900 focus:border-brand-primary focus:outline-none focus:ring-2 focus:ring-brand-primary/20"
              >
                {categories.map((cat) => (
                  <option key={cat.categoryId} value={cat.categoryId}>
                    {cat.name}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <span className="block text-sm font-medium text-slate-700 mb-1.5">
                Business Impact <span className="text-red-500">*</span>
              </span>
              <div className="grid grid-cols-3 gap-2">
                {(["Low", "Medium", "High"] as const).map((level) => {
                  const selected = impact === level;
                  return (
                    <button
                      key={level}
                      type="button"
                      onClick={() => setImpact(level)}
                      className={`rounded-lg border px-3 py-2 text-sm font-medium transition-colors ${
                        selected
                          ? "border-brand-primary bg-blue-50 text-brand-primary"
                          : "border-slate-300 bg-white text-slate-600 hover:bg-slate-50"
                      }`}
                    >
                      {level}
                    </button>
                  );
                })}
              </div>
            </div>
          </div>

          <div>
            <label htmlFor="ticket-description" className="block text-sm font-medium text-slate-700 mb-1.5">
              Description <span className="text-red-500">*</span>
            </label>
            <textarea
              id="ticket-description"
              rows={5}
              value={description}
              onChange={(e) => setDescription(e.target.value)}
              placeholder="Include error messages, steps to reproduce, device asset tag, or location..."
              className="block w-full rounded-lg border border-slate-300 bg-white px-3.5 py-2.5 text-sm text-slate-900 placeholder:text-slate-400 focus:border-brand-primary focus:outline-none focus:ring-2 focus:ring-brand-primary/20"
            />
          </div>

          {/* Drag-and-drop Attachments */}
          <div>
            <span className="block text-sm font-medium text-slate-700 mb-1.5">
              Attachments (Optional)
            </span>
            <div
              onDragOver={(e) => {
                e.preventDefault();
                setIsDragging(true);
              }}
              onDragLeave={() => setIsDragging(false)}
              onDrop={(e) => {
                e.preventDefault();
                setIsDragging(false);
                handleFilesSelected(e.dataTransfer.files);
              }}
              onClick={() => fileInputRef.current?.click()}
              className={`cursor-pointer rounded-xl border-2 border-dashed p-6 text-center transition-colors ${
                isDragging
                  ? "border-brand-primary bg-blue-50/60"
                  : "border-slate-300 bg-slate-50/50 hover:border-brand-primary/50 hover:bg-slate-50"
              }`}
            >
              <UploadCloud className="mx-auto h-8 w-8 text-slate-400" />
              <p className="mt-2 text-sm font-medium text-slate-700">
                Drag and drop files here, or <span className="text-brand-primary">browse</span>
              </p>
              <p className="mt-1 text-xs text-slate-500">
                Max 5 MB per file · Allowed: .png, .jpg, .pdf, .txt, .docx
              </p>
              <input
                ref={fileInputRef}
                type="file"
                multiple
                accept=".png,.jpg,.pdf,.txt,.docx"
                onChange={(e) => handleFilesSelected(e.target.files)}
                className="hidden"
              />
            </div>

            {files.length > 0 && (
              <ul className="mt-3 space-y-2">
                {files.map((file, idx) => (
                  <li
                    key={`${file.name}-${idx}`}
                    className="flex items-center justify-between rounded-lg border border-slate-200 bg-white px-3.5 py-2 text-sm"
                  >
                    <div className="flex items-center gap-2 min-w-0">
                      <Paperclip className="w-4 h-4 text-slate-400 shrink-0" />
                      <span className="truncate font-medium text-slate-700">{file.name}</span>
                      <span className="text-xs text-slate-400 shrink-0">
                        ({(file.size / 1024).toFixed(1)} KB)
                      </span>
                    </div>
                    <button
                      type="button"
                      onClick={() => setFiles((prev) => prev.filter((_, i) => i !== idx))}
                      aria-label={`Remove ${file.name}`}
                      className="text-slate-400 hover:text-red-600 p-1"
                    >
                      <Trash2 className="w-4 h-4" />
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </div>

          <div className="pt-4 border-t border-slate-100 flex flex-wrap items-center justify-between gap-3">
            <button
              type="button"
              onClick={handleSaveDraft}
              disabled={submitting}
              className="inline-flex items-center gap-1.5 rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50"
            >
              <FileText className="w-4 h-4" />
              <span>Save Draft</span>
            </button>

            <div className="flex items-center gap-3">
              <button
                type="button"
                onClick={() => navigate("/tickets")}
                disabled={submitting}
                className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50"
              >
                Cancel
              </button>
              <button
                type="submit"
                disabled={submitting}
                className="inline-flex items-center gap-2 rounded-lg bg-brand-primary px-5 py-2 text-sm font-semibold text-white shadow-sm hover:bg-brand-hover disabled:opacity-60"
              >
                {submitting ? (
                  <>
                    <Loader2 className="w-4 h-4 animate-spin" />
                    <span>Submitting...</span>
                  </>
                ) : (
                  <span>Submit Ticket</span>
                )}
              </button>
            </div>
          </div>
        </form>
      </div>
      </div>
    </div>
  );
};
