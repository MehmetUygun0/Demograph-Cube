# Demograph Cube

[![.NET 11](https://img.shields.io/badge/.NET-11-512BD4?style=flat-square&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![Next.js 16](https://img.shields.io/badge/Next.js-16-000000?style=flat-square&logo=nextdotjs&logoColor=white)](https://nextjs.org/)
[![React 19](https://img.shields.io/badge/React-19-61DAFB?style=flat-square&logo=react&logoColor=black)](https://react.dev/)
[![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?style=flat-square&logo=docker&logoColor=white)](docker-compose.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-green?style=flat-square)](LICENSE)
[![CI](https://img.shields.io/github/actions/workflow/status/MehmetUygun0/Demograph-Cube/ci.yml?branch=main&style=flat-square&logo=githubactions&logoColor=white&label=CI)](https://github.com/MehmetUygun0/Demograph-Cube/actions/workflows/ci.yml)

**Language / Dil:** **EN** | [TR](README.tr.md)

**Demograph Cube** is a full-stack analytics application that queries a Turkish demographic data warehouse (`TrCube`) on Microsoft SQL Server using natural-language Turkish prompts, streams real-time execution progress, and renders interactive charts and dashboards tailored to the returned data structure.

---

## Key Features

- **Natural Language → EF Core LINQ Pipeline:** Uses the OpenAI Responses API to first select the most relevant data warehouse table/view (`EntityTypes`), then generate a read-only LINQ query constrained strictly to that schema.
- **Query Security Auditing & Roslyn Execution:** Generated queries are validated by `QueryAuditingService`, compiled via `CSharpScript` (Roslyn), and cached in `IMemoryCache`.
- **Real-Time Progress Streaming (SSE):** `POST /api/prompt/stream` streams table discovery, query generation, and database execution steps live to the UI.
- **Smart & Dynamic Visualization:** Time-series datasets render with the built-in `TimeSeriesDashboard` template at zero AI cost; other data shapes use the first 2 sample records to generate a dynamic TSX/Recharts dashboard, safely transpiled and executed in the browser with `Sucrase`.
- **API Resilience:** `PromptRequest` input validation (2–1000 characters), IP-based Rate Limiting (`429`), and database/AI health checks (`GET /api/health`).

---

## Tech Stack

| Layer | Technologies |
| --- | --- |
| **Backend** | .NET 11 (`DemographCube.Api`), ASP.NET Core Web API, Entity Framework Core 11 (SQL Server), Roslyn (`Microsoft.CodeAnalysis.CSharp.Scripting`), OpenAPI |
| **Frontend & BFF** | Next.js 16 (App Router), React 19, TypeScript, Tailwind CSS, Recharts, Sucrase, Lucide React |
| **Testing** | xUnit, Moq, Microsoft.EntityFrameworkCore.InMemory |
| **Infrastructure** | Docker, Docker Compose |

---

## Project Structure

```text
Demograph Cube/
├── backend/                     # .NET 11 Web API
│   ├── Controllers/             # PromptController, HealthController, TestController
│   ├── Data/                    # TrCubeContext (EF Core DbContext)
│   ├── DTOs/                    # EntityTypes, PromptRequest/Response, FindModelResponse
│   ├── Entities/                # 17 Cube, Dim, Fact, and View models
│   └── Services/                # OpenAiResponsesClient, FindModel, GenerateQuery, Auditing, MainService
├── frontend/                    # Next.js 16 UI and BFF routes
│   └── src/
│       ├── app/api/             # /api/prompt, /api/prompt/stream, /api/visualize
│       ├── components/          # GeminiChatWorkspace, DynamicDashboardRenderer, chart components
│       └── lib/                 # dynamicDashboard.ts, jsonSampler.ts
├── tests/                       # Backend xUnit + Moq unit tests
├── docs/
│   ├── SRS.md                   # Software Requirements Specification (TR)
│   └── Architecture.md          # System Architecture, Diagrams & Database Catalog (TR)
└── docker-compose.yml           # Backend and Frontend orchestration (external MSSQL connection)
```

---

## Setup & Configuration

### 1. Environment Variables

1. **Backend (`backend/.env`):**
   Create/update `backend/.env` based on `backend/.env.example`:
   ```env
   FRONTEND_URL=http://localhost:3000
   AI__ApiKey=sk-...
   AI__BaseUrl=https://api.openai.com/v1/responses
   AI__Model=gpt-5-nano
   AI__FindModel=gpt-4.1-mini
   AI__ReasoningEffort=low
   AI__ServiceTier=fast
   AI__MaxOutputTokens=2500
   RateLimiting__PermitLimit=20
   RateLimiting__WindowSeconds=60
   ```
   > **Note:** Local development uses `DefaultConnection` in `backend/appsettings.json` (`Server=localhost;Database=TrCube;Trusted_Connection=True;TrustServerCertificate=True;`); real API keys are never committed to the repository.

2. **Frontend (`frontend/.env.local`):**
   Create `frontend/.env.local` based on `frontend/.env.example` (`AI_API_KEY` and `NEXT_PUBLIC_API_URL=http://localhost:5208`).

---

## Running the Application

### Option A: Local Development

**Backend:**
```powershell
dotnet run --project backend/DemographCube.Api.csproj
```
Default URL: `http://localhost:5208` (OpenAPI JSON: `/openapi/v1.json`, Health: `/api/health`)

**Frontend:**
```powershell
cd frontend
npm install
npm run dev
```
Open `http://localhost:3000` in your browser.

### Option B: Docker Compose (with Local/External MSSQL)

The database is not bundled inside a container; the backend container connects to SQL Server on the host machine via `host.docker.internal`.

1. Ensure TCP/IP (port `1433`) and SQL Server Authentication are enabled on your host SQL Server.
2. Update `ConnectionStrings__DefaultConnection` in `docker-compose.yml` (or `DOCKER_DB_CONNECTION` in a root `.env` file) with your SQL credentials:
   ```text
   Server=host.docker.internal,1433;Database=TrCube;User Id=sa;Password=YOUR_PASSWORD;TrustServerCertificate=True;
   ```
3. Build and start the containers:
   ```powershell
   docker compose up --build
   ```
   - Frontend: `http://localhost:3000`
   - Backend API: `http://localhost:5208`
   - Health Check: `http://localhost:5208/api/health`

---

## Running Tests

Backend unit tests live under `tests/` (`xUnit` + `Moq` + `EF Core InMemory`):

```powershell
dotnet test tests/DemographCube.Api.Tests.csproj
```

Covered services:
- `QueryAuditingServiceTests` (safe LINQ queries, mutation/DDL/system-call blocking)
- `OpenAiResponsesClientTests` (auth headers, payload, error codes, envelope parsing)
- `FindModelServiceTests` (JSON schema parsing, missing/malformed responses, API errors)
- `GenerateQueryWithAIServiceTests` (schema injection, query parsing, error handling)
- `MainServiceTests` (pipeline flow, status callback ordering, Roslyn query execution)

---

## Documentation

- [Software Requirements Specification (SRS) (TR)](docs/SRS.md)
- [System Architecture & Design Document (TR)](docs/Architecture.md)
