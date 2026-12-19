# IntelliDesk — AI-Powered IT Service Management System

IntelliDesk is an internal enterprise IT Service Management (ITSM) portal designed for **Lanka Distribution Services (LDS)**. It centralizes employee incident reporting, role-based triage and resolution workflows, knowledge base management, operational analytics, and **human-in-the-loop AI advisory** powered by hybrid RAG retrieval, Groq LLM, and multi-layer hallucination-reduction guardrails.

---

## Architecture & Tech Stack

| Component | Technology | Responsibility |
| :--- | :--- | :--- |
| **Frontend** | React 19, TypeScript, Vite, Tailwind CSS, Recharts, Lucide | Role-based UI for Employees, IT Support Analysts, and Admins |
| **Backend API** | ASP.NET Core 8 (Clean Architecture: `Domain`, `Application`, `Infrastructure`, `API`) | JWT authentication, RBAC, ticket lifecycle, file uploads, audit logging, KB sync, and AI verification/orchestration |
| **Database** | Oracle Database Free (`gvenzl/oracle-free:23-slim`) + Oracle EF Core | System of record for users, tickets, history, comments, attachments, KB articles, AI analyses (`CitedArticlesJson` stored as `NCLOB`), and audit logs |
| **AI Microservice** | Python FastAPI, `sentence-transformers` (`all-MiniLM-L6-v2`), NumPy, pure-Python BM25 + RRF, Groq (`llama-3.3-70b-versatile`) | Hybrid RAG retrieval, dynamic KB reindexing, constrained Groq prompting, strict Pydantic validation, and guarded drafting |

---

## Key Features

- **Authentication & RBAC:** JWT Bearer authentication with BCrypt password hashing and role-based access (`Employee`, `IT_Support`, `Admin`).
- **Employee Self-Service Portal:** Submit tickets with category, business impact, and drag-and-drop file attachments (`.png`, `.jpg`, `.pdf`, `.txt`, `.docx`, max 5 MB); track ticket timeline; post replies; and reopen resolved tickets within 3 business days.
- **IT Support Workspace & Lifecycle:** Searchable/filterable ticket queue, technician assignment, status lifecycle (`New` → `Triaged` → `Assigned` → `In Progress` → `Resolved` → `Closed`), internal notes vs. public replies, and Smart Resolve/Close modals.
- **Human-in-the-Loop AI Advisory Panel:**
  - Automatically analyses new tickets in the background (with a manual **Run AI Analysis** trigger if needed).
  - Retrieves grounded context via hybrid dense (`all-MiniLM-L6-v2`, L2-normalized) + lexical BM25 search fused with Reciprocal Rank Fusion (RRF), with a similarity-threshold abstention gate.
  - Protects against prompt injection via XML-style delimiter isolation, uses separated temperatures for structured triage vs. email drafting, validates Groq output with strict Pydantic enums, strips ungrounded citations, and calibrates confidence objectively.
  - Validates AI outputs against Oracle DB tables and logs abstentions, stripped citations, and analyst feedback (`AI_FEEDBACK_ACCEPTED` / `EDITED` / `REJECTED`) in `AUDIT_LOGS`, plus exposes aggregate feedback rates at `GET /api/reports/ai-feedback`.
  - Surfaces an amber **Low KB Match — Verify Manually** warning banner, clickable cited KB chips/excerpts, and separates **1. Analyst Troubleshooting Guide (Internal Only)** (unchecked-by-default interactive checklist) from **2. Requester Email Draft** (editable with duplicate-send protection).
  - Generates tailored **Resolution Summaries** and **Closing Messages** locked strictly to the analyst's checked troubleshooting steps.
  - AI output is strictly advisory—human analysts must review, accept, edit, or reject suggestions.
- **Knowledge Base & Admin:** Draft/publish/archive workflow for KB articles (`IT_Support` / `Admin`) with automatic non-blocking `POST /api/ai/reindex` sync to `ai-service` on publish and archive, user management with auto-generated `EMP-XXX` employee numbers, user activation/deactivation safeguards, audit logs, and operational reports.
- **User Profile:** Update display name, change password, and upload profile avatars (`wwwroot/uploads/avatars`).

---

## AI Guardrails & Hallucination Reduction

IntelliDesk applies defense-in-depth guardrails across retrieval, prompting, validation, persistence, and UI review:

| Layer | Safeguard | What It Prevents |
| :--- | :--- | :--- |
| **Retrieval** | Section-based KB chunking, L2-normalized `all-MiniLM-L6-v2` embeddings + pure-Python BM25 fused via RRF | Missed exact error codes (e.g., `Error 809`, IPs) and semantic mismatches |
| **Abstention Gate** | Blocks KB-grounded generation when `max_similarity < RAG_MIN_SIMILARITY` (default `0.40`) | Confident troubleshooting advice on out-of-scope or unanswerable tickets |
| **Dynamic KB Sync** | `POST /api/ai/reindex` (protected by `X-Internal-API-Key`) atomically swaps only `Published` articles in memory | Stale, draft, or archived KB articles influencing AI answers |
| **Prompting** | Delimiter isolation (`<ticket_title>`, `<ticket_description>`, `<kb_article>`, `<selected_steps>`), separated temperatures (`0.1` structured / `0.25` email), and explicit abstention rules | Prompt injection, fabricated URLs/IPs/phone numbers, and over-creative triage |
| **Schema & Citations** | Strict Pydantic `Literal` enums (1 retry + fallback), `validate_citations(...)`, and `calibrate_confidence(...)` | Invalid categories/priorities, hallucinated KB IDs, and inflated confidence scores |
| **Backend Verification** | Oracle DB enum & KB ID verification, `AUDIT_LOGS` tracking (`AI_ABSTENTION`, `AI_CITATIONS_STRIPPED`, `AI_REINDEX_WARNING`, `AI_FEEDBACK_*`), and checked-steps-only resolution forwarding | Unverified AI output persisted to Oracle or unperformed actions claimed as completed |
| **UI Review** | Amber **Low KB Match — Verify Manually** banner, clickable KB citation excerpts, unchecked-by-default checklist, editable email drafts, and accept/edit/reject feedback | Analysts blindly trusting ungrounded advice or sending unreviewed replies |

`AI_ANALYSES` persists guardrail diagnostics alongside each analysis: `MaxSimilarity`, `AbstentionTriggered`, `LowKbMatch`, `StrippedCitationsJson`, and `CitedArticlesJson` (stored as `NCLOB` in Oracle to avoid the `NVARCHAR2` 2000-character limit).

---

## Repository Structure

```text
IntelliDesk/
├── ai-service/                 # Python FastAPI RAG + Groq AI microservice
│   ├── app/
│   │   ├── data/kb_articles.json
│   │   ├── config.py
│   │   ├── llm_service.py
│   │   ├── main.py
│   │   ├── rag_service.py
│   │   └── schemas.py
│   ├── eval/
│   │   ├── eval_cases.json
│   │   └── run_eval.py
│   ├── .env.example
│   └── requirements.txt
├── backend/                    # ASP.NET Core 8 Clean Architecture solution
│   ├── IntelliDesk.Domain/
│   ├── IntelliDesk.Application/
│   ├── IntelliDesk.Infrastructure/
│   ├── IntelliDesk.API/
│   └── IntelliDesk.sln
├── frontend/                   # React + TypeScript + Tailwind CSS SPA
│   ├── public/logo.png
│   ├── src/
│   └── package.json
├── docker-compose.yml          # Oracle Database Free container
├── .gitignore
└── README.md
```

---

## Getting Started (Local Development)

### Prerequisites
- Docker Desktop (for Oracle Database Free)
- .NET 8 SDK
- Python 3.10+
- Node.js 18+ and npm
- A Groq API key (`GROQ_API_KEY`)

### 1. Start Oracle Database
```powershell
docker compose up -d
```
Wait for `intellidesk-oracle` to finish initializing on `localhost:1521/FREEPDB1`.

### 2. Start the Python FastAPI AI Service
```powershell
python -m venv .venv
.\.venv\Scripts\Activate.ps1
pip install -r ai-service\requirements.txt
```
Copy `ai-service\.env.example` to `ai-service\.env` and set your `GROQ_API_KEY`:
```env
GROQ_API_KEY=your_groq_api_key_here
INTERNAL_API_KEY=intellidesk-internal-secret-2026
RAG_MIN_SIMILARITY=0.40
RAG_TOP_K=4
RRF_K=60
LLM_TEMP_STRUCTURED=0.1
LLM_TEMP_EMAIL=0.25
```
Run the AI service on port `8000`:
```powershell
cd ai-service
..\.venv\Scripts\uvicorn app.main:app --host 0.0.0.0 --port 8000 --reload
```
Health check: `http://localhost:8000/api/ai/health`

### 3. Start the ASP.NET Core 8 API
`DbInitializer.SeedAsync` automatically applies EF Core migrations, ensures backward-compatible Oracle schema additions (including `CitedArticlesJson` as `NCLOB`, `MaxSimilarity`, `AbstentionTriggered`, `LowKbMatch`, and `StrippedCitationsJson` on `AI_ANALYSES`), and seeds roles, statuses, departments, categories, 18 KB articles, and demo users on startup.

Ensure `AiService:BaseUrl` and `AiService:InternalApiKey` in `backend/IntelliDesk.API/appsettings.Development.json` match the FastAPI service URL and `INTERNAL_API_KEY` in `ai-service/.env`.
```powershell
cd backend\IntelliDesk.API
dotnet run
```
Swagger UI is available in Development mode at `/swagger`.

### 4. Start the React Frontend
```powershell
cd frontend
npm install
npm run dev
```
Note: Verify `API_ORIGIN` in `frontend/src/api/apiClient.ts` matches the URL/port your ASP.NET Core API is listening on.

---

## AI Evaluation Benchmark

`ai-service/eval/run_eval.py` evaluates retrieval quality, abstention gating, citation validity, and resolution faithfulness against `ai-service/eval/eval_cases.json` (36 cases: 26 in-scope grounded in `kb_articles.json` and 10 out-of-scope cases marked `expected_abstain: true`).

Run offline retrieval-only evaluation (no Groq API key required):
```powershell
.\.venv\Scripts\python.exe ai-service\eval\run_eval.py --retrieval-only
```

Run full end-to-end evaluation (requires `GROQ_API_KEY` in `ai-service\.env`):
```powershell
.\.venv\Scripts\python.exe ai-service\eval\run_eval.py
```

Metrics reported:
- **Retrieval Recall@K** (`retrieval_recall_at_k_pct`) — share of in-scope tickets where an expected KB article appears in top-K.
- **Abstention Accuracy** (`abstention_accuracy_pct`) — accuracy of `max_similarity < RAG_MIN_SIMILARITY` (and LLM abstention in full mode).
- **Citation Validity Rate** (full mode) — before and after programmatic `validate_citations` filtering, plus `stripped_citations_total`.
- **Resolution Faithfulness** (full mode) — verifies generated resolutions do not claim explicitly unchecked steps were performed.

Latest verified `--retrieval-only` run (`rag_top_k=4`, `rag_min_similarity=0.4`, saved to ignored `ai-service/eval/last_eval_report.json`):
- **Retrieval Recall@K:** `100.0%`
- **Abstention Accuracy:** `97.22%`

---

## Seeded Demo Accounts

All seeded accounts use the password **`Password@123`**:

| Role | Email | Capabilities |
| :--- | :--- | :--- |
| **Admin** | `admin@lds.lk` | Full access: users, categories, departments, KB publishing, reports, audit logs, ticket workspace |
| **IT Support** | `support@lds.lk` | Ticket queue, triage/assignment, AI advisory & resolution drafting, KB drafting, reports |
| **Employee** | `employee@lds.lk` | Submit tickets & attachments, view own ticket timeline, reply, reopen resolved tickets within 3 business days |
