import json
import math
import re
import threading
from pathlib import Path
from typing import Any

import numpy as np
from sentence_transformers import SentenceTransformer

# Preserves exact error codes, IP addresses, and hyphenated/dotted identifiers
_TOKEN_RE = re.compile(r"[a-z0-9]+(?:[._-][a-z0-9]+)*")
_SECTION_HEADER_RE = re.compile(
    r"(?im)^\s*(symptoms|prerequisites|resolution\s*steps|steps)\s*:\s*"
)


def _tokenize(text: str) -> list[str]:
    lowered = text.lower()
    tokens = _TOKEN_RE.findall(lowered)
    # Also emit individual sub-tokens for dotted/hyphenated terms so both exact and partial match
    expanded: list[str] = []
    for tok in tokens:
        expanded.append(tok)
        if "." in tok or "-" in tok or "_" in tok:
            parts = re.split(r"[._-]+", tok)
            expanded.extend(p for p in parts if p)
    return expanded


class _Bm25Index:
    # Lightweight pure-Python Okapi BM25 scorer
    def __init__(self, docs_tokens: list[list[str]], k1: float = 1.5, b: float = 0.75) -> None:
        self.k1 = k1
        self.b = b
        self.n_docs = len(docs_tokens)
        self.doc_lens = [len(t) for t in docs_tokens]
        self.avg_dl = (sum(self.doc_lens) / self.n_docs) if self.n_docs > 0 else 1.0
        self.tf: list[dict[str, int]] = []
        self.idf: dict[str, float] = {}

        df: dict[str, int] = {}
        for tokens in docs_tokens:
            counts: dict[str, int] = {}
            for tok in tokens:
                counts[tok] = counts.get(tok, 0) + 1
            self.tf.append(counts)
            for tok in counts:
                df[tok] = df.get(tok, 0) + 1

        for tok, freq in df.items():
            self.idf[tok] = math.log(1.0 + (self.n_docs - freq + 0.5) / (freq + 0.5))

    def score(self, query_tokens: list[str]) -> np.ndarray:
        if self.n_docs == 0:
            return np.empty(0, dtype=np.float32)

        scores = np.zeros(self.n_docs, dtype=np.float32)
        for q_tok in query_tokens:
            idf = self.idf.get(q_tok)
            if idf is None:
                continue
            for idx, doc_counts in enumerate(self.tf):
                tf = doc_counts.get(q_tok, 0)
                if tf == 0:
                    continue
                dl = self.doc_lens[idx]
                denom = tf + self.k1 * (1.0 - self.b + self.b * (dl / self.avg_dl))
                scores[idx] += idf * ((tf * (self.k1 + 1.0)) / denom)
        return scores


def _chunk_article(article: dict[str, Any]) -> list[dict[str, Any]]:
    article_id = int(article["article_id"])
    kb_id = f"KB-{article_id:03d}"
    title = str(article["title"]).strip()
    category = str(article["category"]).strip()
    body = str(article["body"]).strip()

    matches = list(_SECTION_HEADER_RE.finditer(body))
    chunks: list[dict[str, Any]] = []

    if matches:
        for i, match in enumerate(matches):
            raw_label = match.group(1).lower().replace(" ", "_")
            section = "resolution_steps" if "step" in raw_label else raw_label
            start = match.end()
            end = matches[i + 1].start() if i + 1 < len(matches) else len(body)
            content = body[start:end].strip()
            if content:
                chunks.append(
                    {
                        "article_id": article_id,
                        "kb_id": kb_id,
                        "title": title,
                        "category": category,
                        "section": section,
                        "excerpt": content,
                    }
                )

    if not chunks:
        chunks.append(
            {
                "article_id": article_id,
                "kb_id": kb_id,
                "title": title,
                "category": category,
                "section": "full_body",
                "excerpt": body,
            }
        )

    return chunks


class RagService:
    # In-memory hybrid dense + BM25 RAG service with RRF fusion and atomic reindexing
    def __init__(
        self,
        kb_path: Path,
        model_name: str = "all-MiniLM-L6-v2",
        rrf_k: int = 60,
    ) -> None:
        self.kb_path = kb_path
        self.model_name = model_name
        self.rrf_k = rrf_k
        self._lock = threading.Lock()
        self.articles: list[dict[str, Any]] = []
        self.chunks: list[dict[str, Any]] = []
        self.embeddings: np.ndarray | None = None
        self.bm25: _Bm25Index | None = None
        self.model: SentenceTransformer | None = None

    def load(self) -> None:
        with self.kb_path.open("r", encoding="utf-8") as f:
            articles = json.load(f)

        self.model = SentenceTransformer(self.model_name)
        self._build_index(articles)

    def reindex(self, articles: list[dict[str, Any]]) -> tuple[int, int]:
        # Keep only Published articles during dynamic sync
        published = [
            a
            for a in articles
            if str(a.get("status", "")).lower() == "published" or a.get("is_published") is True
        ]
        return self._build_index(published)

    def _build_index(self, articles: list[dict[str, Any]]) -> tuple[int, int]:
        if self.model is None:
            self.model = SentenceTransformer(self.model_name)

        chunks: list[dict[str, Any]] = []
        for article in articles:
            chunks.extend(_chunk_article(article))

        if chunks:
            corpus = [
                f"{c['title']}\nCategory: {c['category']}\nSection: {c['section']}\n{c['excerpt']}"
                for c in chunks
            ]
            raw_emb = self.model.encode(
                corpus,
                convert_to_numpy=True,
                normalize_embeddings=True,
            )
            norms = np.linalg.norm(raw_emb, axis=1, keepdims=True)
            norms = np.where(norms == 0, 1.0, norms)
            embeddings = (raw_emb / norms).astype(np.float32)
            bm25 = _Bm25Index([_tokenize(text) for text in corpus])
        else:
            embeddings = np.empty((0, 384), dtype=np.float32)
            bm25 = _Bm25Index([])

        with self._lock:
            self.articles = list(articles)
            self.chunks = chunks
            self.embeddings = embeddings
            self.bm25 = bm25

        return len(self.articles), len(self.chunks)

    @property
    def article_count(self) -> int:
        with self._lock:
            return len(self.articles)

    @property
    def chunk_count(self) -> int:
        with self._lock:
            return len(self.chunks)

    def retrieve(self, query_text: str, top_k: int = 4) -> list[dict[str, Any]]:
        if self.model is None:
            raise RuntimeError("RagService has not been loaded.")

        with self._lock:
            chunks = self.chunks
            embeddings = self.embeddings
            bm25 = self.bm25

        if not chunks or embeddings is None or bm25 is None or len(chunks) == 0:
            return []

        query_vec = self.model.encode(
            query_text,
            convert_to_numpy=True,
            normalize_embeddings=True,
        )
        q_norm = float(np.linalg.norm(query_vec))
        if q_norm > 0:
            query_vec = query_vec / q_norm

        # Dense cosine similarity and lexical BM25 scores over chunks
        dense_scores = np.dot(embeddings, query_vec)
        bm25_scores = bm25.score(_tokenize(query_text))

        dense_order = np.argsort(dense_scores)[::-1]
        bm25_order = np.argsort(bm25_scores)[::-1]

        dense_ranks = {int(idx): rank for rank, idx in enumerate(dense_order, start=1)}
        bm25_ranks = {int(idx): rank for rank, idx in enumerate(bm25_order, start=1)}

        # Reciprocal Rank Fusion while preserving true dense similarity per chunk
        fused: list[tuple[int, float, float]] = []
        for idx in range(len(chunks)):
            rrf_score = (1.0 / (self.rrf_k + dense_ranks[idx])) + (
                1.0 / (self.rrf_k + bm25_ranks[idx])
            )
            true_sim = float(np.clip(dense_scores[idx], 0.0, 1.0))
            fused.append((idx, rrf_score, true_sim))

        fused.sort(key=lambda item: (item[1], item[2]), reverse=True)

        # Deduplicate by article_id keeping the top-ranked chunk per article
        results: list[dict[str, Any]] = []
        seen_articles: set[int] = set()
        for idx, rrf_score, true_sim in fused:
            chunk = chunks[idx]
            art_id = chunk["article_id"]
            if art_id in seen_articles:
                continue
            seen_articles.add(art_id)
            results.append(
                {
                    "article_id": art_id,
                    "kb_id": chunk["kb_id"],
                    "title": chunk["title"],
                    "category": chunk["category"],
                    "section": chunk["section"],
                    "excerpt": chunk["excerpt"],
                    "body": chunk["excerpt"],
                    "retrieval_rank": len(results) + 1,
                    "similarity_score": round(true_sim, 5),
                    "rrf_score": round(rrf_score, 6),
                }
            )
            if len(results) >= top_k:
                break

        return results
