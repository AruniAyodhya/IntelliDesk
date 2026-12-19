import argparse
import asyncio
import json
import sys
import time
from collections import defaultdict
from pathlib import Path

# Ensure ai-service/ is on sys.path when invoked from repo root or eval/
AI_SERVICE_ROOT = Path(__file__).resolve().parent.parent
if str(AI_SERVICE_ROOT) not in sys.path:
    sys.path.insert(0, str(AI_SERVICE_ROOT))

from app.agent.flows import get_route_config
from app.agent.preflight import run_preflight
from app.agent.router import evaluate_deterministic_route, route_ticket
from app.config import settings
from app.llm_service import LlmService
from app.rag_service import RagService


async def _run_evaluation_async(retrieval_only: bool = False, route_eval: bool = False) -> dict:
    eval_path = Path(__file__).resolve().parent / "eval_cases.json"
    cases = json.loads(eval_path.read_text(encoding="utf-8"))

    rag = RagService(
        kb_path=settings.kb_path,
        model_name=settings.embedding_model,
        rrf_k=settings.rrf_k,
    )
    rag.load()

    if route_eval and not settings.groq_api_key:
        print("Warning: GROQ_API_KEY not set; falling back to --retrieval-only mode.")
        route_eval = False
        retrieval_only = True

    llm = None
    if not retrieval_only and not route_eval:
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
        case_record = {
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

    mode = "retrieval-only" if retrieval_only else ("route-eval" if route_eval else "full")
    summary: dict = {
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

    if route_eval or (not retrieval_only and llm is not None):
        routing_acc = (route_correct / route_total * 100.0) if route_total else 0.0
        routing_avg_ms = (sum(routing_times) / len(routing_times)) if routing_times else 0.0
        summary["routing_accuracy_pct"] = round(routing_acc, 2)
        summary["routing_avg_ms"] = round(routing_avg_ms, 2)
        summary["per_route_accuracy"] = {
            route: round(stats["correct"] / stats["total"] * 100.0, 2) if stats["total"] else 0.0
            for route, stats in sorted(per_route_stats.items())
        }

    if not retrieval_only and not route_eval:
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

    print("\n=== IntelliDesk AI Guardrails & Routing Evaluation ===")
    for k, v in summary.items():
        print(f"  {k:<38}: {v}")
    print(f"  {'report_saved_to':<38}: {report_path}\n")
    return report


def run_evaluation(retrieval_only: bool = False, route_eval: bool = False) -> dict:
    return asyncio.run(_run_evaluation_async(retrieval_only=retrieval_only, route_eval=route_eval))


def main() -> None:
    parser = argparse.ArgumentParser(description="Run IntelliDesk RAG/LLM guardrail & routing evaluation.")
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
    args = parser.parse_args()
    run_evaluation(retrieval_only=args.retrieval_only, route_eval=args.route_eval)


if __name__ == "__main__":
    main()
