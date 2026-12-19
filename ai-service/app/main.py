import asyncio
import hmac
import json
import time
from contextlib import asynccontextmanager
from datetime import datetime, timezone

from fastapi import Depends, FastAPI, Header, HTTPException, status

from app.agent.backend_client import BackendToolClient
from app.agent.evaluator import (
    HARD_MAX_REVISIONS,
    evaluate_and_optimize_analysis,
    evaluate_and_optimize_resolution,
)
from app.agent.flows import get_route_config
from app.agent.preflight import run_preflight
from app.agent.react_loop import run_agentic_context_loop
from app.agent.router import route_ticket
from app.config import settings
from app.llm_service import LlmService
from app.rag_service import RagService
from app.schemas import (
    AgentPreviewResponse,
    AnalyseTicketRequest,
    AnalyseTicketResponse,
    CitedArticle,
    DuplicateTicketHint,
    EvaluateDraftRequest,
    EvaluateDraftResponse,
    EvaluatorVerdict,
    FeedbackRequest,
    FeedbackResponse,
    GenerateResolutionRequest,
    GenerateResolutionResponse,
    HealthResponse,
    QueueSnapshot,
    ReindexRequest,
    ReindexResponse,
    RetrieveGuidanceRequest,
    RetrieveGuidanceResponse,
    RoutePreviewResponse,
    SimilarTicketHint,
    SourceReference,
    TraceStep,
)

rag_service = RagService(
    kb_path=settings.kb_path,
    model_name=settings.embedding_model,
    rrf_k=settings.rrf_k,
)
llm_service = LlmService(
    api_key=settings.groq_api_key,
    model_name=settings.groq_model,
    min_similarity=settings.rag_min_similarity,
    temp_structured=settings.llm_temp_structured,
    temp_email=settings.llm_temp_email,
)
backend_tool_client = BackendToolClient(
    base_url=settings.backend_internal_url,
    internal_api_key=settings.internal_api_key,
    timeout_sec=settings.agent_tool_timeout_sec,
)


@asynccontextmanager
async def lifespan(_: FastAPI):
    rag_service.load()
    yield


app = FastAPI(
    title="IntelliDesk AI Service",
    version="1.1.0",
    description="Advisory ticket classification, hybrid RAG retrieval, and guarded drafting.",
    lifespan=lifespan,
)


def verify_internal_api_key(x_internal_api_key: str | None = Header(default=None)) -> None:
    if not x_internal_api_key or not hmac.compare_digest(x_internal_api_key, settings.internal_api_key):
        raise HTTPException(
            status_code=status.HTTP_401_UNAUTHORIZED,
            detail="Invalid or missing X-Internal-API-Key header.",
        )


@app.get("/api/ai/health", response_model=HealthResponse)
def health_check() -> HealthResponse:
    return HealthResponse(
        status="ok",
        loaded_articles=rag_service.article_count,
        loaded_chunks=rag_service.chunk_count,
        embedding_model=settings.embedding_model,
        routing_enabled=settings.routing_enabled,
        agent_tools_enabled=settings.agent_tools_enabled,
        agent_max_steps=min(max(1, settings.agent_max_steps), 4),
        evaluator_enabled=settings.evaluator_enabled,
        evaluator_on_resolution=settings.evaluator_on_resolution,
        evaluator_max_revisions=min(max(0, settings.evaluator_max_revisions), HARD_MAX_REVISIONS),
    )


@app.post(
    "/api/ai/reindex",
    response_model=ReindexResponse,
    dependencies=[Depends(verify_internal_api_key)],
)
def reindex_knowledge_base(request: ReindexRequest) -> ReindexResponse:
    payload = [a.model_dump() for a in request.articles]
    article_count, chunk_count = rag_service.reindex(payload)
    return ReindexResponse(
        status="reindexed",
        indexed_articles=article_count,
        indexed_chunks=chunk_count,
    )


@app.post(
    "/api/ai/route-preview",
    response_model=RoutePreviewResponse,
    dependencies=[Depends(verify_internal_api_key)],
)
async def route_preview(request: AnalyseTicketRequest) -> RoutePreviewResponse:
    total_start = time.perf_counter()
    preflight = await run_preflight(
        title=request.title,
        description=request.description,
        rag_service=rag_service,
        top_k=settings.rag_top_k,
        timeout_sec=settings.preflight_timeout_sec,
    )
    decision = await route_ticket(
        title=request.title,
        description=request.description,
        preflight=preflight,
        api_key=settings.groq_api_key,
        model_name=settings.llm_model_router,
        temperature=settings.llm_temp_router,
        router_min_confidence=settings.router_min_confidence,
        rag_min_similarity=settings.rag_min_similarity,
    )
    total_ms = round((time.perf_counter() - total_start) * 1000, 2)
    return RoutePreviewResponse(
        route_selected=decision.route_selected,
        route_confidence=decision.route_confidence,
        routing_reason=decision.routing_reason,
        recommended_queue=decision.recommended_queue,
        suggested_sla_tier=decision.suggested_sla_tier,
        injection_flagged=preflight.safety.injection_flagged,
        safety_flags=preflight.safety.safety_flags,
        max_similarity=preflight.max_similarity,
        preflight_ms=preflight.preflight_ms,
        total_latency_ms=total_ms,
        trace_steps=[*preflight.trace_steps, *decision.trace_steps],
    )


@app.post(
    "/api/ai/agent-preview",
    response_model=AgentPreviewResponse,
    dependencies=[Depends(verify_internal_api_key)],
)
async def agent_preview(request: AnalyseTicketRequest) -> AgentPreviewResponse:
    total_start = time.perf_counter()
    preflight = await run_preflight(
        title=request.title,
        description=request.description,
        rag_service=rag_service,
        top_k=settings.rag_top_k,
        timeout_sec=settings.preflight_timeout_sec,
    )
    decision = await route_ticket(
        title=request.title,
        description=request.description,
        preflight=preflight,
        api_key=settings.groq_api_key,
        model_name=settings.llm_model_router,
        temperature=settings.llm_temp_router,
        router_min_confidence=settings.router_min_confidence,
        rag_min_similarity=settings.rag_min_similarity,
    )
    route_config = get_route_config(decision.route_selected)
    agent_ctx = await run_agentic_context_loop(
        title=request.title,
        description=request.description,
        preflight_result=preflight,
        route_config=route_config,
        rag_service=rag_service,
        backend_client=backend_tool_client,
        requester_id=request.requester_id,
        exclude_ticket_id=request.ticket_id,
        api_key=settings.groq_api_key,
        model_name=settings.llm_model_agent,
        temperature=settings.llm_temp_agent,
        max_steps=settings.agent_max_steps,
        total_budget_sec=settings.agent_total_budget_sec,
        rag_top_k=settings.rag_top_k,
        tools_enabled=settings.agent_tools_enabled,
    )
    total_ms = round((time.perf_counter() - total_start) * 1000, 2)
    return AgentPreviewResponse(
        route_selected=decision.route_selected,
        route_confidence=decision.route_confidence,
        routing_reason=decision.routing_reason,
        recommended_queue=decision.recommended_queue,
        suggested_sla_tier=decision.suggested_sla_tier,
        injection_flagged=preflight.safety.injection_flagged,
        safety_flags=preflight.safety.safety_flags,
        max_similarity=agent_ctx.max_similarity,
        retrieved_kb_ids=sorted(agent_ctx.retrieved_ids),
        agent_steps_used=agent_ctx.agent_steps_used,
        agent_stop_reason=agent_ctx.stop_reason,
        tool_calls=agent_ctx.tool_calls,
        similar_resolved_tickets=[SimilarTicketHint(**t) for t in agent_ctx.similar_resolved_tickets],
        possible_duplicate_tickets=[DuplicateTicketHint(**t) for t in agent_ctx.possible_duplicate_tickets],
        queue_snapshot=QueueSnapshot(**agent_ctx.queue_snapshot) if agent_ctx.queue_snapshot else None,
        preflight_ms=preflight.preflight_ms,
        agent_loop_ms=agent_ctx.agent_loop_ms,
        total_latency_ms=total_ms,
        trace_steps=[*preflight.trace_steps, *decision.trace_steps, *agent_ctx.trace_steps],
    )


@app.post(
    "/api/ai/analyse-ticket",
    response_model=AnalyseTicketResponse,
    dependencies=[Depends(verify_internal_api_key)],
)
async def analyse_ticket(request: AnalyseTicketRequest) -> AnalyseTicketResponse:
    total_start = time.perf_counter()

    # Feature toggle: run legacy linear pipeline when routing is disabled
    if not settings.routing_enabled:
        query_text = f"{request.title}\n{request.description}"
        retrieved = await asyncio.to_thread(rag_service.retrieve, query_text, settings.rag_top_k)
        try:
            resp = await asyncio.to_thread(
                llm_service.analyse_ticket,
                request.title,
                request.description,
                request.impact,
                retrieved,
                None,
            )
            resp.total_latency_ms = round((time.perf_counter() - total_start) * 1000, 2)
            return resp
        except RuntimeError as exc:
            raise HTTPException(status_code=status.HTTP_503_SERVICE_UNAVAILABLE, detail=str(exc)) from exc

    preflight = await run_preflight(
        title=request.title,
        description=request.description,
        rag_service=rag_service,
        top_k=settings.rag_top_k,
        timeout_sec=settings.preflight_timeout_sec,
    )
    decision = await route_ticket(
        title=request.title,
        description=request.description,
        preflight=preflight,
        api_key=settings.groq_api_key,
        model_name=settings.llm_model_router,
        temperature=settings.llm_temp_router,
        router_min_confidence=settings.router_min_confidence,
        rag_min_similarity=settings.rag_min_similarity,
    )
    trace_steps: list[TraceStep] = [*preflight.trace_steps, *decision.trace_steps]
    route_config = get_route_config(decision.route_selected)

    agent_ctx = await run_agentic_context_loop(
        title=request.title,
        description=request.description,
        preflight_result=preflight,
        route_config=route_config,
        rag_service=rag_service,
        backend_client=backend_tool_client,
        requester_id=request.requester_id,
        exclude_ticket_id=request.ticket_id,
        api_key=settings.groq_api_key,
        model_name=settings.llm_model_agent,
        temperature=settings.llm_temp_agent,
        max_steps=settings.agent_max_steps,
        total_budget_sec=settings.agent_total_budget_sec,
        rag_top_k=settings.rag_top_k,
        tools_enabled=settings.agent_tools_enabled,
    )
    trace_steps.extend(agent_ctx.trace_steps)

    if decision.route_selected == "out_of_scope_abstain":
        t_gen = time.perf_counter()
        resp = llm_service.build_abstention_response(
            retrieved_articles=agent_ctx.retrieved_articles,
            rationale=decision.routing_reason,
            default_category=route_config.default_category,
            default_department=route_config.recommended_queue,
        )
        resp.evaluator_verdict = EvaluatorVerdict(status="skipped", revision_summary="out_of_scope_abstain")
        resp.evaluator_passed = None
        resp.manual_review_required = True
        trace_steps.append(
            TraceStep(
                step="diagnosis_generation",
                status="skipped",
                detail="out_of_scope_abstain",
                latency_ms=round((time.perf_counter() - t_gen) * 1000, 2),
            )
        )
    else:
        t_gen = time.perf_counter()
        try:
            resp = await asyncio.to_thread(
                llm_service.analyse_ticket,
                request.title,
                request.description,
                request.impact,
                agent_ctx.retrieved_articles,
                route_config,
                agent_ctx.similar_resolved_tickets,
                agent_ctx.recent_user_tickets,
            )
            trace_steps.append(
                TraceStep(
                    step="diagnosis_generation",
                    status="ok" if not resp.abstention_triggered else "skipped",
                    detail=f"route={route_config.name},abstain={resp.abstention_triggered}",
                    latency_ms=round((time.perf_counter() - t_gen) * 1000, 2),
                )
            )
        except RuntimeError as exc:
            raise HTTPException(status_code=status.HTTP_503_SERVICE_UNAVAILABLE, detail=str(exc)) from exc

        if resp.abstention_triggered:
            resp.evaluator_verdict = EvaluatorVerdict(status="skipped", revision_summary="similarity_abstention")
            resp.evaluator_passed = None
            resp.manual_review_required = True
        else:
            eval_res = await evaluate_and_optimize_analysis(
                title=request.title,
                description=request.description,
                checklist_steps=resp.analyst_troubleshooting_steps,
                requester_draft=resp.requester_reply_draft,
                cited_ids=[c.kb_id for c in resp.cited_articles],
                kb_chunks=agent_ctx.retrieved_articles,
                retrieved_ids=agent_ctx.retrieved_ids,
                historical_tickets=agent_ctx.similar_resolved_tickets,
                route_config=route_config,
                api_key=settings.groq_api_key,
                evaluator_model=settings.llm_model_evaluator,
                optimizer_model=settings.llm_model_optimizer,
                evaluator_temp=settings.llm_temp_evaluator,
                min_score=settings.evaluator_min_score,
                max_revisions=settings.evaluator_max_revisions,
                budget_sec=settings.evaluator_budget_sec,
                enabled=settings.evaluator_enabled,
            )
            resp.analyst_troubleshooting_steps = eval_res.checklist_steps
            resp.requester_reply_draft = eval_res.requester_draft
            resp.suggested_draft = eval_res.requester_draft
            resp.evaluator_verdict = eval_res.verdict
            resp.evaluator_passed = eval_res.evaluator_passed
            resp.revision_count = eval_res.revision_count
            resp.manual_review_required = eval_res.manual_review_required
            resp.evaluator_latency_ms = eval_res.evaluator_latency_ms
            trace_steps.extend(eval_res.trace_steps)

            if eval_res.revision_count > 0:
                by_kb = {
                    str(a.get("kb_id") or f"KB-{int(a['article_id']):03d}").upper(): a
                    for a in agent_ctx.retrieved_articles
                }
                resp.cited_articles = [
                    CitedArticle(
                        kb_id=by_kb[kb_id]["kb_id"],
                        article_id=int(by_kb[kb_id]["article_id"]),
                        title=str(by_kb[kb_id]["title"]),
                        section=str(by_kb[kb_id]["section"]),
                        excerpt=str(by_kb[kb_id]["excerpt"]),
                    )
                    for kb_id in eval_res.cited_ids
                    if kb_id in by_kb
                ]

            if eval_res.evaluator_passed is False:
                resp.confidence = round(min(resp.confidence, settings.evaluator_confidence_cap), 2)
                resp.confidence_band = llm_service.compute_confidence_band(
                    resp.confidence,
                    resp.max_similarity,
                    len(resp.cited_articles),
                )  # type: ignore[assignment]

    resp.route_selected = decision.route_selected
    resp.route_confidence = decision.route_confidence
    resp.routing_reason = decision.routing_reason
    resp.recommended_queue = decision.recommended_queue
    resp.suggested_sla_tier = decision.suggested_sla_tier
    resp.injection_flagged = preflight.safety.injection_flagged
    resp.safety_flags = preflight.safety.safety_flags
    resp.preflight_ms = preflight.preflight_ms
    resp.total_latency_ms = round((time.perf_counter() - total_start) * 1000, 2)
    resp.trace_steps = trace_steps
    resp.agent_steps_used = agent_ctx.agent_steps_used
    resp.agent_stop_reason = agent_ctx.stop_reason
    resp.tool_calls = agent_ctx.tool_calls
    resp.similar_resolved_tickets = [SimilarTicketHint(**t) for t in agent_ctx.similar_resolved_tickets]
    resp.possible_duplicate_tickets = [DuplicateTicketHint(**t) for t in agent_ctx.possible_duplicate_tickets]
    resp.queue_snapshot = QueueSnapshot(**agent_ctx.queue_snapshot) if agent_ctx.queue_snapshot else None
    return resp


@app.post(
    "/api/ai/retrieve-guidance",
    response_model=RetrieveGuidanceResponse,
    dependencies=[Depends(verify_internal_api_key)],
)
def retrieve_guidance(request: RetrieveGuidanceRequest) -> RetrieveGuidanceResponse:
    retrieved = rag_service.retrieve(query_text=request.query, top_k=request.top_k)
    try:
        band, draft = llm_service.draft_guidance(query=request.query, retrieved_articles=retrieved)
    except RuntimeError as exc:
        raise HTTPException(status_code=status.HTTP_503_SERVICE_UNAVAILABLE, detail=str(exc)) from exc

    sources = [
        SourceReference(
            article_id=a["article_id"],
            kb_id=a.get("kb_id", ""),
            title=a["title"],
            section=a.get("section", "full_body"),
            excerpt=a.get("excerpt", ""),
            retrieval_rank=a["retrieval_rank"],
            similarity_score=a["similarity_score"],
        )
        for a in retrieved
    ]

    return RetrieveGuidanceResponse(
        query=request.query,
        confidence_band=band,  # type: ignore[arg-type]
        suggested_draft=draft,
        sources=sources,
    )


@app.post(
    "/api/ai/feedback",
    response_model=FeedbackResponse,
    dependencies=[Depends(verify_internal_api_key)],
)
def log_feedback(request: FeedbackRequest) -> FeedbackResponse:
    logged_at = datetime.now(timezone.utc).isoformat()
    entry = request.model_dump()
    entry["logged_at"] = logged_at

    settings.feedback_log_path.parent.mkdir(parents=True, exist_ok=True)
    with settings.feedback_log_path.open("a", encoding="utf-8") as f:
        f.write(json.dumps(entry, ensure_ascii=False) + "\n")

    return FeedbackResponse(status="recorded", logged_at=logged_at)


@app.post(
    "/api/ai/evaluate-draft",
    response_model=EvaluateDraftResponse,
    dependencies=[Depends(verify_internal_api_key)],
)
async def evaluate_draft(request: EvaluateDraftRequest) -> EvaluateDraftResponse:
    if request.mode == "resolution":
        res = await evaluate_and_optimize_resolution(
            title=request.title,
            description=request.description,
            resolution_summary=request.checklist_steps,
            requester_message=request.requester_draft,
            selected_steps=request.selected_steps,
            unchecked_steps=request.unchecked_steps,
            api_key=settings.groq_api_key,
            evaluator_model=settings.llm_model_evaluator,
            optimizer_model=settings.llm_model_optimizer,
            evaluator_temp=settings.llm_temp_evaluator,
            min_score=settings.evaluator_min_score,
            max_revisions=settings.evaluator_max_revisions,
            budget_sec=settings.evaluator_budget_sec,
            enabled=settings.evaluator_enabled,
            run_optimizer=request.run_optimizer,
        )
        return EvaluateDraftResponse(
            evaluator_verdict=res.verdict,
            evaluator_passed=res.evaluator_passed,
            revision_count=res.revision_count,
            manual_review_required=res.manual_review_required,
            evaluator_latency_ms=res.evaluator_latency_ms,
            final_resolution_summary=res.resolution_summary,
            final_requester_draft=res.requester_message,
            trace_steps=res.trace_steps,
        )

    retrieved_ids = {
        str(c.get("kb_id") or f"KB-{int(c.get('article_id', 0)):03d}").upper()
        for c in request.kb_chunks
        if c.get("kb_id") or c.get("article_id")
    }
    res = await evaluate_and_optimize_analysis(
        title=request.title,
        description=request.description,
        checklist_steps=request.checklist_steps,
        requester_draft=request.requester_draft,
        cited_ids=request.cited_ids,
        kb_chunks=request.kb_chunks,
        retrieved_ids=retrieved_ids,
        historical_tickets=request.historical_tickets,
        api_key=settings.groq_api_key,
        evaluator_model=settings.llm_model_evaluator,
        optimizer_model=settings.llm_model_optimizer,
        evaluator_temp=settings.llm_temp_evaluator,
        min_score=settings.evaluator_min_score,
        max_revisions=settings.evaluator_max_revisions,
        budget_sec=settings.evaluator_budget_sec,
        enabled=settings.evaluator_enabled,
        run_optimizer=request.run_optimizer,
    )
    return EvaluateDraftResponse(
        evaluator_verdict=res.verdict,
        evaluator_passed=res.evaluator_passed,
        revision_count=res.revision_count,
        manual_review_required=res.manual_review_required,
        evaluator_latency_ms=res.evaluator_latency_ms,
        final_checklist_steps=res.checklist_steps,
        final_requester_draft=res.requester_draft,
        final_cited_ids=res.cited_ids,
        trace_steps=res.trace_steps,
    )


@app.post(
    "/api/ai/generate-resolution",
    response_model=GenerateResolutionResponse,
    dependencies=[Depends(verify_internal_api_key)],
)
async def generate_resolution(request: GenerateResolutionRequest) -> GenerateResolutionResponse:
    try:
        resp = await asyncio.to_thread(
            llm_service.generate_resolution,
            request.ticket_title,
            request.ticket_description,
            request.requester_name,
            request.selected_steps,
            request.action_type,
        )
    except RuntimeError as exc:
        raise HTTPException(status_code=status.HTTP_503_SERVICE_UNAVAILABLE, detail=str(exc)) from exc

    cleaned_selected = [s.strip() for s in request.selected_steps if s and s.strip()]
    if settings.evaluator_enabled and settings.evaluator_on_resolution and cleaned_selected:
        if request.unchecked_steps:
            derived_unchecked = [s.strip() for s in request.unchecked_steps if s and s.strip()]
        elif request.all_checklist_steps:
            sel_set = {s.lower() for s in cleaned_selected}
            derived_unchecked = [
                s.strip() for s in request.all_checklist_steps if s and s.strip() and s.strip().lower() not in sel_set
            ]
        else:
            derived_unchecked = []

        eval_res = await evaluate_and_optimize_resolution(
            title=request.ticket_title,
            description=request.ticket_description,
            resolution_summary=resp.resolution_summary,
            requester_message=resp.requester_message,
            selected_steps=cleaned_selected,
            unchecked_steps=derived_unchecked,
            api_key=settings.groq_api_key,
            evaluator_model=settings.llm_model_evaluator,
            optimizer_model=settings.llm_model_optimizer,
            evaluator_temp=settings.llm_temp_evaluator,
            min_score=settings.evaluator_min_score,
            max_revisions=settings.evaluator_max_revisions,
            budget_sec=settings.evaluator_budget_sec,
            enabled=True,
        )
        resp.resolution_summary = eval_res.resolution_summary
        resp.requester_message = eval_res.requester_message
        resp.evaluator_verdict = eval_res.verdict
        resp.evaluator_passed = eval_res.evaluator_passed
        resp.revision_count = eval_res.revision_count
        resp.manual_review_required = eval_res.manual_review_required
        resp.evaluator_latency_ms = eval_res.evaluator_latency_ms
    else:
        resp.evaluator_verdict = EvaluatorVerdict(status="skipped", revision_summary="resolution_eval_skipped")
        resp.evaluator_passed = None

    return resp
