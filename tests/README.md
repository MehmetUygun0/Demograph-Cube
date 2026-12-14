# DemographCube.Api.Tests

Automated unit and integration test suite for the **Demograph Cube** backend API (`net11.0`), built with **xUnit**, **Moq**, **Microsoft.EntityFrameworkCore.InMemory**, and **Microsoft.AspNetCore.Mvc.Testing**.

All tests are self-contained: they use in-memory EF Core databases, mocked AI/service dependencies, and `WebApplicationFactory<Program>`, so **no external SQL Server instance or OpenAI API key is required** to run them.

---

## Test Suite Overview

```text
tests/
├── Controllers/
│   └── PromptControllerTests.cs         # Validation, error handling, cancellation, and SSE streaming
├── Helpers/
│   └── StubHttpMessageHandler.cs        # Reusable HttpMessageHandler stub for HTTP client tests
├── Integration/
│   └── ApiPipelineTests.cs              # WebApplicationFactory pipeline tests (Rate Limiting, CORS, OpenAPI)
└── Services/
    ├── FindModelServiceTests.cs         # Entity/table selection, JSON parsing, API error handling
    ├── GenerateQueryWithAIServiceTests.cs # Schema injection, LINQ query parsing, failure cases
    ├── MainServiceTests.cs              # Orchestration, status callbacks, Roslyn script execution
    ├── OpenAiResponsesClientTests.cs    # Auth headers, request payload, HTTP error & envelope parsing
    └── QueryAuditingServiceTests.cs     # Read-only LINQ allowlist vs. mutating/dangerous pattern blocking
```

### What Is Covered

- **Controllers (`PromptControllerTests`)**
  - `ValidatePrompt`: Rejects empty/whitespace prompts, prompts shorter than `MinPromptLength` (2), and prompts longer than `MaxPromptLength` (1000) with `400 BadRequest` on `POST /api/prompt` and a `result` error event on `POST /api/prompt/stream`; accepts boundary lengths (2 and 1000).
  - Error & cancellation handling: Returns `"SQL sorgusu üretilemedi veya çalıştırılamadı."` (`Success = false`) when `RunTheQueryAsync` throws, and rethrows `OperationCanceledException` without swallowing cancellation.
  - SSE streaming (`Stream`): Verifies `text/event-stream; charset=utf-8` and `Cache-Control: no-cache` headers and checks that `status` events (including `running_query`) are emitted before the final `result` event.
- **Integration (`ApiPipelineTests`)**
  - **Rate Limiting (`prompt-policy`):** Verifies IP-based fixed-window rate limiting returns `429 Too Many Requests` with the localized JSON error payload once `RateLimiting:PermitLimit` is exceeded, while leaving `/api/health` unaffected.
  - **CORS (`FrontendPolicy`):** Confirms `Access-Control-Allow-Origin` is returned for the configured `FRONTEND_URL` and omitted for unknown origins.
  - **OpenAPI:** Confirms `/openapi/v1.json` returns `200 OK` with valid OpenAPI JSON in the `Development` environment.
- **Services (`Services/*`)**
  - Security auditing of AI-generated LINQ queries (`QueryAuditingServiceTests`), OpenAI Responses HTTP client behavior (`OpenAiResponsesClientTests`), model/table discovery (`FindModelServiceTests`), query generation (`GenerateQueryWithAIServiceTests`), and end-to-end Roslyn script execution (`MainServiceTests`).

---

## Running Tests with Docker

You can run the entire test suite inside a container using the official .NET 11 SDK image (`mcr.microsoft.com/dotnet/sdk:11.0`, matching `backend/Dockerfile`) without installing the .NET SDK locally.

### Run All Tests

From the **repository root**:

**PowerShell (Windows):**
```powershell
docker run --rm `
  -v "${PWD}:/src" `
  -w /src `
  mcr.microsoft.com/dotnet/sdk:11.0 `
  dotnet test tests/DemographCube.Api.Tests.csproj
```

**Bash (Linux / macOS):**
```bash
docker run --rm \
  -v "$(pwd):/src" \
  -w /src \
  mcr.microsoft.com/dotnet/sdk:11.0 \
  dotnet test tests/DemographCube.Api.Tests.csproj
```

### Run Filtered Tests

Use `--filter` to run a specific test class or category:

```bash
docker run --rm \
  -v "$(pwd):/src" \
  -w /src \
  mcr.microsoft.com/dotnet/sdk:11.0 \
  dotnet test tests/DemographCube.Api.Tests.csproj --filter "FullyQualifiedName~ApiPipelineTests"
```

### Collect Code Coverage

```bash
docker run --rm \
  -v "$(pwd):/src" \
  -w /src \
  mcr.microsoft.com/dotnet/sdk:11.0 \
  dotnet test tests/DemographCube.Api.Tests.csproj --collect:"XPlat Code Coverage"
```

---

## Running Tests Locally (.NET SDK)

If you have the **.NET 11 SDK** installed locally, run from the repository root:

```powershell
dotnet test tests/DemographCube.Api.Tests.csproj
```
