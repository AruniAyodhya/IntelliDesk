# IntelliDesk — AI-Powered IT Service Management System

IntelliDesk is an internal enterprise IT Service Management (ITSM) portal designed for **Lanka Distribution Services (LDS)**. It centralizes employee incident reporting, role-based triage and resolution workflows, knowledge base management, operational analytics, and **human-in-the-loop AI advisory** powered by local RAG embeddings and Groq LLM.

---

## Architecture & Tech Stack

| Component | Technology | Responsibility |
| :--- | :--- | :--- |
| **Frontend** | React 19, TypeScript, Vite, Tailwind CSS, Recharts, Lucide | Role-based UI for Employees, IT Support Analysts, and Admins |
| **Backend API** | ASP.NET Core 8 (Clean Architecture: `Domain`, `Application`, `Infrastructure`, `API`) | JWT authentication, RBAC, ticket lifecycle, file uploads, audit logging, and AI orchestration |
| **Database** | Oracle Database Free (`gvenzl/oracle-free:23-slim`) + Oracle EF Core | System of record for users, tickets, history, comments, attachments, KB articles, AI analyses, and audit logs |
| **AI Microservice** | Python FastAPI, `sentence-transformers` (`all-MiniLM-L6-v2`), NumPy, Groq (`llama-3.3-70b-versatile`) | Advisory ticket classification, priority prediction, KB-grounded analyst checklists, and requester reply/resolution drafting |

---

## Key Features

- **Authentication & RBAC:** JWT Bearer authentication with BCrypt password hashing and role-based access (`Employee`, `IT_Support`, `Admin`).
- **Employee Self-Service Portal:** Submit tickets with category, business impact, and drag-and-drop file attachments (`.png`, `.jpg`, `.pdf`, `.txt`, `.docx`, max 5 MB); track ticket timeline; post replies; and reopen resolved tickets within 3 business days.
- **IT Support Workspace & Lifecycle:** Searchable/filterable ticket queue, technician assignment, status lifecycle (`New` → `Triaged` → `Assigned` → `In Progress` → `Resolved` → `Closed`), internal notes vs. public replies, and Smart Resolve/Close modals.
- **Human-in-the-Loop AI Advisory Panel:**
  - Automatically analyses new tickets in the background (with a manual **Run AI Analysis** trigger if needed).
  - Separates **1. Analyst Troubleshooting Guide (Internal Only)** (interactive checklist) from **2. Requester Email Draft** (editable with duplicate-send protection).
  - Generates tailored **Resolution Summaries** and **Closing Messages** from checked troubleshooting steps.
  - AI output is strictly advisory—human analysts must review, accept, edit, or reject suggestions.
- **Knowledge Base & Admin:** Draft/publish workflow for KB articles (`IT_Support` / `Admin`), user management with auto-generated `EMP-XXX` employee numbers, user activation/deactivation safeguards, audit logs, and operational reports.
- **User Profile:** Update display name, change password, and upload profile avatars (`wwwroot/uploads/avatars`).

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
```
Run the AI service on port `8000`:
```powershell
cd ai-service
..\.venv\Scripts\uvicorn app.main:app --host 0.0.0.0 --port 8000 --reload
```
Health check: `http://localhost:8000/api/ai/health`

### 3. Start the ASP.NET Core 8 API
`DbInitializer.SeedAsync` automatically applies EF Core migrations and seeds roles, statuses, departments, categories, 18 KB articles, and demo users on startup.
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

## Seeded Demo Accounts

All seeded accounts use the password **`Password@123`**:

| Role | Email | Capabilities |
| :--- | :--- | :--- |
| **Admin** | `admin@lds.lk` | Full access: users, categories, departments, KB publishing, reports, audit logs, ticket workspace |
| **IT Support** | `support@lds.lk` | Ticket queue, triage/assignment, AI advisory & resolution drafting, KB drafting, reports |
| **Employee** | `employee@lds.lk` | Submit tickets & attachments, view own ticket timeline, reply, reopen resolved tickets within 3 business days |
