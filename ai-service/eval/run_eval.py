import argparse
import json
import sys
from pathlib import Path

# Ensure ai-service/ is on sys.path when invoked from repo root or eval/
AI_SERVICE_ROOT = Path(__file__).resolve().parent.parent
if str(AI_SERVICE_ROOT) not in sys.path:
    sys.path.insert(0, str(AI_SERVICE_ROOT))

from app.config import settings
from app.llm_service import LlmService
from app.rag_service import RagService


def run_evaluation(retrieval_only: bool = False) -> dict:
    eval_path = Path(__file__).resolve().parent / "eval_cases.json"
    cases = json.loads(eval_path.read_text(encoding="utf-8"))

    rag = RagService(
        kb_path=settings.kb_path,
        model_name=settings.embedding_model,
        rrf_k=settings.rrf_k,
    )
    rag.load()

    llm = None
    if not retrieval_only:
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

    details = []
    for case in cases:
        query = f"{case['title']}\n{case['description']}"
        retrieved = rag.retrieve(query_text=query, top_k=settings.rag_top_k)
        retrieved_ids = [r["article_id"] for r in retrieved]
        max_sim = max((r["similarity_score"] for r in retrieved), default=0.0)

        expected_ids = set(case.get("expected_article_ids", []))
        expected_abstain = bool(case.get("expected_abstain", False))

        if not expected_abstain:
            in_scope_total += 1
            if expected_ids.intersection(retrieved_ids):
                in_scope_hits += 1

        predicted_abstain = max_sim < settings.rag_min_similarity
        case_record = {
            "id": case["id"],
            "expected_abstain": expected_abstain,
            "predicted_abstain": predicted_abstain,
            "max_similarity": round(max_sim, 4),
            "retrieved_article_ids": retrieved_ids,
            "expected_article_ids": sorted(expected_ids),
        }

        if not retrieval_only and llm is not None:
            resp = llm.analyse_ticket(
                title=case["title"],
                description=case["description"],
                impact="Medium",
                retrieved_articles=retrieved,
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

    summary = {
        "mode": "retrieval-only" if retrieval_only else "full",
        "total_cases": len(cases),
        "in_scope_cases": in_scope_total,
        "out_of_scope_cases": len(cases) - in_scope_total,
        "rag_top_k": settings.rag_top_k,
        "rag_min_similarity": settings.rag_min_similarity,
        "retrieval_recall_at_k_pct": round(recall_at_k, 2),
        "abstention_accuracy_pct": round(abstention_acc, 2),
    }

    if not retrieval_only:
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

    print("\n=== IntelliDesk AI Guardrails Evaluation ===")
    for k, v in summary.items():
        print(f"  {k:<38}: {v}")
    print(f"  {'report_saved_to':<38}: {report_path}\n")
    return report


def main() -> None:
    parser = argparse.ArgumentParser(description="Run IntelliDesk RAG/LLM guardrail evaluation.")
    parser.add_argument(
        "--retrieval-only",
        action="store_true",
        help="Run offline retrieval & abstention threshold evaluation without calling Groq.",
    )
    args = parser.parse_args()
    run_evaluation(retrieval_only=args.retrieval_only)


if __name__ == "__main__":
    main()
