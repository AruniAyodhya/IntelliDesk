from pathlib import Path
from pydantic_settings import BaseSettings, SettingsConfigDict


class Settings(BaseSettings):
    groq_api_key: str = ""
    internal_api_key: str = "intellidesk-internal-secret-2026"
    embedding_model: str = "all-MiniLM-L6-v2"
    groq_model: str = "llama-3.3-70b-versatile"
    rag_min_similarity: float = 0.40
    rag_top_k: int = 4
    rrf_k: int = 60
    llm_temp_structured: float = 0.1
    llm_temp_email: float = 0.25
    routing_enabled: bool = True
    llm_model_router: str = "llama-3.3-70b-versatile"
    llm_temp_router: float = 0.0
    router_min_confidence: float = 0.60
    preflight_timeout_sec: float = 10.0
    agent_tools_enabled: bool = True
    agent_max_steps: int = 3
    agent_tool_timeout_sec: float = 5.0
    agent_total_budget_sec: float = 25.0
    backend_internal_url: str = "http://localhost:5243"
    llm_model_agent: str = "llama-3.3-70b-versatile"
    llm_temp_agent: float = 0.0
    evaluator_enabled: bool = True
    evaluator_on_resolution: bool = True
    llm_model_evaluator: str = "llama-3.3-70b-versatile"
    llm_model_optimizer: str = "llama-3.3-70b-versatile"
    llm_temp_evaluator: float = 0.0
    evaluator_min_score: float = 0.75
    evaluator_max_revisions: int = 1
    evaluator_budget_sec: float = 15.0
    evaluator_confidence_cap: float = 0.50
    kb_path: Path = Path(__file__).resolve().parent / "data" / "kb_articles.json"
    feedback_log_path: Path = Path(__file__).resolve().parent.parent / "feedback_log.jsonl"

    model_config = SettingsConfigDict(
        env_file=Path(__file__).resolve().parent.parent / ".env",
        env_file_encoding="utf-8",
        extra="ignore",
    )


settings = Settings()
