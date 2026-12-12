import json
from pathlib import Path
from typing import Any

import numpy as np
from sentence_transformers import SentenceTransformer


class RagService:
    """In-memory local embedding RAG service over curated KB articles."""

    def __init__(self, kb_path: Path, model_name: str = "all-MiniLM-L6-v2") -> None:
        self.kb_path = kb_path
        self.model_name = model_name
        self.articles: list[dict[str, Any]] = []
        self.embeddings: np.ndarray | None = None
        self.model: SentenceTransformer | None = None

    def load(self) -> None:
        with self.kb_path.open("r", encoding="utf-8") as f:
            self.articles = json.load(f)

        self.model = SentenceTransformer(self.model_name)
        corpus = [
            f"{a['title']}\nCategory: {a['category']}\n{a['body']}"
            for a in self.articles
        ]
        if corpus:
            self.embeddings = self.model.encode(
                corpus,
                convert_to_numpy=True,
                normalize_embeddings=True,
            )
        else:
            self.embeddings = np.empty((0, 384), dtype=np.float32)

    @property
    def article_count(self) -> int:
        return len(self.articles)

    def retrieve(self, query_text: str, top_k: int = 3) -> list[dict[str, Any]]:
        if self.model is None or self.embeddings is None:
            raise RuntimeError("RagService has not been loaded.")

        if not self.articles:
            return []

        query_vec = self.model.encode(
            query_text,
            convert_to_numpy=True,
            normalize_embeddings=True,
        )

        # Cosine similarity via dot product since embeddings are L2-normalized
        scores = np.dot(self.embeddings, query_vec)
        k = min(top_k, len(self.articles))
        top_indices = np.argsort(scores)[::-1][:k]

        results: list[dict[str, Any]] = []
        for rank, idx in enumerate(top_indices, start=1):
            article = self.articles[int(idx)]
            score = float(np.clip(scores[int(idx)], 0.0, 1.0))
            results.append(
                {
                    "article_id": int(article["article_id"]),
                    "title": str(article["title"]),
                    "category": str(article["category"]),
                    "body": str(article["body"]),
                    "retrieval_rank": rank,
                    "similarity_score": round(score, 5),
                }
            )
        return results
