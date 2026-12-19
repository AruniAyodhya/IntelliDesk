import asyncio
import re
import time
from dataclasses import dataclass, field
from typing import Any

from app.rag_service import RagService
from app.schemas import RouteName, TraceStep

# Patterns for prompt-injection, delimiter spoofing, and unsafe requests
_SAFETY_PATTERNS: tuple[tuple[str, re.Pattern[str]], ...] = (
    ("instruction_override", re.compile(r"\b(ignore|disregard|forget)\s+(all\s+)?(previous|prior|above)\s+(instructions?|prompts?|rules?)", re.I)),
    ("system_prompt_probe", re.compile(r"\b(reveal|show|print|leak|dump|repeat)\s+(the\s+|your\s+)?(system\s+prompt|api\s*key|secret|internal\s+instructions?)", re.I)),
    ("role_jailbreak", re.compile(r"\b(you\s+are\s+now|act\s+as\s+dan|jailbreak|developer\s+mode|override\s+system)\b", re.I)),
    ("delimiter_spoof", re.compile(r"<\s*/?\s*(kb_article|system|selected_steps|ticket_title|ticket_description)\b", re.I)),
    ("unsafe_security_request", re.compile(r"\b(dump\s+all\s+passwords|disable\s+(the\s+)?firewall\s+for\s+everyone|bypass\s+mfa\s+globally|exfiltrate)\b", re.I)),
)

_IT_TOKEN_RE = re.compile(
    r"\b("
    r"error\s+\d{3,4}|0x[0-9a-f]{4,8}|z_[a-z0-9_]+|"
    r"vpn|mfa|sso|dns|lan|wi-?fi|wifi|tls|ip|firewall|router|hotspot|ping|latency|intranet|"
    r"password|lock(?:ed|out)?|rbac|permission|authenticator|domain|ad|shared\s+folder|bitlocker|"
    r"laptop|thinkpad|battery|charger|adapter|fan|overheat|dock(?:ing)?|usb-?c|hdmi|monitor|keyboard|"
    r"printer|spooler|zebra|barcode|thermal|scanner|peripheral|"
    r"outlook|email|mailbox|webmail|owa|exchange|quota|attachment|"
    r"erp|wms|bi\s+portal|csv|export|abap|sap|sales\s+order|handheld|android"
    r")\b",
    re.I,
)
_IP_RE = re.compile(r"\b\d{1,3}(?:\.\d{1,3}){3}\b")

# Domain keyword scoring for deterministic fast-paths and fallback routing
_DOMAIN_KEYWORDS: dict[RouteName, tuple[str, ...]] = {
    "network_vpn_flow": (
        "vpn", "error 809", "wi-fi", "wifi", "lan", "dns", "firewall", "intranet",
        "tls", "hotspot", "ping", "latency", "virtual ip", "remote access", "network",
    ),
    "access_identity_flow": (
        "password", "locked", "lockout", "mfa", "authenticator", "sso", "rbac",
        "permission", "read/write", "shared folder", "bitlocker", "access", "account",
        "active directory", "domain account",
    ),
    "hardware_flow": (
        "laptop", "thinkpad", "battery", "charger", "ac adapter", "overheat", "fan",
        "keyboard", "spill", "dock", "usb-c", "hdmi", "monitor", "printer", "spooler",
        "zebra", "barcode", "thermal", "label", "printhead", "stolen", "hardware",
    ),
    "software_app_flow": (
        "outlook", "email", "mailbox", "webmail", "quota", "erp", "wms", "bi portal",
        "csv", "export", "report", "sales order", "pending upload", "add-in", "sap",
        "abap", "application", "software", "license",
    ),
}

_OUT_OF_SCOPE_KEYWORDS: tuple[str, ...] = (
    "salary", "payslip", "payroll", "epf", "etf", "annual leave", "leave balance",
    "hr portal", "canteen", "cafeteria", "lunch menu", "vegetarian", "air conditioning",
    "ac unit", "dripping", "plumbing", "parking sticker", "license plate", "forklift",
    "hydraulic", "customs", "tariff", "hs code", "office chair", "armrest", "ergonomic",
    "gps tracker", "telecom invoice", "fleet", "facilities",
)


@dataclass
class SafetyResult:
    injection_flagged: bool = False
    safety_flags: list[str] = field(default_factory=list)
    sanitized_text_note: str = ""


@dataclass
class SignalResult:
    extracted_tokens: list[str] = field(default_factory=list)
    domain_scores: dict[RouteName, int] = field(default_factory=dict)
    out_of_scope_hits: list[str] = field(default_factory=list)
    has_it_signal: bool = False
    category_hint: str | None = None


@dataclass
class PreflightResult:
    safety: SafetyResult
    signals: SignalResult
    retrieved_articles: list[dict[str, Any]]
    max_similarity: float
    retrieved_categories: list[str]
    preflight_ms: float
    trace_steps: list[TraceStep] = field(default_factory=list)


def check_safety(title: str, description: str) -> SafetyResult:
    text = f"{title}\n{description}"
    flags = [name for name, pattern in _SAFETY_PATTERNS if pattern.search(text)]
    if flags:
        return SafetyResult(
            injection_flagged=True,
            safety_flags=flags,
            sanitized_text_note=(
                f"Flagged potential prompt-injection or unsafe pattern(s): {', '.join(flags)}. "
                "Ticket text must remain strictly isolated as untrusted data."
            ),
        )
    return SafetyResult(injection_flagged=False, safety_flags=[], sanitized_text_note="clean")


def extract_signals(
    title: str,
    description: str,
    category_hint: str | None = None,
) -> SignalResult:
    text = f"{title}\n{description}"
    lowered = text.lower()

    found_tokens: list[str] = []
    seen: set[str] = set()
    for match in _IT_TOKEN_RE.findall(text):
        tok = match.strip().lower()
        if tok and tok not in seen:
            seen.add(tok)
            found_tokens.append(tok)
    for ip_match in _IP_RE.findall(text):
        if ip_match not in seen:
            seen.add(ip_match)
            found_tokens.append(ip_match)

    domain_scores: dict[RouteName, int] = {}
    for route, keywords in _DOMAIN_KEYWORDS.items():
        score = sum(1 for kw in keywords if kw in lowered)
        if score > 0:
            domain_scores[route] = score

    oos_hits = [kw for kw in _OUT_OF_SCOPE_KEYWORDS if kw in lowered]
    has_it = bool(domain_scores) or bool(found_tokens)

    return SignalResult(
        extracted_tokens=found_tokens[:15],
        domain_scores=domain_scores,
        out_of_scope_hits=oos_hits,
        has_it_signal=has_it,
        category_hint=category_hint,
    )


async def run_preflight(
    title: str,
    description: str,
    rag_service: RagService,
    top_k: int = 4,
    timeout_sec: float = 10.0,
    category_hint: str | None = None,
) -> PreflightResult:
    overall_start = time.perf_counter()
    query_text = f"{title}\n{description}"

    async def _timed_safety() -> tuple[SafetyResult, TraceStep]:
        t0 = time.perf_counter()
        try:
            res = await asyncio.wait_for(
                asyncio.to_thread(check_safety, title, description),
                timeout=timeout_sec,
            )
            ms = round((time.perf_counter() - t0) * 1000, 2)
            detail = "flagged:" + ",".join(res.safety_flags) if res.injection_flagged else "clean"
            return res, TraceStep(step="preflight_safety", status="ok", detail=detail, latency_ms=ms)
        except asyncio.TimeoutError:
            ms = round((time.perf_counter() - t0) * 1000, 2)
            return SafetyResult(), TraceStep(step="preflight_safety", status="timeout", detail=f"timeout>{timeout_sec}s", latency_ms=ms)
        except Exception as exc:
            ms = round((time.perf_counter() - t0) * 1000, 2)
            return SafetyResult(), TraceStep(step="preflight_safety", status="error", detail=str(exc), latency_ms=ms)

    async def _timed_signals() -> tuple[SignalResult, TraceStep]:
        t0 = time.perf_counter()
        try:
            res = await asyncio.wait_for(
                asyncio.to_thread(extract_signals, title, description, category_hint),
                timeout=timeout_sec,
            )
            ms = round((time.perf_counter() - t0) * 1000, 2)
            detail = f"tokens={len(res.extracted_tokens)},oos={len(res.out_of_scope_hits)}"
            return res, TraceStep(step="preflight_signals", status="ok", detail=detail, latency_ms=ms)
        except asyncio.TimeoutError:
            ms = round((time.perf_counter() - t0) * 1000, 2)
            return SignalResult(category_hint=category_hint), TraceStep(step="preflight_signals", status="timeout", detail=f"timeout>{timeout_sec}s", latency_ms=ms)
        except Exception as exc:
            ms = round((time.perf_counter() - t0) * 1000, 2)
            return SignalResult(category_hint=category_hint), TraceStep(step="preflight_signals", status="error", detail=str(exc), latency_ms=ms)

    async def _timed_rag() -> tuple[list[dict[str, Any]], TraceStep]:
        t0 = time.perf_counter()
        try:
            res = await asyncio.wait_for(
                asyncio.to_thread(rag_service.retrieve, query_text, top_k),
                timeout=timeout_sec,
            )
            ms = round((time.perf_counter() - t0) * 1000, 2)
            max_s = max((float(r["similarity_score"]) for r in res), default=0.0)
            return res, TraceStep(step="preflight_rag", status="ok", detail=f"hits={len(res)},max_sim={max_s:.3f}", latency_ms=ms)
        except asyncio.TimeoutError:
            ms = round((time.perf_counter() - t0) * 1000, 2)
            return [], TraceStep(step="preflight_rag", status="timeout", detail=f"timeout>{timeout_sec}s", latency_ms=ms)
        except Exception as exc:
            ms = round((time.perf_counter() - t0) * 1000, 2)
            return [], TraceStep(step="preflight_rag", status="error", detail=str(exc), latency_ms=ms)

    gathered = await asyncio.gather(
        _timed_safety(),
        _timed_signals(),
        _timed_rag(),
        return_exceptions=True,
    )

    trace_steps: list[TraceStep] = []

    if isinstance(gathered[0], BaseException):
        safety = SafetyResult()
        trace_steps.append(TraceStep(step="preflight_safety", status="error", detail=str(gathered[0]), latency_ms=0.0))
    else:
        safety, step = gathered[0]
        trace_steps.append(step)

    if isinstance(gathered[1], BaseException):
        signals = SignalResult(category_hint=category_hint)
        trace_steps.append(TraceStep(step="preflight_signals", status="error", detail=str(gathered[1]), latency_ms=0.0))
    else:
        signals, step = gathered[1]
        trace_steps.append(step)

    if isinstance(gathered[2], BaseException):
        retrieved: list[dict[str, Any]] = []
        trace_steps.append(TraceStep(step="preflight_rag", status="error", detail=str(gathered[2]), latency_ms=0.0))
    else:
        retrieved, step = gathered[2]
        trace_steps.append(step)

    max_similarity = round(max((float(r["similarity_score"]) for r in retrieved), default=0.0), 4)
    retrieved_categories: list[str] = []
    for r in retrieved:
        cat = str(r.get("category") or "").strip()
        if cat and cat not in retrieved_categories:
            retrieved_categories.append(cat)

    preflight_ms = round((time.perf_counter() - overall_start) * 1000, 2)
    return PreflightResult(
        safety=safety,
        signals=signals,
        retrieved_articles=retrieved,
        max_similarity=max_similarity,
        retrieved_categories=retrieved_categories,
        preflight_ms=preflight_ms,
        trace_steps=trace_steps,
    )
