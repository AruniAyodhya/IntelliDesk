import React, { useCallback, useEffect, useState } from "react";
import {
  AlertCircle,
  CheckCircle2,
  Loader2,
  Plus,
  Search,
  Send,
} from "lucide-react";
import axios from "axios";
import apiClient from "../../api/apiClient";
import { useAuth } from "../../context/AuthContext";
import type { CategoryOption, KnowledgeArticleItem } from "../../types/ticket";

export const KBManager: React.FC = () => {
  const { user } = useAuth();
  const isSupportOrAdmin = user?.role === "IT_Support" || user?.role === "Admin";
  const isAdmin = user?.role === "Admin";

  const [articles, setArticles] = useState<KnowledgeArticleItem[]>([]);
  const [categories, setCategories] = useState<CategoryOption[]>([]);
  const [keyword, setKeyword] = useState("");
  const [categoryFilter, setCategoryFilter] = useState<string>("");
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [bannerMsg, setBannerMsg] = useState<string | null>(null);

  // Create Draft Modal
  const [createOpen, setCreateOpen] = useState(false);
  const [newTitle, setNewTitle] = useState("");
  const [newCategoryId, setNewCategoryId] = useState<number>(0);
  const [newBody, setNewBody] = useState("");
  const [submitting, setSubmitting] = useState(false);

  // View Article Modal
  const [selectedArticle, setSelectedArticle] = useState<KnowledgeArticleItem | null>(null);

  const fetchArticles = useCallback(async () => {
    setLoading(true);
    try {
      const [artRes, catRes] = await Promise.all([
        apiClient.get<KnowledgeArticleItem[]>("/knowledge", {
          params: {
            keyword: keyword.trim() || undefined,
            categoryId: categoryFilter ? Number(categoryFilter) : undefined,
          },
        }),
        apiClient.get<CategoryOption[]>("/categories"),
      ]);
      setArticles(artRes.data);
      setCategories(catRes.data);
      if (catRes.data.length > 0 && newCategoryId === 0) {
        setNewCategoryId(catRes.data[0].categoryId);
      }
      setError(null);
    } catch {
      setError("Unable to load knowledge base articles.");
    } finally {
      setLoading(false);
    }
  }, [keyword, categoryFilter, newCategoryId]);

  useEffect(() => {
    const timer = setTimeout(() => {
      fetchArticles();
    }, 200);
    return () => clearTimeout(timer);
  }, [fetchArticles]);

  const handleCreateDraft = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!newTitle.trim() || !newBody.trim() || !newCategoryId) return;
    setSubmitting(true);
    setError(null);
    try {
      await apiClient.post("/knowledge", {
        title: newTitle.trim(),
        body: newBody.trim(),
        categoryId: newCategoryId,
      });
      setNewTitle("");
      setNewBody("");
      setCreateOpen(false);
      setBannerMsg("Draft knowledge article created.");
      setTimeout(() => setBannerMsg(null), 3000);
      await fetchArticles();
    } catch (err) {
      if (axios.isAxiosError(err)) {
        const msg = (err.response?.data as { message?: string } | undefined)?.message;
        setError(msg || "Failed to create article.");
      }
    } finally {
      setSubmitting(false);
    }
  };

  const handlePublish = async (articleId: number) => {
    setError(null);
    try {
      await apiClient.patch(`/knowledge/${articleId}/publish`);
      setBannerMsg("Article published and now visible to all employees.");
      setTimeout(() => setBannerMsg(null), 3000);
      await fetchArticles();
    } catch (err) {
      if (axios.isAxiosError(err)) {
        const msg = (err.response?.data as { message?: string } | undefined)?.message;
        setError(msg || "Failed to publish article.");
      }
    }
  };

  return (
    <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-6 space-y-6">
      {/* Page Header */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-[#1E3A8A]">Knowledge Base</h1>
          <p className="mt-1 text-sm text-slate-500">
            {isSupportOrAdmin
              ? "Manage IT troubleshooting guides, draft new articles, and publish approved content."
              : "Search published IT troubleshooting guides and self-service instructions."}
          </p>
        </div>

        {isSupportOrAdmin && (
          <button
            type="button"
            onClick={() => setCreateOpen(true)}
            className="inline-flex items-center gap-2 rounded-lg bg-brand-primary px-4 py-2.5 text-sm font-semibold text-white shadow-sm hover:bg-brand-hover shrink-0"
          >
            <Plus className="w-4 h-4" />
            <span>Create Article</span>
          </button>
        )}
      </div>

      {/* Filters */}
      <div className="flex flex-col sm:flex-row gap-3">
        <div className="relative flex-1">
          <Search className="w-4 h-4 text-slate-400 absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none" />
          <input
            type="text"
            value={keyword}
            onChange={(e) => setKeyword(e.target.value)}
            placeholder="Search articles by keyword..."
            className="w-full rounded-lg border border-slate-300 bg-white pl-9 pr-3 py-2 text-sm text-slate-900 placeholder:text-slate-400 focus:border-brand-primary focus:outline-none focus:ring-2 focus:ring-brand-primary/20"
          />
        </div>
        <select
          value={categoryFilter}
          onChange={(e) => setCategoryFilter(e.target.value)}
          className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm text-slate-900 sm:w-64"
        >
          <option value="">All Categories</option>
          {categories.map((c) => (
            <option key={c.categoryId} value={c.categoryId}>
              {c.name}
            </option>
          ))}
        </select>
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

      {/* Articles Table */}
      <div className="bg-surface border border-slate-200 rounded-xl shadow-sm overflow-hidden">
        {loading ? (
          <div className="p-12 flex items-center justify-center text-slate-500 gap-2 text-sm">
            <Loader2 className="w-5 h-5 animate-spin text-brand-primary" />
            <span>Loading articles...</span>
          </div>
        ) : articles.length === 0 ? (
          <div className="p-12 text-center text-sm text-slate-500">
            No knowledge articles found.
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-slate-200 text-sm">
              <thead className="bg-slate-50 text-xs font-semibold uppercase tracking-wider text-slate-500">
                <tr>
                  <th className="px-5 py-3.5 text-left">ID</th>
                  <th className="px-5 py-3.5 text-left">Title</th>
                  <th className="px-5 py-3.5 text-left">Category</th>
                  <th className="px-5 py-3.5 text-left">Author</th>
                  <th className="px-5 py-3.5 text-left">Status</th>
                  <th className="px-5 py-3.5 text-right">Actions</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100 bg-white">
                {articles.map((art) => (
                  <tr key={art.articleId} className="hover:bg-slate-50/80 transition-colors">
                    <td className="px-5 py-3.5 align-middle font-mono text-xs text-slate-500">
                      #{art.articleId}
                    </td>
                    <td className="px-5 py-3.5 align-middle font-medium text-slate-800">
                      <button
                        type="button"
                        onClick={() => setSelectedArticle(art)}
                        className="text-left hover:text-brand-primary transition-colors"
                      >
                        {art.title}
                      </button>
                    </td>
                    <td className="px-5 py-3.5 align-middle text-xs text-slate-600">{art.categoryName}</td>
                    <td className="px-5 py-3.5 align-middle text-xs text-slate-600">{art.authorName}</td>
                    <td className="px-5 py-3.5 align-middle">
                      <span
                        className={`inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-medium border ${
                          art.status === "Published"
                            ? "bg-emerald-50 text-emerald-700 border-emerald-200"
                            : "bg-amber-50 text-amber-700 border-amber-200"
                        }`}
                      >
                        {art.status}
                      </span>
                    </td>
                    <td className="px-5 py-3.5 align-middle text-right whitespace-nowrap space-x-2">
                      <button
                        type="button"
                        onClick={() => setSelectedArticle(art)}
                        className="text-xs font-semibold text-brand-primary hover:underline"
                      >
                        View
                      </button>
                      {isAdmin && art.status !== "Published" && (
                        <button
                          type="button"
                          onClick={() => handlePublish(art.articleId)}
                          className="inline-flex items-center gap-1 rounded-md bg-emerald-600 px-2.5 py-1 text-xs font-semibold text-white hover:bg-emerald-700"
                        >
                          <Send className="w-3 h-3" />
                          <span>Publish</span>
                        </button>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {/* Create Draft Modal */}
      {createOpen && (
        <div className="fixed inset-0 z-50 bg-slate-900/40 flex items-center justify-center p-4">
          <div className="bg-surface border border-slate-200 rounded-xl shadow-xl max-w-lg w-full p-6">
            <h2 className="text-lg font-bold text-brand-navy mb-4">Create Draft Knowledge Article</h2>
            <form onSubmit={handleCreateDraft} className="space-y-4">
              <div>
                <label className="block text-sm font-medium text-slate-700 mb-1">Title</label>
                <input
                  type="text"
                  required
                  maxLength={250}
                  value={newTitle}
                  onChange={(e) => setNewTitle(e.target.value)}
                  className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>
              <div>
                <label className="block text-sm font-medium text-slate-700 mb-1">Category</label>
                <select
                  value={newCategoryId}
                  onChange={(e) => setNewCategoryId(Number(e.target.value))}
                  className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                >
                  {categories.map((c) => (
                    <option key={c.categoryId} value={c.categoryId}>
                      {c.name}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label className="block text-sm font-medium text-slate-700 mb-1">
                  Troubleshooting Steps
                </label>
                <textarea
                  rows={5}
                  required
                  value={newBody}
                  onChange={(e) => setNewBody(e.target.value)}
                  className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>
              <div className="flex justify-end gap-2 pt-2">
                <button
                  type="button"
                  onClick={() => setCreateOpen(false)}
                  className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50"
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  disabled={submitting}
                  className="rounded-lg bg-brand-primary px-4 py-2 text-sm font-semibold text-white hover:bg-brand-hover disabled:opacity-60"
                >
                  {submitting ? "Saving..." : "Save Draft"}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* View Article Modal */}
      {selectedArticle && (
        <div className="fixed inset-0 z-50 bg-slate-900/40 flex items-center justify-center p-4">
          <div className="bg-surface border border-slate-200 rounded-xl shadow-xl max-w-xl w-full p-6">
            <div className="flex items-center justify-between gap-2">
              <span className="text-xs font-semibold text-brand-primary bg-blue-50 px-2.5 py-0.5 rounded-full">
                {selectedArticle.categoryName}
              </span>
              <span className="text-xs text-slate-500">Status: {selectedArticle.status}</span>
            </div>
            <h3 className="mt-2 text-lg font-bold text-brand-navy">{selectedArticle.title}</h3>
            <div className="mt-3 text-sm text-slate-700 whitespace-pre-line leading-relaxed max-h-80 overflow-y-auto">
              {selectedArticle.body}
            </div>
            <div className="mt-5 flex justify-end">
              <button
                type="button"
                onClick={() => setSelectedArticle(null)}
                className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50"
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
