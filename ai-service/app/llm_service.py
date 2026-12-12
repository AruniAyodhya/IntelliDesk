import json
from typing import Any

from groq import Groq

from app.schemas import (
    AnalyseTicketResponse,
    GenerateResolutionResponse,
    SourceReference,
)

ALLOWED_CATEGORIES = (
    "Hardware & Laptops",
    "Password & Access",
    "Printers & Peripherals",
    "Email & Outlook",
    "Network & VPN",
    "Business Systems",
)

ALLOWED_PRIORITIES = ("Low", "Medium", "High", "Critical")

ALLOWED_DEPARTMENTS = (
    "IT Service Desk",
    "Network & Infrastructure",
    "Business Applications",
)

LOW_CONFIDENCE_ANALYST_STEPS = (
    "No sufficiently grounded knowledge base article matched this ticket. "
    "Manual analyst investigation is required before taking action."
)

LOW_CONFIDENCE_REQUESTER_REPLY = (
    "Hi,\n\n"
    "Thank you for contacting the IT Service Desk. We have received your ticket and an analyst "
    "is currently reviewing your request. We will follow up with you shortly.\n\n"
    "Best regards,\nLDS IT Service Desk"
)

LOW_CONFIDENCE_DRAFT = LOW_CONFIDENCE_ANALYST_STEPS


class LlmService:
    """Groq LLM classification and KB-grounded response drafting service."""

    def __init__(self, api_key: str, model_name: str = "openai/gpt-oss-120b") -> None:
        self.api_key = api_key
        self.model_name = model_name
        self._client = Groq(api_key=api_key) if api_key else None

    def analyse_ticket(
        self,
        title: str,
        description: str,
        impact: str,
        retrieved_articles: list[dict[str, Any]],
    ) -> AnalyseTicketResponse:
        client = self._require_client()
        max_similarity = max((a["similarity_score"] for a in retrieved_articles), default=0.0)

        kb_context = self._format_kb_context(retrieved_articles)
        system_prompt = (
            "You are an IT Service Management triage assistant for Lanka Distribution Services (LDS). "
            "Your job is advisory only: classify the ticket, suggest priority and support department, "
            "and produce TWO distinct outputs: "
            "(1) internal technical troubleshooting steps for the IT Support analyst grounded ONLY in the provided Knowledge Base articles, and "
            "(2) a concise, polite, non-technical reply draft addressed to the employee. "
            "Never invent steps, policies, or URLs not present in the provided articles. "
            "Respond strictly with a valid JSON object matching the requested schema."
        )

        user_prompt = f"""Analyze the following IT support ticket and the top retrieved Knowledge Base articles.

TICKET:
- Title: {title}
- Description: {description}
- Reported Impact: {impact}

RETRIEVED KNOWLEDGE BASE ARTICLES:
{kb_context}

ALLOWED VALUES:
- predicted_category: {list(ALLOWED_CATEGORIES)}
- predicted_priority: {list(ALLOWED_PRIORITIES)}
- recommended_department: {list(ALLOWED_DEPARTMENTS)}

Return a JSON object with these exact keys:
{{
  "predicted_category": "<one of the allowed categories>",
  "predicted_priority": "<one of Low, Medium, High, Critical>",
  "recommended_department": "<one of the allowed departments>",
  "confidence": <float between 0.0 and 1.0>,
  "rationale": "<brief explanation of classification and priority>",
  "analyst_troubleshooting_steps": "<numbered technical step-by-step checklist for the IT Support analyst, grounded ONLY in the retrieved KB articles; if articles are insufficient, state that manual analyst investigation is required>",
  "requester_reply_draft": "<concise, polite, non-technical message addressed to the employee acknowledging the issue, asking for Quick Assist/remote session availability or confirming next steps—NO technical commands or internal KB steps>"
}}"""

        completion = client.chat.completions.create(
            model=self.model_name,
            temperature=0.1,
            response_format={"type": "json_object"},
            messages=[
                {"role": "system", "content": system_prompt},
                {"role": "user", "content": user_prompt},
            ],
        )

        raw_content = completion.choices[0].message.content or "{}"
        parsed = json.loads(raw_content)

        category = self._coerce_allowed(parsed.get("predicted_category"), ALLOWED_CATEGORIES, "Hardware & Laptops")
        priority = self._coerce_allowed(parsed.get("predicted_priority"), ALLOWED_PRIORITIES, "Medium")
        department = self._coerce_allowed(parsed.get("recommended_department"), ALLOWED_DEPARTMENTS, "IT Service Desk")

        raw_conf = parsed.get("confidence", 0.5)
        try:
            confidence = round(max(0.0, min(1.0, float(raw_conf))), 4)
        except (TypeError, ValueError):
            confidence = 0.5

        confidence_band = self.compute_confidence_band(confidence, max_similarity)
        rationale = str(parsed.get("rationale") or "Classification generated from ticket text and KB similarity.")
        analyst_steps = str(parsed.get("analyst_troubleshooting_steps") or "").strip()
        requester_reply = str(parsed.get("requester_reply_draft") or "").strip()

        if confidence_band == "Low" or not analyst_steps:
            analyst_steps = LOW_CONFIDENCE_ANALYST_STEPS
        if confidence_band == "Low" or not requester_reply:
            requester_reply = LOW_CONFIDENCE_REQUESTER_REPLY

        sources = [
            SourceReference(
                article_id=a["article_id"],
                title=a["title"],
                retrieval_rank=a["retrieval_rank"],
                similarity_score=a["similarity_score"],
            )
            for a in retrieved_articles
        ]

        return AnalyseTicketResponse(
            predicted_category=category,
            predicted_priority=priority,
            recommended_department=department,
            confidence=confidence,
            confidence_band=confidence_band,
            rationale=rationale,
            analyst_troubleshooting_steps=analyst_steps,
            requester_reply_draft=requester_reply,
            suggested_draft=requester_reply,
            sources=sources,
            model_version=self.model_name,
        )

    def draft_guidance(
        self,
        query: str,
        retrieved_articles: list[dict[str, Any]],
    ) -> tuple[str, str]:
        max_similarity = max((a["similarity_score"] for a in retrieved_articles), default=0.0)
        if max_similarity < 0.35 or not retrieved_articles:
            return "Low", LOW_CONFIDENCE_DRAFT

        client = self._require_client()
        kb_context = self._format_kb_context(retrieved_articles)

        completion = client.chat.completions.create(
            model=self.model_name,
            temperature=0.1,
            response_format={"type": "json_object"},
            messages=[
                {
                    "role": "system",
                    "content": (
                        "You are an IT support assistant. Summarize troubleshooting guidance grounded ONLY "
                        "in the provided Knowledge Base articles. Cite article IDs where helpful. "
                        "Return JSON: {\"suggested_draft\": \"...\"}."
                    ),
                },
                {
                    "role": "user",
                    "content": f"Query: {query}\n\nArticles:\n{kb_context}",
                },
            ],
        )

        raw_content = completion.choices[0].message.content or "{}"
        parsed = json.loads(raw_content)
        draft = str(parsed.get("suggested_draft") or "").strip() or LOW_CONFIDENCE_DRAFT
        band = "High" if max_similarity >= 0.60 else "Medium"
        return band, draft

    def generate_resolution(
        self,
        ticket_title: str,
        ticket_description: str,
        requester_name: str,
        selected_steps: list[str],
        action_type: str,
    ) -> GenerateResolutionResponse:
        client = self._require_client()
        steps_text = (
            "\n".join(f"- {step}" for step in selected_steps if step.strip())
            if selected_steps
            else "(No specific checklist steps selected; summarize based on the ticket context.)"
        )
        action_label = "resolution" if action_type == "resolve" else "ticket closure"

        system_prompt = (
            "You are an IT Service Management assistant for Lanka Distribution Services (LDS). "
            "Given a ticket and the troubleshooting steps performed by the IT Support analyst, "
            "generate TWO concise outputs in strict JSON: "
            "(1) 'resolution_summary': a professional technical summary of actions taken for internal ticket history, and "
            "(2) 'requester_message': a polite, clear, non-technical message addressed to the requester confirming "
            f"{action_label}. Do not include raw CLI commands or internal jargon in 'requester_message'."
        )

        user_prompt = f"""Generate a {action_label} summary and requester message.

TICKET:
- Title: {ticket_title}
- Description: {ticket_description}
- Requester: {requester_name}
- Action Type: {action_type}

STEPS PERFORMED BY ANALYST:
{steps_text}

Return JSON with exact keys:
{{
  "resolution_summary": "<concise internal summary of root cause / actions taken>",
  "requester_message": "<polite non-technical message addressed to {requester_name}>"
}}"""

        completion = client.chat.completions.create(
            model=self.model_name,
            temperature=0.2,
            response_format={"type": "json_object"},
            messages=[
                {"role": "system", "content": system_prompt},
                {"role": "user", "content": user_prompt},
            ],
        )

        raw_content = completion.choices[0].message.content or "{}"
        parsed = json.loads(raw_content)

        summary = str(parsed.get("resolution_summary") or "").strip()
        if not summary:
            summary = f"Completed {action_label} for '{ticket_title}'."

        requester_msg = str(parsed.get("requester_message") or "").strip()
        if not requester_msg:
            if action_type == "close":
                requester_msg = (
                    f"Hi {requester_name},\n\n"
                    f"Your ticket regarding '{ticket_title}' has now been closed. "
                    "Please let us know if you need any further assistance.\n\n"
                    "Best regards,\nLDS IT Service Desk"
                )
            else:
                requester_msg = (
                    f"Hi {requester_name},\n\n"
                    f"Your issue regarding '{ticket_title}' has been resolved. "
                    "Please verify everything is working as expected and let us know if you need further help.\n\n"
                    "Best regards,\nLDS IT Service Desk"
                )

        return GenerateResolutionResponse(
            resolution_summary=summary,
            requester_message=requester_msg,
        )

    @staticmethod
    def compute_confidence_band(confidence: float, max_similarity: float) -> str:
        if max_similarity < 0.35 or confidence < 0.60:
            return "Low"
        if confidence >= 0.80:
            return "High"
        return "Medium"

    def _require_client(self) -> Groq:
        if self._client is None:
            raise RuntimeError("GROQ_API_KEY is not configured.")
        return self._client

    @staticmethod
    def _coerce_allowed(value: Any, allowed: tuple[str, ...], default: str) -> str:
        if isinstance(value, str):
            for item in allowed:
                if item.lower() == value.strip().lower():
                    return item
        return default

    @staticmethod
    def _format_kb_context(articles: list[dict[str, Any]]) -> str:
        if not articles:
            return "(No articles retrieved)"
        blocks = []
        for a in articles:
            blocks.append(
                f"[Article #{a['article_id']} | Category: {a['category']} | "
                f"Similarity: {a['similarity_score']:.3f}]\n"
                f"Title: {a['title']}\n"
                f"Steps: {a['body']}"
            )
        return "\n\n".join(blocks)
