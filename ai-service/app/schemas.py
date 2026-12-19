from typing import Any, Literal
from pydantic import BaseModel, Field, field_validator

CategoryLiteral = Literal[
    "Hardware & Laptops",
    "Password & Access",
    "Printers & Peripherals",
    "Email & Outlook",
    "Network & VPN",
    "Business Systems",
]

PriorityLiteral = Literal["Low", "Medium", "High", "Critical"]

DepartmentLiteral = Literal[
    "IT Service Desk",
    "Network & Infrastructure",
    "Business Applications",
]

TicketStatusLiteral = Literal[
    "New",
    "Triaged",
    "Assigned",
    "In Progress",
    "Resolved",
    "Closed",
]

ConfidenceBandLiteral = Literal["High", "Medium", "Low"]

RouteName = Literal[
    "network_vpn_flow",
    "access_identity_flow",
    "hardware_flow",
    "software_app_flow",
    "out_of_scope_abstain",
]


class TraceStep(BaseModel):
    step: str
    status: Literal["ok", "fallback", "skipped", "error", "timeout"]
    detail: str
    latency_ms: float = 0.0


class ToolCallRecord(BaseModel):
    step: int
    tool_name: str
    args_summary: str
    status: Literal["ok", "unavailable", "error", "skipped", "duplicate"]
    result_count: int = 0
    latency_ms: float = 0.0
    cached_duplicate: bool = False


class SimilarTicketHint(BaseModel):
    ticketRef: str
    title: str
    category: str
    resolutionSummary: str
    resolvedAt: str = ""
    matchScore: float = 0.0


class DuplicateTicketHint(BaseModel):
    ticketRef: str
    title: str
    category: str
    status: str
    createdAt: str = ""
    summarySnippet: str = ""


class QueueAnalystLoad(BaseModel):
    analystId: int | str | None = None
    displayName: str
    activeTickets: int = 0


class QueueSnapshot(BaseModel):
    category: str
    openTicketCount: int = 0
    statusBreakdown: dict[str, int] = Field(default_factory=dict)
    defaultSlaTier: str = "Unknown"
    analysts: list[QueueAnalystLoad] = Field(default_factory=list)


class RoutingDecision(BaseModel):
    route_selected: RouteName
    route_confidence: float = Field(..., ge=0.0, le=1.0)
    routing_reason: str
    recommended_queue: str
    suggested_sla_tier: str
    used_fallback: bool = False
    trace_steps: list[TraceStep] = Field(default_factory=list)


class RouterLlmOutput(BaseModel):
    route_selected: RouteName
    route_confidence: float = Field(..., ge=0.0, le=1.0)
    routing_reason: str = Field(..., min_length=1)


class AnalyseTicketRequest(BaseModel):
    title: str = Field(..., min_length=1, max_length=200)
    description: str = Field(..., min_length=1)
    impact: str = Field(default="Medium")
    ticket_id: str | None = None
    requester_id: str | None = None

    @field_validator("ticket_id", "requester_id", mode="before")
    @classmethod
    def _coerce_optional_id(cls, value: Any) -> str | None:
        if value is None:
            return None
        text = str(value).strip()
        return text or None


class RetrieveGuidanceRequest(BaseModel):
    query: str = Field(..., min_length=1)
    top_k: int = Field(default=4, ge=1, le=10)


class SourceReference(BaseModel):
    article_id: int
    kb_id: str = ""
    title: str
    section: str = "full_body"
    excerpt: str = ""
    retrieval_rank: int
    similarity_score: float


class CitedArticle(BaseModel):
    kb_id: str
    article_id: int
    title: str
    section: str
    excerpt: str


class LlmTicketOutput(BaseModel):
    predicted_category: CategoryLiteral
    predicted_priority: PriorityLiteral
    recommended_department: DepartmentLiteral
    confidence: float = Field(..., ge=0.0, le=1.0)
    rationale: str = Field(..., min_length=1)
    analyst_troubleshooting_steps: str = Field(..., min_length=1)
    cited_kb_ids: list[str] = Field(default_factory=list)


class AnalyseTicketResponse(BaseModel):
    predicted_category: CategoryLiteral
    predicted_priority: PriorityLiteral
    recommended_department: DepartmentLiteral
    confidence: float = Field(..., ge=0.0, le=1.0)
    confidence_band: ConfidenceBandLiteral
    rationale: str
    analyst_troubleshooting_steps: str
    requester_reply_draft: str
    suggested_draft: str
    sources: list[SourceReference]
    cited_articles: list[CitedArticle] = Field(default_factory=list)
    max_similarity: float = 0.0
    abstention_triggered: bool = False
    low_kb_match: bool = False
    stripped_citations: list[str] = Field(default_factory=list)
    model_version: str
    route_selected: RouteName | None = None
    route_confidence: float | None = None
    routing_reason: str | None = None
    recommended_queue: str | None = None
    suggested_sla_tier: str | None = None
    injection_flagged: bool = False
    safety_flags: list[str] = Field(default_factory=list)
    preflight_ms: float | None = None
    total_latency_ms: float | None = None
    trace_steps: list[TraceStep] = Field(default_factory=list)
    agent_steps_used: int = 0
    agent_stop_reason: str | None = None
    tool_calls: list[ToolCallRecord] = Field(default_factory=list)
    similar_resolved_tickets: list[SimilarTicketHint] = Field(default_factory=list)
    possible_duplicate_tickets: list[DuplicateTicketHint] = Field(default_factory=list)
    queue_snapshot: QueueSnapshot | None = None


class RetrieveGuidanceResponse(BaseModel):
    query: str
    confidence_band: ConfidenceBandLiteral
    suggested_draft: str
    sources: list[SourceReference]


class FeedbackRequest(BaseModel):
    ticket_id: int
    analysis_id: int | None = None
    review_status: Literal["Accepted", "Edited", "Rejected"]
    predicted_category: str | None = None
    final_category: str | None = None
    predicted_priority: str | None = None
    final_priority: str | None = None
    notes: str | None = None


class FeedbackResponse(BaseModel):
    status: str
    logged_at: str


class HealthResponse(BaseModel):
    status: str
    loaded_articles: int
    loaded_chunks: int = 0
    embedding_model: str
    routing_enabled: bool = True
    agent_tools_enabled: bool = True
    agent_max_steps: int = 3


class AgentPreviewResponse(BaseModel):
    route_selected: RouteName
    route_confidence: float = Field(..., ge=0.0, le=1.0)
    routing_reason: str
    recommended_queue: str
    suggested_sla_tier: str
    injection_flagged: bool = False
    safety_flags: list[str] = Field(default_factory=list)
    max_similarity: float = 0.0
    retrieved_kb_ids: list[str] = Field(default_factory=list)
    agent_steps_used: int = 0
    agent_stop_reason: str | None = None
    tool_calls: list[ToolCallRecord] = Field(default_factory=list)
    similar_resolved_tickets: list[SimilarTicketHint] = Field(default_factory=list)
    possible_duplicate_tickets: list[DuplicateTicketHint] = Field(default_factory=list)
    queue_snapshot: QueueSnapshot | None = None
    preflight_ms: float = 0.0
    agent_loop_ms: float = 0.0
    total_latency_ms: float = 0.0
    trace_steps: list[TraceStep] = Field(default_factory=list)


class RoutePreviewResponse(BaseModel):
    route_selected: RouteName
    route_confidence: float = Field(..., ge=0.0, le=1.0)
    routing_reason: str
    recommended_queue: str
    suggested_sla_tier: str
    injection_flagged: bool = False
    safety_flags: list[str] = Field(default_factory=list)
    max_similarity: float = 0.0
    preflight_ms: float = 0.0
    total_latency_ms: float = 0.0
    trace_steps: list[TraceStep] = Field(default_factory=list)


class GenerateResolutionRequest(BaseModel):
    ticket_title: str = Field(..., min_length=1)
    ticket_description: str = Field(..., min_length=1)
    requester_name: str = Field(..., min_length=1)
    selected_steps: list[str] = Field(default_factory=list)
    action_type: Literal["resolve", "close"] = "resolve"


class GenerateResolutionResponse(BaseModel):
    resolution_summary: str
    requester_message: str


class ReindexArticleInput(BaseModel):
    article_id: int
    title: str
    category: str
    body: str
    status: str = "Published"
    is_published: bool | None = None


class ReindexRequest(BaseModel):
    articles: list[ReindexArticleInput] = Field(default_factory=list)


class ReindexResponse(BaseModel):
    status: str
    indexed_articles: int
    indexed_chunks: int
