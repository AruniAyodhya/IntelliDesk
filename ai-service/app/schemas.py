from typing import Literal
from pydantic import BaseModel, Field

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


class AnalyseTicketRequest(BaseModel):
    title: str = Field(..., min_length=1, max_length=200)
    description: str = Field(..., min_length=1)
    impact: str = Field(default="Medium")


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
