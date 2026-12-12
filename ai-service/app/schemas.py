from typing import Literal
from pydantic import BaseModel, Field


class AnalyseTicketRequest(BaseModel):
    title: str = Field(..., min_length=1, max_length=200)
    description: str = Field(..., min_length=1)
    impact: str = Field(default="Medium")


class RetrieveGuidanceRequest(BaseModel):
    query: str = Field(..., min_length=1)
    top_k: int = Field(default=3, ge=1, le=10)


class SourceReference(BaseModel):
    article_id: int
    title: str
    retrieval_rank: int
    similarity_score: float


class AnalyseTicketResponse(BaseModel):
    predicted_category: str
    predicted_priority: str
    recommended_department: str
    confidence: float = Field(..., ge=0.0, le=1.0)
    confidence_band: Literal["High", "Medium", "Low"]
    rationale: str
    analyst_troubleshooting_steps: str
    requester_reply_draft: str
    suggested_draft: str
    sources: list[SourceReference]
    model_version: str


class RetrieveGuidanceResponse(BaseModel):
    query: str
    confidence_band: Literal["High", "Medium", "Low"]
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
