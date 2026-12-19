import asyncio
import hashlib
import json
import time
from typing import Any

from pydantic import BaseModel, Field, ValidationError

from app.agent.backend_client import BackendToolClient
from app.rag_service import RagService
from app.schemas import ToolCallRecord


class SearchKbArgs(BaseModel):
    query: str = Field(..., min_length=2, max_length=300)
    category: str | None = Field(default=None, max_length=80)


class SimilarResolvedArgs(BaseModel):
    query: str = Field(..., min_length=2, max_length=300)
    category: str | None = Field(default=None, max_length=80)


class UserRecentTicketsArgs(BaseModel):
    # Trusted requester_id and exclude_ticket_id are pinned server-side, never LLM-editable
    days: int = Field(default=30, ge=1, le=90)


class QueueStatusArgs(BaseModel):
    category: str = Field(..., min_length=2, max_length=80)


_TOOL_ARG_MODELS: dict[str, type[BaseModel]] = {
    "search_kb": SearchKbArgs,
    "get_similar_resolved_tickets": SimilarResolvedArgs,
    "get_user_recent_tickets": UserRecentTicketsArgs,
    "get_sla_status_and_team_load": QueueStatusArgs,
}


def build_tool_schemas(include_user_history: bool) -> list[dict[str, Any]]:
    schemas: list[dict[str, Any]] = [
        {
            "type": "function",
            "function": {
                "name": "search_kb",
                "description": (
                    "Search the authoritative IT Knowledge Base using Hybrid RAG. "
                    "Use when initial KB matches are weak or to rewrite the query with error codes/synonyms."
                ),
                "parameters": {
                    "type": "object",
                    "properties": {
                        "query": {"type": "string", "description": "Refined search query (2-300 chars)."},
                        "category": {"type": "string", "description": "Optional IT category filter."},
                    },
                    "required": ["query"],
                    "additionalProperties": False,
                },
            },
        },
        {
            "type": "function",
            "function": {
                "name": "get_similar_resolved_tickets",
                "description": (
                    "Look up past Resolved/Closed tickets with similar symptoms as non-authoritative precedent."
                ),
                "parameters": {
                    "type": "object",
                    "properties": {
                        "query": {"type": "string", "description": "Symptom or error code search query."},
                        "category": {"type": "string", "description": "Optional IT category filter."},
                    },
                    "required": ["query"],
                    "additionalProperties": False,
                },
            },
        },
        {
            "type": "function",
            "function": {
                "name": "get_sla_status_and_team_load",
                "description": (
                    "Check current open ticket counts, default SLA tier, and active IT Support analyst workload."
                ),
                "parameters": {
                    "type": "object",
                    "properties": {
                        "category": {"type": "string", "description": "IT category name."},
                    },
                    "required": ["category"],
                    "additionalProperties": False,
                },
            },
        },
    ]

    if include_user_history:
        schemas.append(
            {
                "type": "function",
                "function": {
                    "name": "get_user_recent_tickets",
                    "description": (
                        "Check the current requester's recent tickets to detect recurring issues or duplicates."
                    ),
                    "parameters": {
                        "type": "object",
                        "properties": {
                            "days": {
                                "type": "integer",
                                "description": "Lookback window in days (1-90).",
                                "default": 30,
                            },
                        },
                        "additionalProperties": False,
                    },
                },
            }
        )

    return schemas


def _args_hash(tool_name: str, args_dict: dict[str, Any]) -> str:
    canonical = json.dumps({"tool": tool_name, "args": args_dict}, sort_keys=True, separators=(",", ":"))
    return hashlib.sha256(canonical.encode("utf-8")).hexdigest()[:16]


def _chunk_key(chunk: dict[str, Any]) -> str:
    kb_id = str(chunk.get("kb_id") or f"KB-{int(chunk['article_id']):03d}").upper()
    section = str(chunk.get("section") or "full_body").lower()
    return f"{kb_id}::{section}"


class ToolDispatcher:
    # Stateful per-run dispatcher with Pydantic validation, deduplication, and trusted ID pinning
    def __init__(
        self,
        rag_service: RagService,
        backend_client: BackendToolClient | None,
        retrieved_chunks: dict[str, dict[str, Any]],
        rag_top_k: int = 4,
        requester_id: str | None = None,
        exclude_ticket_id: str | None = None,
    ) -> None:
        self.rag_service = rag_service
        self.backend_client = backend_client
        self.retrieved_chunks = retrieved_chunks
        self.rag_top_k = rag_top_k
        self.requester_id = requester_id
        self.exclude_ticket_id = exclude_ticket_id
        self.seen_hashes: set[str] = set()
        self.tool_calls: list[ToolCallRecord] = []
        self.similar_resolved_tickets: list[dict[str, Any]] = []
        self.recent_user_tickets: list[dict[str, Any]] = []
        self.queue_snapshot: dict[str, Any] | None = None

    @property
    def retrieved_ids(self) -> set[str]:
        return {
            str(c.get("kb_id") or f"KB-{int(c['article_id']):03d}").upper()
            for c in self.retrieved_chunks.values()
        }

    @property
    def max_similarity(self) -> float:
        return round(
            max((float(c.get("similarity_score", 0.0)) for c in self.retrieved_chunks.values()), default=0.0),
            4,
        )

    async def execute(self, step: int, tool_name: str, raw_args: str | dict[str, Any]) -> dict[str, Any]:
        t0 = time.perf_counter()
        if tool_name not in _TOOL_ARG_MODELS:
            rec = ToolCallRecord(
                step=step,
                tool_name=tool_name,
                args_summary="(unknown tool)",
                status="error",
                result_count=0,
                latency_ms=0.0,
            )
            self.tool_calls.append(rec)
            return {"status": "error", "note": f"Unknown tool '{tool_name}'."}

        # Parse JSON args safely
        try:
            parsed_raw = json.loads(raw_args) if isinstance(raw_args, str) else dict(raw_args or {})
        except Exception:
            rec = ToolCallRecord(
                step=step,
                tool_name=tool_name,
                args_summary="(invalid JSON)",
                status="error",
                result_count=0,
                latency_ms=round((time.perf_counter() - t0) * 1000, 2),
            )
            self.tool_calls.append(rec)
            return {"status": "error", "note": "Invalid JSON arguments."}

        if not isinstance(parsed_raw, dict):
            rec = ToolCallRecord(
                step=step,
                tool_name=tool_name,
                args_summary="(non-object args)",
                status="error",
                result_count=0,
                latency_ms=round((time.perf_counter() - t0) * 1000, 2),
            )
            self.tool_calls.append(rec)
            return {"status": "error", "note": "Tool arguments must be a JSON object."}

        # Strip any LLM-supplied requester_id/exclude_ticket_id before validation
        if tool_name == "get_user_recent_tickets":
            parsed_raw.pop("requester_id", None)
            parsed_raw.pop("requesterId", None)
            parsed_raw.pop("exclude_ticket_id", None)
            parsed_raw.pop("excludeTicketId", None)

        model_cls = _TOOL_ARG_MODELS[tool_name]
        try:
            validated = model_cls.model_validate(parsed_raw)
        except ValidationError as exc:
            ms = round((time.perf_counter() - t0) * 1000, 2)
            rec = ToolCallRecord(
                step=step,
                tool_name=tool_name,
                args_summary=json.dumps(parsed_raw, ensure_ascii=False)[:120],
                status="error",
                result_count=0,
                latency_ms=ms,
            )
            self.tool_calls.append(rec)
            return {"status": "error", "note": f"Invalid arguments: {exc.errors()[0].get('msg', 'validation failed')}"}

        norm_args = validated.model_dump(exclude_none=True)
        args_summary = json.dumps(norm_args, ensure_ascii=False)[:120]
        call_hash = _args_hash(tool_name, norm_args)
        if call_hash in self.seen_hashes:
            ms = round((time.perf_counter() - t0) * 1000, 2)
            rec = ToolCallRecord(
                step=step,
                tool_name=tool_name,
                args_summary=args_summary,
                status="duplicate",
                result_count=0,
                latency_ms=ms,
                cached_duplicate=True,
            )
            self.tool_calls.append(rec)
            return {"status": "duplicate", "note": "duplicate_call_skipped"}

        self.seen_hashes.add(call_hash)

        if tool_name == "search_kb":
            assert isinstance(validated, SearchKbArgs)
            q_text = validated.query if not validated.category else f"{validated.category} {validated.query}"
            hits = await asyncio.to_thread(self.rag_service.retrieve, q_text, self.rag_top_k)
            added = 0
            for chunk in hits:
                key = _chunk_key(chunk)
                existing = self.retrieved_chunks.get(key)
                if existing is None:
                    self.retrieved_chunks[key] = chunk
                    added += 1
                elif float(chunk.get("similarity_score", 0.0)) > float(existing.get("similarity_score", 0.0)):
                    self.retrieved_chunks[key] = chunk

            ms = round((time.perf_counter() - t0) * 1000, 2)
            self.tool_calls.append(
                ToolCallRecord(
                    step=step,
                    tool_name=tool_name,
                    args_summary=args_summary,
                    status="ok",
                    result_count=len(hits),
                    latency_ms=ms,
                )
            )
            return {
                "status": "ok",
                "new_chunks_added": added,
                "max_similarity": self.max_similarity,
                "hits": [
                    {
                        "kb_id": h.get("kb_id"),
                        "title": h.get("title"),
                        "section": h.get("section"),
                        "similarity_score": round(float(h.get("similarity_score", 0.0)), 3),
                    }
                    for h in hits
                ],
            }

        if tool_name == "get_user_recent_tickets":
            assert isinstance(validated, UserRecentTicketsArgs)
            if not self.requester_id:
                ms = round((time.perf_counter() - t0) * 1000, 2)
                self.tool_calls.append(
                    ToolCallRecord(
                        step=step,
                        tool_name=tool_name,
                        args_summary=args_summary,
                        status="skipped",
                        result_count=0,
                        latency_ms=ms,
                    )
                )
                return {"status": "skipped", "items": [], "note": "No requester context provided."}
            if self.backend_client is None:
                return self._backend_missing(step, tool_name, args_summary, t0)
            payload = await self.backend_client.get_user_recent_tickets(
                requester_id=self.requester_id,
                exclude_ticket_id=self.exclude_ticket_id,
                days=validated.days,
            )
            items = payload.get("items") or []
            if payload.get("status") == "ok" and items:
                seen_refs = {i.get("ticketRef") for i in self.recent_user_tickets}
                for item in items:
                    if item.get("ticketRef") not in seen_refs:
                        self.recent_user_tickets.append(item)
                        seen_refs.add(item.get("ticketRef"))
            ms = round((time.perf_counter() - t0) * 1000, 2)
            self.tool_calls.append(
                ToolCallRecord(
                    step=step,
                    tool_name=tool_name,
                    args_summary=args_summary,
                    status="ok" if payload.get("status") == "ok" else "unavailable",
                    result_count=len(items),
                    latency_ms=ms,
                )
            )
            return payload

        if tool_name == "get_similar_resolved_tickets":
            assert isinstance(validated, SimilarResolvedArgs)
            if self.backend_client is None:
                return self._backend_missing(step, tool_name, args_summary, t0)
            payload = await self.backend_client.get_similar_resolved_tickets(
                query=validated.query,
                category=validated.category,
            )
            items = payload.get("items") or []
            if payload.get("status") == "ok" and items:
                seen_refs = {i.get("ticketRef") for i in self.similar_resolved_tickets}
                for item in items:
                    if item.get("ticketRef") not in seen_refs:
                        self.similar_resolved_tickets.append(item)
                        seen_refs.add(item.get("ticketRef"))
            ms = round((time.perf_counter() - t0) * 1000, 2)
            self.tool_calls.append(
                ToolCallRecord(
                    step=step,
                    tool_name=tool_name,
                    args_summary=args_summary,
                    status="ok" if payload.get("status") == "ok" else "unavailable",
                    result_count=len(items),
                    latency_ms=ms,
                )
            )
            return payload

        assert isinstance(validated, QueueStatusArgs)
        if self.backend_client is None:
            return self._backend_missing(step, tool_name, args_summary, t0)
        payload = await self.backend_client.get_queue_status(category=validated.category)
        if payload.get("status") == "ok":
            self.queue_snapshot = {
                "category": payload.get("category", validated.category),
                "openTicketCount": int(payload.get("openTicketCount") or 0),
                "statusBreakdown": payload.get("statusBreakdown") or {},
                "defaultSlaTier": payload.get("defaultSlaTier", "Unknown"),
                "analysts": payload.get("analysts") or [],
            }
        ms = round((time.perf_counter() - t0) * 1000, 2)
        self.tool_calls.append(
            ToolCallRecord(
                step=step,
                tool_name=tool_name,
                args_summary=args_summary,
                status="ok" if payload.get("status") == "ok" else "unavailable",
                result_count=1 if payload.get("status") == "ok" else 0,
                latency_ms=ms,
            )
        )
        return payload

    def _backend_missing(
        self,
        step: int,
        tool_name: str,
        args_summary: str,
        t0: float,
    ) -> dict[str, Any]:
        ms = round((time.perf_counter() - t0) * 1000, 2)
        self.tool_calls.append(
            ToolCallRecord(
                step=step,
                tool_name=tool_name,
                args_summary=args_summary,
                status="unavailable",
                result_count=0,
                latency_ms=ms,
            )
        )
        return {"status": "unavailable", "items": [], "note": "Backend tool client is not configured."}
