# Demograph Cube

[![.NET 11](https://img.shields.io/badge/.NET-11-512BD4?style=flat-square&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![Next.js 16](https://img.shields.io/badge/Next.js-16-000000?style=flat-square&logo=nextdotjs&logoColor=white)](https://nextjs.org/)
[![React 19](https://img.shields.io/badge/React-19-61DAFB?style=flat-square&logo=react&logoColor=black)](https://react.dev/)
[![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?style=flat-square&logo=docker&logoColor=white)](docker-compose.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-green?style=flat-square)](LICENSE)

**Language / Dil:** **EN** | [TR](README.tr.md)

**Demograph Cube** is a full-stack analytics application that queries a Turkish demographic data warehouse (`TrCube`) on Microsoft SQL Server using natural-language Turkish prompts, streams real-time execution progress, and renders interactive charts and dashboards tailored to the returned data structure.

---

## Key Features

- **Natural Language → EF Core LINQ Pipeline:** Uses the OpenAI Responses API to first select the most relevant data warehouse table/view (`EntityTypes`), then generate a read-only LINQ query constrained strictly to that schema.
- **AST Query Auditing & Read-Only Execution:** Generated queries are validated via a Roslyn C# Syntax Tree (AST) allowlist in `QueryAuditingService`, compiled with `CSharpScript`, and executed with global `AsNoTracking` against a least-privilege read-only database login.
- **Real-Time Progress Streaming (SSE):** `POST /api/prompt/stream` streams table discovery, query generation, and database execution steps live to the UI.
- **Smart & Dynamic Visualization:** Time-series datasets render with the built-in `TimeSeriesDashboard` template at zero AI cost; other data shapes use the first 2 sample records to generate a dynamic TSX/Recharts dashboard, safely transpiled and executed in the browser with `Sucrase`.
- **API Resilience & Clean Architecture:** `FluentValidation` for `PromptRequest` (5–1000 characters, at least 3 words), global exception handling via `IExceptionHandler` + standard `ProblemDetails`, `DbContextPool` + global `AsNoTracking`, `Serilog` structured logging, trusted-proxy IP-based Rate Limiting (`429`), and database health / AI configuration checks (`GET /api/health`).

---

## Tech Stack

| Layer | Technologies |
| --- | --- |
| **Backend** | .NET 11 (Clean Architecture: `Domain`, `Application`, `Infrastructure`, `Api`), ASP.NET Core Web API, Entity Framework Core 11 (`DbContextPool`, global `AsNoTracking`), FluentValidation, Serilog, `IExceptionHandler` (`ProblemDetails`), Roslyn (`Microsoft.CodeAnalysis.CSharp.Scripting`), SonarAnalyzer.CSharp, OpenAPI |
| **Frontend & BFF** | Next.js 16 (App Router), React 19, TypeScript, Tailwind CSS, Recharts, Sucrase, Lucide React |
| **Testing** | xUnit, Moq, Microsoft.EntityFrameworkCore.InMemory |
| **Infrastructure** | Docker, Docker Compose |

---

## Project Structure

```text
Demograph Cube/
├── backend/                     # .NET 11 Clean Architecture solution
│   ├── DemographCube.slnx       # Solution file
│   ├── Directory.Build.props    # Build-time SonarAnalyzer.CSharp analysis
│   ├── Dockerfile               # Multi-project multi-stage build
│   └── src/
│       ├── DemographCube.Domain/          # 17 Entity/View models and EntityTypes enum
│       ├── DemographCube.Application/     # DTOs, interfaces, services, FluentValidation, AiOptions
│       ├── DemographCube.Infrastructure/  # TrCubeContext (DbContextPool + NoTracking), RoslynQueryExecutor, OpenAiResponsesClient
│       └── DemographCube.Api/             # Prompt/Health/Test controllers, GlobalExceptionHandler, Serilog, Program.cs
├── frontend/                    # Next.js 16 UI and BFF routes
│   └── src/
│       ├── app/api/             # /api/prompt, /api/prompt/stream, /api/visualize
│       ├── components/          # GeminiChatWorkspace, DynamicDashboardRenderer, chart components
│       └── lib/                 # dynamicDashboard.ts, jsonSampler.ts
├── tests/                       # Backend xUnit + Moq unit tests
├── docs/
│   ├── SRS.md                   # Software Requirements Specification (TR)
│   └── Architecture.md          # System Architecture, Diagrams & Database Catalog (TR)
└── docker-compose.yml           # Production Backend & Frontend orchestration (external MSSQL via .env)
```

---

## Setup & Configuration

### 1. Database Setup

Download the anonymized SQL Server database backup (**~1.76 GB**) from GitHub Releases:

- **Direct Download:** [Download Database Backup (`db-v1.0`)](https://github.com/MehmetUygun0/Demograph-Cube/releases/download/db-v1.0/TrCube.bak)
- **Release Page:** [GitHub Releases — `db-v1.0`](https://github.com/MehmetUygun0/Demograph-Cube/releases/tag/db-v1.0)

Restore the downloaded `.bak` file into your Microsoft SQL Server instance:
- **With SSMS:** Right-click *Databases* → **Restore Database...** → *Device* → select the downloaded `.bak` file → click **OK**.
- **With T-SQL:**
  ```sql
  RESTORE DATABASE TrCube
  FROM DISK = N'C:\path\to\TrCube.bak'
  WITH RECOVERY;
  ```
  *(Note: If your SQL Server data directory differs, inspect logical file names with `RESTORE FILELISTONLY FROM DISK = N'C:\path\to\TrCube.bak'` and pass `WITH MOVE`.)*

### 2. Environment Variables

1. **Backend (`backend/.env`):**
   Create/update `backend/.env` based on `backend/.env.example`:
   ```env
   FRONTEND_URL=http://localhost:3000
   ConnectionStrings__DefaultConnection=Server=YOUR_DB_HOST,1433;Database=TrCube;User Id=trcube_readonly;Password=YOUR_PASSWORD;Encrypt=True;TrustServerCertificate=False;
   AI__ApiKey=sk-...
   AI__BaseUrl=https://api.openai.com/v1/responses
   AI__Model=gpt-5.4-nano
   AI__FindModel=gpt-4.1-mini
   AI__ReasoningEffort=medium
   AI__ServiceTier=fast
   AI__MaxOutputTokens=2500
   RateLimiting__PermitLimit=20
   RateLimiting__WindowSeconds=60
   ```
   > **Note:** For Docker/Production, set `ConnectionStrings__DefaultConnection` with a least-privilege read-only (`SELECT`-only) SQL login. For local Windows development (`dotnet run`), you may omit it to use `DefaultConnection` in `backend/src/DemographCube.Api/appsettings.json` (`Trusted_Connection=True`). Real API keys and credentials are never committed to the repository.

2. **Frontend (`frontend/.env.local`):**
   Create `frontend/.env.local` based on `frontend/.env.example` (`AI_API_KEY` and `NEXT_PUBLIC_API_URL=http://localhost:5208`).

---

## Running the Application

### Option A: Local Development

**Backend (from the repository root):**
```powershell
dotnet run --project backend/src/DemographCube.Api/DemographCube.Api.csproj
```
`backend/.env` is resolved automatically whether started from the repository root, `backend/`, or an IDE.
Default URL: `http://localhost:5208` (OpenAPI JSON: `/openapi/v1.json`, Health: `/api/health`)

**Frontend:**
```powershell
cd frontend
npm install
npm run dev
```
Open `http://localhost:3000` in your browser.

### Option B: Docker Compose (Production)

`docker-compose.yml` is configured directly for **Production** (`ASPNETCORE_ENVIRONMENT=Production` on the backend and `NODE_ENV=production` on the frontend):
- OpenAPI (`/openapi/v1.json`) is **disabled**.
- `GlobalExceptionHandler` returns generic `ProblemDetails` messages for `500` errors without leaking internal exception details.
- For `Development` mode (OpenAPI enabled and detailed error messages), run locally using **Option A** (`dotnet run`).

The database is not bundled inside a container; the backend connects to your external (or host) SQL Server using `ConnectionStrings__DefaultConnection` from `backend/.env`.

1. Copy `backend/.env.example` to `backend/.env` and set `AI__ApiKey`, `FRONTEND_URL`, and a least-privilege read-only (`SELECT`-only) `ConnectionStrings__DefaultConnection`:
   - External SQL Server:
     ```env
     ConnectionStrings__DefaultConnection=Server=YOUR_DB_HOST,1433;Database=TrCube;User Id=trcube_readonly;Password=YOUR_PASSWORD;Encrypt=True;TrustServerCertificate=False;
     ```
   - Host SQL Server (ensure TCP/IP port `1433` and SQL Server Authentication are enabled):
     ```env
     ConnectionStrings__DefaultConnection=Server=host.docker.internal,1433;Database=TrCube;User Id=trcube_readonly;Password=YOUR_PASSWORD;TrustServerCertificate=True;
     ```
2. Copy `frontend/.env.example` to `frontend/.env.local` and set `AI_API_KEY` and `NEXT_PUBLIC_API_URL`.
3. Build and start the containers:
   ```powershell
   docker compose up -d --build
   ```
   - Frontend: `http://localhost:3000`
   - Backend API: `http://localhost:5208`
   - Health Check: `http://localhost:5208/api/health`

---

## Running Tests

Backend unit tests live under `tests/` (`xUnit` + `Moq` + `EF Core InMemory`):

```powershell
dotnet test backend/DemographCube.slnx
```

Covered test suites:
- `PromptRequestValidatorTests` (FluentValidation blank, 5–1000 character, and minimum 3-word rules)
- `GlobalExceptionHandlerTests` (`ProblemDetails` / `ValidationProblemDetails` error responses)
- `QueryAuditingServiceTests` (safe LINQ queries, mutation/DDL/system-call blocking)
- `OpenAiResponsesClientTests` (auth headers, payload, error codes, envelope parsing)
- `FindModelServiceTests` (JSON schema parsing, missing/malformed responses, API errors)
- `GenerateQueryWithAIServiceTests` (schema injection, query parsing, error handling)
- `MainServiceTests` (pipeline flow, status callback ordering, `NoTracking` Roslyn query execution)
- `PromptControllerTests` & `ApiPipelineTests` (SSE streaming, CORS, Rate Limiting, `DbContextPool`, and OpenAPI)

---

## Documentation

- [Software Requirements Specification (SRS) (TR)](docs/SRS.md)
- [System Architecture & Design Document (TR)](docs/Architecture.md)
