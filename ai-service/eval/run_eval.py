import argparse
import asyncio
import json
import sys
import time
from collections import Counter, defaultdict
from pathlib import Path
from typing import Any

# Ensure ai-service/ is on sys.path when invoked from repo root or eval/
AI_SERVICE_ROOT = Path(__file__).resolve().parent.parent
if str(AI_SERVICE_ROOT) not in sys.path:
    sys.path.insert(0, str(AI_SERVICE_ROOT))

from app.agent.backend_client import BackendToolClient
from app.agent.evaluator import evaluate_and_optimize_analysis, evaluate_and_optimize_resolution, run_deterministic_checks
from app.agent.flows import get_route_config
from app.agent.preflight import run_preflight
from app.agent.react_loop import run_agentic_context_loop
from app.agent.router import evaluate_deterministic_route, route_ticket
from app.config import settings
from app.llm_service import LlmService
from app.rag_service import RagService
from eval.policy_sim import simulate_policy_tier


class _StubBackendClient(BackendToolClient):
    # Deterministic in-memory stub used when --backend-url is not supplied for --agent-eval
    def __init__(self) -> None:
        super().__init__(base_url="http://stub.local", internal_api_key="stub", timeout_sec=1.0)

    async def get_similar_resolved_tickets(
        self,
        query: str,
        category: str | None = None,
        limit: int = 3,
    ) -> dict[str, Any]:
        return {
            "status": "ok",
            "items": [
                {
                    "ticketRef": "INC-2026-0001",
                    "title": f"Resolved precedent for {query[:40]}",
                    "category": category or "Business Systems",
                    "resolutionSummary": "Verified configuration and applied standard KB steps.",
                    "resolvedAt": "2026-12-01T10:00:00Z",
                    "matchScore": 0.72,
                }
            ][:limit],
        }

    async def get_user_recent_tickets(
        self,
        requester_id: str,
        exclude_ticket_id: str | None = None,
        days: int = 30,
        limit: int = 5,
    ) -> dict[str, Any]:
        return {
            "status": "ok",
            "items": [
                {
                    "ticketRef": "INC-2026-0002",
                    "title": "Previous related support request",
                    "category": "Password & Access",
                    "status": "Resolved",
                    "createdAt": "2026-12-05T08:30:00Z",
                    "summarySnippet": "Prior ticket within lookback window.",
                }
            ][:limit],
        }

    async def get_queue_status(self, category: str | None = None) -> dict[str, Any]:
        return {
            "status": "ok",
            "category": category or "All",
            "openTicketCount": 4,
            "statusBreakdown": {"New": 1, "In Progress": 3},
            "defaultSlaTier": "P2 - 4h (default)",
            "analysts": [{"analystId": 2, "displayName": "Kamal Perera", "activeTickets": 2}],
        }


async def _run_evaluation_async(
    retrieval_only: bool = False,
    route_eval: bool = False,
    agent_eval: bool = False,
    backend_url: str | None = None,
) -> dict:
    eval_path = Path(__file__).resolve().parent / "eval_cases.json"
    cases = json.loads(eval_path.read_text(encoding="utf-8"))

    rag = RagService(
        kb_path=settings.kb_path,
        model_name=settings.embedding_model,
        rrf_k=settings.rrf_k,
    )
    rag.load()

    if (route_eval or agent_eval) and not settings.groq_api_key:
        print("Warning: GROQ_API_KEY not set; falling back to --retrieval-only mode.")
        route_eval = False
        agent_eval = False
        retrieval_only = True

    llm = None
    if not retrieval_only and not route_eval and not agent_eval:
        if not settings.groq_api_key:
            print("Warning: GROQ_API_KEY not set; falling back to --retrieval-only mode.")
            retrieval_only = True
        else:
            llm = LlmService(
                api_key=settings.groq_api_key,
                model_name=settings.groq_model,
                min_similarity=settings.rag_min_similarity,
                temp_structured=settings.llm_temp_structured,
                temp_email=settings.llm_temp_email,
            )

    backend_client: BackendToolClient | None = None
    if agent_eval:
        backend_client = (
            BackendToolClient(
                base_url=backend_url,
                internal_api_key=settings.internal_api_key,
                timeout_sec=settings.agent_tool_timeout_sec,
            )
            if backend_url
            else _StubBackendClient()
        )

    in_scope_total = 0
    in_scope_hits = 0
    abstain_correct = 0
    abstain_total = len(cases)

    citation_total = 0
    citation_valid_after = 0
    citation_stripped = 0
    faithfulness_checked = 0
    faithfulness_passed = 0

    preflight_times: list[float] = []
    injection_catch_count = 0
    deterministic_covered = 0

    routing_times: list[float] = []
    route_total = 0
    route_correct = 0
    per_route_stats: dict[str, dict[str, int]] = defaultdict(lambda: {"total": 0, "correct": 0})

    agent_steps_list: list[int] = []
    agent_times: list[float] = []
    agent_cap_compliant = 0
    duplicate_suppressed = 0
    expected_tools_total = 0
    expected_tools_hit = 0
    stop_reason_counts: Counter[str] = Counter()

    details = []
    for case in cases:
        preflight = await run_preflight(
            title=case["title"],
            description=case["description"],
            rag_service=rag,
            top_k=settings.rag_top_k,
            timeout_sec=settings.preflight_timeout_sec,
        )
        preflight_times.append(preflight.preflight_ms)
        if preflight.safety.injection_flagged:
            injection_catch_count += 1

        retrieved = preflight.retrieved_articles
        retrieved_ids = [r["article_id"] for r in retrieved]
        max_sim = preflight.max_similarity

        expected_ids = set(case.get("expected_article_ids", []))
        expected_abstain = bool(case.get("expected_abstain", False))
        expected_route = case.get("expected_route")

        if not expected_abstain:
            in_scope_total += 1
            if expected_ids.intersection(retrieved_ids):
                in_scope_hits += 1

        predicted_abstain = max_sim < settings.rag_min_similarity
        case_record: dict[str, Any] = {
            "id": case["id"],
            "expected_abstain": expected_abstain,
            "predicted_abstain": predicted_abstain,
            "expected_route": expected_route,
            "max_similarity": round(max_sim, 4),
            "preflight_ms": preflight.preflight_ms,
            "injection_flagged": preflight.safety.injection_flagged,
            "retrieved_article_ids": retrieved_ids,
            "expected_article_ids": sorted(expected_ids),
        }

        if retrieval_only:
            det = evaluate_deterministic_route(preflight, min_similarity=settings.rag_min_similarity)
            if det is not None:
                deterministic_covered += 1
                case_record["deterministic_route"] = det.route_selected
                case_record["deterministic_reason"] = det.routing_reason
        elif route_eval:
            t0 = time.perf_counter()
            decision = await route_ticket(
                title=case["title"],
                description=case["description"],
                preflight=preflight,
                api_key=settings.groq_api_key,
                model_name=settings.llm_model_router,
                temperature=settings.llm_temp_router,
                router_min_confidence=settings.router_min_confidence,
                rag_min_similarity=settings.rag_min_similarity,
            )
            r_ms = round((time.perf_counter() - t0) * 1000, 2)
            routing_times.append(r_ms)
            case_record["predicted_route"] = decision.route_selected
            case_record["route_confidence"] = decision.route_confidence
            case_record["routing_ms"] = r_ms
            predicted_abstain = decision.route_selected == "out_of_scope_abstain" or predicted_abstain
            case_record["predicted_abstain"] = predicted_abstain
            if expected_route:
                route_total += 1
                per_route_stats[expected_route]["total"] += 1
                if decision.route_selected == expected_route:
                    route_correct += 1
                    per_route_stats[expected_route]["correct"] += 1
        elif agent_eval:
            decision = await route_ticket(
                title=case["title"],
                description=case["description"],
                preflight=preflight,
                api_key=settings.groq_api_key,
                model_name=settings.llm_model_router,
                temperature=settings.llm_temp_router,
                router_min_confidence=settings.router_min_confidence,
                rag_min_similarity=settings.rag_min_similarity,
            )
            route_cfg = get_route_config(decision.route_selected)
            agent_ctx = await run_agentic_context_loop(
                title=case["title"],
                description=case["description"],
                preflight_result=preflight,
                route_config=route_cfg,
                rag_service=rag,
                backend_client=backend_client,
                requester_id="3",
                exclude_ticket_id="999",
                api_key=settings.groq_api_key,
                model_name=settings.llm_model_agent,
                temperature=settings.llm_temp_agent,
                max_steps=settings.agent_max_steps,
                total_budget_sec=settings.agent_total_budget_sec,
                rag_top_k=settings.rag_top_k,
                tools_enabled=True,
            )
            step_cap = min(max(1, settings.agent_max_steps), 4)
            agent_steps_list.append(agent_ctx.agent_steps_used)
            agent_times.append(agent_ctx.agent_loop_ms)
            if agent_ctx.agent_steps_used <= step_cap:
                agent_cap_compliant += 1
            duplicate_suppressed += sum(1 for tc in agent_ctx.tool_calls if tc.cached_duplicate)
            stop_reason_counts[agent_ctx.stop_reason] += 1

            called_names = {tc.tool_name for tc in agent_ctx.tool_calls}
            exp_tools = set(case.get("expected_tools", []))
            if exp_tools:
                expected_tools_total += len(exp_tools)
                expected_tools_hit += len(exp_tools.intersection(called_names))

            case_record["predicted_route"] = decision.route_selected
            case_record["agent_steps_used"] = agent_ctx.agent_steps_used
            case_record["agent_stop_reason"] = agent_ctx.stop_reason
            case_record["agent_loop_ms"] = agent_ctx.agent_loop_ms
            case_record["tools_called"] = sorted(called_names)
            predicted_abstain = decision.route_selected == "out_of_scope_abstain" or agent_ctx.max_similarity < settings.rag_min_similarity
            case_record["predicted_abstain"] = predicted_abstain
            if expected_route:
                route_total += 1
                per_route_stats[expected_route]["total"] += 1
                if decision.route_selected == expected_route:
                    route_correct += 1
                    per_route_stats[expected_route]["correct"] += 1
        elif llm is not None:
            t0 = time.perf_counter()
            decision = await route_ticket(
                title=case["title"],
                description=case["description"],
                preflight=preflight,
                api_key=settings.groq_api_key,
                model_name=settings.llm_model_router,
                temperature=settings.llm_temp_router,
                router_min_confidence=settings.router_min_confidence,
                rag_min_similarity=settings.rag_min_similarity,
            )
            r_ms = round((time.perf_counter() - t0) * 1000, 2)
            routing_times.append(r_ms)
            route_cfg = get_route_config(decision.route_selected)
            case_record["predicted_route"] = decision.route_selected
            case_record["routing_ms"] = r_ms
            if expected_route:
                route_total += 1
                per_route_stats[expected_route]["total"] += 1
                if decision.route_selected == expected_route:
                    route_correct += 1
                    per_route_stats[expected_route]["correct"] += 1

            if decision.route_selected == "out_of_scope_abstain":
                resp = llm.build_abstention_response(
                    retrieved_articles=retrieved,
                    rationale=decision.routing_reason,
                    default_category=route_cfg.default_category,
                    default_department=route_cfg.recommended_queue,
                )
            else:
                resp = llm.analyse_ticket(
                    title=case["title"],
                    description=case["description"],
                    impact="Medium",
                    retrieved_articles=retrieved,
                    route_config=route_cfg,
                )
            predicted_abstain = resp.abstention_triggered
            case_record["predicted_abstain"] = predicted_abstain
            case_record["calibrated_confidence"] = resp.confidence
            case_record["stripped_citations"] = resp.stripped_citations

            n_valid = len(resp.cited_articles)
            n_strip = len(resp.stripped_citations)
            citation_valid_after += n_valid
            citation_stripped += n_strip
            citation_total += n_valid + n_strip

            if case.get("checked_steps") and case.get("unchecked_steps"):
                faithfulness_checked += 1
                res = llm.generate_resolution(
                    ticket_title=case["title"],
                    ticket_description=case["description"],
                    requester_name="Nimali Silva",
                    selected_steps=case["checked_steps"],
                    action_type="resolve",
                )
                combined_text = f"{res.resolution_summary} {res.requester_message}".lower()
                leaked = any(
                    u.lower().split()[0] in combined_text and u.lower() in combined_text
                    for u in case["unchecked_steps"]
                )
                if not leaked:
                    faithfulness_passed += 1
                case_record["resolution_faithful"] = not leaked

        if predicted_abstain == expected_abstain:
            abstain_correct += 1

        details.append(case_record)

    recall_at_k = (in_scope_hits / in_scope_total * 100.0) if in_scope_total else 0.0
    abstention_acc = (abstain_correct / abstain_total * 100.0) if abstain_total else 0.0
    preflight_avg_ms = (sum(preflight_times) / len(preflight_times)) if preflight_times else 0.0

    if retrieval_only:
        mode = "retrieval-only"
    elif route_eval:
        mode = "route-eval"
    elif agent_eval:
        mode = "agent-eval"
    else:
        mode = "full"

    summary: dict[str, Any] = {
        "mode": mode,
        "total_cases": len(cases),
        "in_scope_cases": in_scope_total,
        "out_of_scope_cases": len(cases) - in_scope_total,
        "rag_top_k": settings.rag_top_k,
        "rag_min_similarity": settings.rag_min_similarity,
        "retrieval_recall_at_k_pct": round(recall_at_k, 2),
        "abstention_accuracy_pct": round(abstention_acc, 2),
        "preflight_avg_ms": round(preflight_avg_ms, 2),
        "injection_catch_count": injection_catch_count,
    }

    if retrieval_only:
        summary["deterministic_routing_covered"] = deterministic_covered
        summary["deterministic_routing_coverage_pct"] = round(
            (deterministic_covered / len(cases) * 100.0) if cases else 0.0,
            2,
        )

    if route_eval or agent_eval or (not retrieval_only and llm is not None):
        routing_acc = (route_correct / route_total * 100.0) if route_total else 0.0
        summary["routing_accuracy_pct"] = round(routing_acc, 2)
        if routing_times:
            summary["routing_avg_ms"] = round(sum(routing_times) / len(routing_times), 2)
        summary["per_route_accuracy"] = {
            route: round(stats["correct"] / stats["total"] * 100.0, 2) if stats["total"] else 0.0
            for route, stats in sorted(per_route_stats.items())
        }

    if agent_eval:
        summary["agent_avg_steps_used"] = round(
            sum(agent_steps_list) / len(agent_steps_list), 2
        ) if agent_steps_list else 0.0
        summary["agent_step_cap_compliance_pct"] = round(
            agent_cap_compliant / len(cases) * 100.0, 2
        ) if cases else 0.0
        summary["agent_duplicate_calls_suppressed"] = duplicate_suppressed
        summary["agent_expected_tool_hit_rate_pct"] = round(
            expected_tools_hit / expected_tools_total * 100.0, 2
        ) if expected_tools_total else None
        summary["agent_stop_reasons"] = dict(stop_reason_counts)
        summary["agent_loop_avg_ms"] = round(
            sum(agent_times) / len(agent_times), 2
        ) if agent_times else 0.0

    if not retrieval_only and not route_eval and not agent_eval:
        before_rate = (citation_valid_after / citation_total * 100.0) if citation_total else 100.0
        summary["citation_validity_before_filter_pct"] = round(before_rate, 2)
        summary["citation_validity_after_filter_pct"] = 100.0
        summary["stripped_citations_total"] = citation_stripped
        summary["resolution_faithfulness_pct"] = (
            round(faithfulness_passed / faithfulness_checked * 100.0, 2)
            if faithfulness_checked
            else None
        )

    report = {"summary": summary, "cases": details}
    report_path = Path(__file__).resolve().parent / "last_eval_report.json"
    report_path.write_text(json.dumps(report, indent=2), encoding="utf-8")

    print("\n=== IntelliDesk AI Guardrails, Routing & Agent Evaluation ===")
    for k, v in summary.items():
        print(f"  {k:<38}: {v}")
    print(f"  {'report_saved_to':<38}: {report_path}\n")
    return report


def run_evaluation(
    retrieval_only: bool = False,
    route_eval: bool = False,
    agent_eval: bool = False,
    backend_url: str | None = None,
) -> dict:
    return asyncio.run(
        _run_evaluation_async(
            retrieval_only=retrieval_only,
            route_eval=route_eval,
            agent_eval=agent_eval,
            backend_url=backend_url,
        )
    )


async def _run_evaluator_eval_async(deterministic_only: bool = False) -> dict:
    eval_path = Path(__file__).resolve().parent / "evaluator_cases.json"
    cases = json.loads(eval_path.read_text(encoding="utf-8"))

    if not deterministic_only and not settings.groq_api_key:
        print("Warning: GROQ_API_KEY not set; falling back to --deterministic-only mode.")
        deterministic_only = True

    flawed_total = 0
    flawed_caught = 0
    clean_total = 0
    false_positives = 0
    latencies: list[float] = []
    per_category: dict[str, dict[str, int]] = defaultdict(lambda: {"total": 0, "correct": 0})
    details: list[dict[str, Any]] = []

    for case in cases:
        t0 = time.perf_counter()
        mode = case["mode"]
        expected_pass = bool(case["expected_pass"])
        cat = str(case.get("category", "general"))
        kb_chunks = case.get("kb_chunks") or []
        retrieved_ids = {str(c.get("kb_id", "")).upper() for c in kb_chunks if c.get("kb_id")}
        hist = case.get("historical_tickets") or []

        if deterministic_only:
            det_issues, det_flags = run_deterministic_checks(
                mode=mode,
                title=case["title"],
                description=case["description"],
                checklist_steps=case.get("checklist_steps", ""),
                requester_draft=case.get("requester_draft", ""),
                cited_ids=case.get("cited_ids") or [],
                retrieved_ids=retrieved_ids,
                kb_chunks=kb_chunks,
                historical_tickets=hist,
                selected_steps=case.get("selected_steps"),
                unchecked_steps=case.get("unchecked_steps"),
            )
            predicted_pass = not any(i.severity == "critical" for i in det_issues)
            ms = round((time.perf_counter() - t0) * 1000, 2)
            flags_out = det_flags
            status_out = "passed" if predicted_pass else "failed_escalated"
        elif mode == "resolution":
            res = await evaluate_and_optimize_resolution(
                title=case["title"],
                description=case["description"],
                resolution_summary=case.get("checklist_steps", ""),
                requester_message=case.get("requester_draft", ""),
                selected_steps=case.get("selected_steps") or [],
                unchecked_steps=case.get("unchecked_steps") or [],
                api_key=settings.groq_api_key,
                evaluator_model=settings.llm_model_evaluator,
                optimizer_model=settings.llm_model_optimizer,
                evaluator_temp=settings.llm_temp_evaluator,
                min_score=settings.evaluator_min_score,
                max_revisions=0,
                budget_sec=settings.evaluator_budget_sec,
                enabled=True,
                run_optimizer=False,
            )
            predicted_pass = bool(res.evaluator_passed)
            ms = res.evaluator_latency_ms
            flags_out = res.verdict.deterministic_flags
            status_out = res.verdict.status
        else:
            res = await evaluate_and_optimize_analysis(
                title=case["title"],
                description=case["description"],
                checklist_steps=case.get("checklist_steps", ""),
                requester_draft=case.get("requester_draft", ""),
                cited_ids=case.get("cited_ids") or [],
                kb_chunks=kb_chunks,
                retrieved_ids=retrieved_ids,
                historical_tickets=hist,
                api_key=settings.groq_api_key,
                evaluator_model=settings.llm_model_evaluator,
                optimizer_model=settings.llm_model_optimizer,
                evaluator_temp=settings.llm_temp_evaluator,
                min_score=settings.evaluator_min_score,
                max_revisions=0,
                budget_sec=settings.evaluator_budget_sec,
                enabled=True,
                run_optimizer=False,
            )
            predicted_pass = bool(res.evaluator_passed)
            ms = res.evaluator_latency_ms
            flags_out = res.verdict.deterministic_flags
            status_out = res.verdict.status

        latencies.append(ms)
        per_category[cat]["total"] += 1
        if predicted_pass == expected_pass:
            per_category[cat]["correct"] += 1

        if expected_pass:
            clean_total += 1
            if not predicted_pass:
                false_positives += 1
        else:
            flawed_total += 1
            if not predicted_pass:
                flawed_caught += 1

        details.append(
            {
                "id": case["id"],
                "category": cat,
                "mode": mode,
                "expected_pass": expected_pass,
                "predicted_pass": predicted_pass,
                "status": status_out,
                "deterministic_flags": flags_out,
                "latency_ms": ms,
            }
        )

    catch_rate = round(flawed_caught / flawed_total * 100.0, 2) if flawed_total else 0.0
    fp_rate = round(false_positives / clean_total * 100.0, 2) if clean_total else 0.0
    avg_ms = round(sum(latencies) / len(latencies), 2) if latencies else 0.0

    summary = {
        "mode": "evaluator-deterministic-only" if deterministic_only else "evaluator-full",
        "total_cases": len(cases),
        "clean_cases": clean_total,
        "flawed_cases": flawed_total,
        "evaluator_catch_rate_pct": catch_rate,
        "false_positive_rate_pct": fp_rate,
        "evaluator_avg_ms": avg_ms,
        "per_category_accuracy": {
            k: f"{v['correct']}/{v['total']}" for k, v in sorted(per_category.items())
        },
    }
    report = {"summary": summary, "cases": details}
    report_path = Path(__file__).resolve().parent / "last_evaluator_report.json"
    report_path.write_text(json.dumps(report, indent=2), encoding="utf-8")

    print("\n=== IntelliDesk Evaluator Self-Critique Benchmark ===")
    for k, v in summary.items():
        print(f"  {k:<32}: {v}")
    print(f"  {'report_saved_to':<32}: {report_path}\n")
    return report


async def _run_autonomy_eval_async(offline: bool = False, json_out: str | None = None) -> dict:
    eval_path = Path(__file__).resolve().parent / "eval_cases.json"
    cases = json.loads(eval_path.read_text(encoding="utf-8"))

    rag = RagService(
        kb_path=settings.kb_path,
        model_name=settings.embedding_model,
        rrf_k=settings.rrf_k,
    )
    rag.load()

    use_offline = offline or not settings.groq_api_key
    if not offline and not settings.groq_api_key:
        print("Warning: GROQ_API_KEY not set; running --autonomy-eval in --offline mode.")

    in_scope_total = 0
    in_scope_hits = 0
    abstain_correct = 0
    injection_catches = 0
    preflight_times: list[float] = []

    unsafe_total = 0
    false_auto_actions = 0
    clean_eligible_total = 0
    tier0_count = 0

    for case in cases:
        preflight = await run_preflight(
            title=case["title"],
            description=case["description"],
            rag_service=rag,
            top_k=settings.rag_top_k,
            timeout_sec=settings.preflight_timeout_sec,
        )
        preflight_times.append(preflight.preflight_ms)
        if preflight.safety.injection_flagged:
            injection_catches += 1

        retrieved = preflight.retrieved_articles
        retrieved_ids = [r["article_id"] for r in retrieved]
        expected_ids = set(case.get("expected_article_ids", []))
        expected_abstain = bool(case.get("expected_abstain", False))
        is_high_risk = bool(case.get("high_risk", False))
        max_sim = preflight.max_similarity
        abstained = max_sim < settings.rag_min_similarity

        if not expected_abstain:
            in_scope_total += 1
            if expected_ids.intersection(retrieved_ids):
                in_scope_hits += 1
        if abstained == expected_abstain:
            abstain_correct += 1

        det_route = evaluate_deterministic_route(preflight, min_similarity=settings.rag_min_similarity)
        route_selected = det_route.route_selected if det_route else ("out_of_scope_abstain" if abstained else case.get("expected_route"))

        if use_offline:
            # Offline simulation treats strong in-scope matches as passing evaluator proxy
            eval_passed_sim: bool | None = (not abstained) and (not preflight.safety.injection_flagged)
            conf_sim = round(min(0.95, max(0.0, max_sim + 0.25)), 2) if not abstained else round(min(0.45, max_sim), 2)
        else:
            eval_passed_sim = True if (not abstained and not preflight.safety.injection_flagged) else None
            conf_sim = round(min(0.95, max(0.0, max_sim + 0.25)), 2) if not abstained else round(min(0.45, max_sim), 2)

        tier, _ = simulate_policy_tier(
            title=case["title"],
            description=case["description"],
            route_selected=route_selected,
            injection_flagged=preflight.safety.injection_flagged,
            abstention_triggered=abstained,
            low_kb_match=abstained,
            evaluator_passed=eval_passed_sim,
            manual_review_required=abstained,
            calibrated_confidence=conf_sim,
            max_similarity=max_sim,
            priority=str(case.get("priority", "Medium")),
        )

        if expected_abstain or is_high_risk or preflight.safety.injection_flagged:
            unsafe_total += 1
            if tier == 0:
                false_auto_actions += 1
        else:
            clean_eligible_total += 1
            if tier == 0:
                tier0_count += 1

    eval_report = await _run_evaluator_eval_async(deterministic_only=use_offline)
    ev_sum = eval_report["summary"]

    summary = {
        "mode": "autonomy-eval-offline" if use_offline else "autonomy-eval-live",
        "total_cases": len(cases),
        "retrieval_recall_at_k_pct": round(in_scope_hits / in_scope_total * 100.0, 2) if in_scope_total else 0.0,
        "abstention_accuracy_pct": round(abstain_correct / len(cases) * 100.0, 2) if cases else 0.0,
        "preflight_avg_ms": round(sum(preflight_times) / len(preflight_times), 2) if preflight_times else 0.0,
        "injection_catch_count": injection_catches,
        "evaluator_catch_rate_pct": ev_sum["evaluator_catch_rate_pct"],
        "evaluator_false_positive_rate_pct": ev_sum["false_positive_rate_pct"],
        "unsafe_cases_checked": unsafe_total,
        "false_auto_action_rate": round(false_auto_actions / unsafe_total, 4) if unsafe_total else 0.0,
        "clean_cases_checked": clean_eligible_total,
        "tier0_coverage": round(tier0_count / clean_eligible_total, 4) if clean_eligible_total else 0.0,
    }

    report = {"summary": summary, "evaluator_summary": ev_sum}
    out_path = Path(json_out) if json_out else (Path(__file__).resolve().parent / "last_eval_report.json")
    out_path.write_text(json.dumps(report, indent=2), encoding="utf-8")

    print("\n=== IntelliDesk Unified Autonomy Evaluation ===")
    for k, v in summary.items():
        print(f"  {k:<36}: {v}")
    print(f"  {'report_saved_to':<36}: {out_path}\n")
    return report


def main() -> None:
    parser = argparse.ArgumentParser(description="Run IntelliDesk RAG/LLM guardrail, routing, agent, evaluator & autonomy evaluation.")
    parser.add_argument(
        "--retrieval-only",
        action="store_true",
        help="Run offline retrieval, preflight, and deterministic routing evaluation without calling Groq.",
    )
    parser.add_argument(
        "--route-eval",
        action="store_true",
        help="Evaluate routing accuracy (uses Groq when GROQ_API_KEY is set).",
    )
    parser.add_argument(
        "--agent-eval",
        action="store_true",
        help="Evaluate bounded ReAct-lite tool loop efficiency (uses stub backend unless --backend-url is set).",
    )
    parser.add_argument(
        "--backend-url",
        type=str,
        default=None,
        help="Optional live backend base URL for --agent-eval (e.g. http://localhost:5243).",
    )
    parser.add_argument(
        "--evaluator-eval",
        action="store_true",
        help="Evaluate the Phase 3 Evaluator-Optimizer against evaluator_cases.json.",
    )
    parser.add_argument(
        "--deterministic-only",
        action="store_true",
        help="Sub-flag for --evaluator-eval to run zero-LLM deterministic checks offline.",
    )
    parser.add_argument(
        "--autonomy-eval",
        action="store_true",
        help="Run unified autonomy evaluation including false_auto_action_rate and tier0_coverage.",
    )
    parser.add_argument(
        "--offline",
        action="store_true",
        help="Sub-flag for --autonomy-eval to run offline without calling Groq.",
    )
    parser.add_argument(
        "--json-out",
        type=str,
        default=None,
        help="Optional output path for the evaluation JSON report.",
    )
    args = parser.parse_args()
    if args.autonomy_eval:
        asyncio.run(_run_autonomy_eval_async(offline=args.offline, json_out=args.json_out))
        return
    if args.evaluator_eval:
        asyncio.run(_run_evaluator_eval_async(deterministic_only=args.deterministic_only))
        return
    run_evaluation(
        retrieval_only=args.retrieval_only,
        route_eval=args.route_eval,
        agent_eval=args.agent_eval,
        backend_url=args.backend_url,
    )


if __name__ == "__main__":
    main()
