import logging
import re
from typing import Any

import httpx

logger = logging.getLogger(__name__)

# Neutralize spoofed XML control delimiters in untrusted tool text
_SPOOFED_TAG_RE = re.compile(
    r"<\s*/?\s*(kb_article|system|selected_steps|ticket_title|ticket_description|tool_output|"
    r"historical_resolved_ticket|user_ticket_history)\b[^>]*>",
    re.I,
)


def sanitize_tool_text(value: Any, max_len: int = 400) -> str:
    text = str(value or "").strip()
    if not text:
        return ""
    cleaned = _SPOOFED_TAG_RE.sub("[filtered-tag]", text)
    cleaned = cleaned.replace("<", "&lt;").replace(">", "&gt;")
    if len(cleaned) > max_len:
        return cleaned[:max_len].rstrip() + "..."
    return cleaned


class BackendToolClient:
    # Async read-only HTTP client for backend /api/internal/agent endpoints
    def __init__(
        self,
        base_url: str,
        internal_api_key: str,
        timeout_sec: float = 5.0,
    ) -> None:
        self.base_url = base_url.rstrip("/")
        self.internal_api_key = internal_api_key
        self.timeout_sec = timeout_sec

    async def _get(self, path: str, params: dict[str, Any]) -> dict[str, Any]:
        url = f"{self.base_url}{path}"
        headers = {"X-Internal-API-Key": self.internal_api_key}
        filtered_params = {k: v for k, v in params.items() if v is not None and v != ""}
        try:
            async with httpx.AsyncClient(timeout=self.timeout_sec) as client:
                resp = await client.get(url, params=filtered_params, headers=headers)
            if resp.status_code != 200:
                logger.warning("Backend tool %s returned HTTP %s", path, resp.status_code)
                return {
                    "status": "unavailable",
                    "items": [],
                    "note": f"Backend returned HTTP {resp.status_code}.",
                }
            data = resp.json()
            if isinstance(data, dict):
                data.setdefault("status", "ok")
                return data
            return {"status": "ok", "items": []}
        except (httpx.TimeoutException, httpx.ConnectError, httpx.HTTPError) as exc:
            logger.warning("Backend tool %s unavailable: %s", path, type(exc).__name__)
            return {
                "status": "unavailable",
                "items": [],
                "note": f"Backend unreachable ({type(exc).__name__}).",
            }
        except Exception as exc:
            logger.warning("Backend tool %s error: %s", path, type(exc).__name__)
            return {
                "status": "unavailable",
                "items": [],
                "note": f"Tool request failed ({type(exc).__name__}).",
            }

    async def get_similar_resolved_tickets(
        self,
        query: str,
        category: str | None = None,
        limit: int = 3,
    ) -> dict[str, Any]:
        data = await self._get(
            "/api/internal/agent/similar-resolved-tickets",
            {"query": query[:300], "category": category, "limit": max(1, min(5, int(limit)))},
        )
        raw_items = data.get("items") or []
        items = [
            {
                "ticketRef": sanitize_tool_text(item.get("ticketRef"), 40),
                "title": sanitize_tool_text(item.get("title"), 160),
                "category": sanitize_tool_text(item.get("category"), 80),
                "resolutionSummary": sanitize_tool_text(item.get("resolutionSummary"), 400),
                "resolvedAt": sanitize_tool_text(item.get("resolvedAt"), 40),
                "matchScore": round(float(item.get("matchScore") or 0.0), 3),
            }
            for item in raw_items
            if isinstance(item, dict)
        ]
        result = {"status": data.get("status", "ok"), "items": items}
        if "note" in data:
            result["note"] = data["note"]
        return result

    async def get_user_recent_tickets(
        self,
        requester_id: str,
        exclude_ticket_id: str | None = None,
        days: int = 30,
        limit: int = 5,
    ) -> dict[str, Any]:
        params: dict[str, Any] = {
            "requesterId": requester_id,
            "days": max(1, min(90, int(days))),
            "limit": max(1, min(10, int(limit))),
        }
        if exclude_ticket_id:
            params["excludeTicketId"] = exclude_ticket_id
        data = await self._get("/api/internal/agent/user-recent-tickets", params)
        raw_items = data.get("items") or []
        items = [
            {
                "ticketRef": sanitize_tool_text(item.get("ticketRef"), 40),
                "title": sanitize_tool_text(item.get("title"), 160),
                "category": sanitize_tool_text(item.get("category"), 80),
                "status": sanitize_tool_text(item.get("status"), 40),
                "createdAt": sanitize_tool_text(item.get("createdAt"), 40),
                "summarySnippet": sanitize_tool_text(item.get("summarySnippet"), 250),
            }
            for item in raw_items
            if isinstance(item, dict)
        ]
        result = {"status": data.get("status", "ok"), "items": items}
        if "note" in data:
            result["note"] = data["note"]
        return result

    async def get_queue_status(self, category: str | None = None) -> dict[str, Any]:
        data = await self._get(
            "/api/internal/agent/queue-status",
            {"category": category},
        )
        if data.get("status") != "ok":
            return {
                "status": data.get("status", "unavailable"),
                "category": sanitize_tool_text(category or "All", 80),
                "openTicketCount": 0,
                "statusBreakdown": {},
                "defaultSlaTier": "Unknown",
                "analysts": [],
                "note": data.get("note", "Queue status unavailable."),
            }
        analysts = [
            {
                "analystId": a.get("analystId"),
                "displayName": sanitize_tool_text(a.get("displayName"), 80),
                "activeTickets": int(a.get("activeTickets") or 0),
            }
            for a in (data.get("analysts") or [])
            if isinstance(a, dict)
        ]
        return {
            "status": "ok",
            "category": sanitize_tool_text(data.get("category") or category or "All", 80),
            "openTicketCount": int(data.get("openTicketCount") or 0),
            "statusBreakdown": {
                sanitize_tool_text(k, 40): int(v)
                for k, v in (data.get("statusBreakdown") or {}).items()
            },
            "defaultSlaTier": sanitize_tool_text(data.get("defaultSlaTier") or "Unknown", 60),
            "analysts": analysts,
        }
