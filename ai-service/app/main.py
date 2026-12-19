import asyncio
import hmac
import json
import time
from contextlib import asynccontextmanager
from datetime import datetime, timezone

from fastapi import Depends, FastAPI, Header, HTTPException, status

from app.agent.backend_client import BackendToolClient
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
    DuplicateTicketHint,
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
    "/api/ai/generate-resolution",
    response_model=GenerateResolutionResponse,
    dependencies=[Depends(verify_internal_api_key)],
)
def generate_resolution(request: GenerateResolutionRequest) -> GenerateResolutionResponse:
    try:
        return llm_service.generate_resolution(
            ticket_title=request.ticket_title,
            ticket_description=request.ticket_description,
            requester_name=request.requester_name,
            selected_steps=request.selected_steps,
            action_type=request.action_type,
        )
    except RuntimeError as exc:
        raise HTTPException(status_code=status.HTTP_503_SERVICE_UNAVAILABLE, detail=str(exc)) from exc
