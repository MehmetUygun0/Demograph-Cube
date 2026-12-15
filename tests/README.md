# DemographCube.Api.Tests

**Language / Dil:** **EN** | [TR](README.tr.md)

Automated unit and integration test suite for the **Demograph Cube** backend (`net11.0`, Clean Architecture), built with **xUnit**, **Moq**, **Microsoft.EntityFrameworkCore.InMemory**, and **Microsoft.AspNetCore.Mvc.Testing**.

All tests are self-contained: they use in-memory EF Core databases, mocked AI/service dependencies, and `WebApplicationFactory<Program>`, so **no external SQL Server instance or OpenAI API key is required** to run them.

---

## Test Suite Overview

```text
tests/
├── Controllers/
│   └── PromptControllerTests.cs         # Validation, error handling, cancellation, and SSE streaming
├── ExceptionHandling/
│   └── GlobalExceptionHandlerTests.cs   # IExceptionHandler + ProblemDetails / ValidationProblemDetails
├── Helpers/
│   └── StubHttpMessageHandler.cs        # Reusable HttpMessageHandler stub for HTTP client tests
├── Integration/
│   └── ApiPipelineTests.cs              # WebApplicationFactory pipeline tests (ProblemDetails, Rate Limiting, CORS, DbContextPool, NoTracking, OpenAPI)
├── Services/
│   ├── FindModelServiceTests.cs         # Entity/table selection, JSON parsing, API error handling
│   ├── GenerateQueryWithAIServiceTests.cs # Schema injection, LINQ query parsing, failure cases
│   ├── MainServiceTests.cs              # Orchestration, status callbacks, NoTracking Roslyn execution
│   ├── OpenAiResponsesClientTests.cs    # Auth headers, request payload, HTTP error & envelope parsing
│   └── QueryAuditingServiceTests.cs     # Roslyn C# AST allowlist vs. mutating/bypass attempts
└── Validators/
    └── PromptRequestValidatorTests.cs   # FluentValidation (blank, 5–1000 chars, >= 3 words)
```

### What Is Covered

- **Validators (`PromptRequestValidatorTests`)**
  - Verifies FluentValidation rules: rejects empty/whitespace prompts, prompts outside `5–1000` trimmed characters, and prompts with fewer than `3` words (`Split`).
- **Exception Handling (`GlobalExceptionHandlerTests`)**
  - Verifies `IExceptionHandler` produces standard RFC 7807/9457 `ProblemDetails` / `ValidationProblemDetails` with `traceId` (`400`, `502`, `500`), hiding internal exception details in Production while exposing them in Development.
- **Controllers (`PromptControllerTests`)**
  - Verifies `POST /api/prompt` throws `ValidationException` on invalid prompts and accepts boundary lengths (`5` and `1000` with ≥ 3 words), while `POST /api/prompt/stream` emits an SSE `result` error event.
  - Verifies query execution error handling, `OperationCanceledException` propagation, and SSE `status` → `result` event ordering.
- **Integration (`ApiPipelineTests`)**
  - **Rate Limiting (`prompt-policy`):** Verifies `429 Too Many Requests` returns `application/problem+json` (`ProblemDetails`) while `/api/health` remains unaffected.
  - **Validation & Upstream Errors:** Verifies `400 ValidationProblemDetails` and `502 ProblemDetails` through the live HTTP pipeline.
  - **EF Core Pooling & NoTracking:** Verifies EF Core `DbContext` instances are reused via `AddDbContextPool` and configured globally with `QueryTrackingBehavior.NoTracking`.
  - **CORS (`FrontendPolicy`) & OpenAPI:** Verifies allowed/disallowed origins and `/openapi/v1.json`.
- **Services (`Services/*`)**
  - Roslyn C# AST allowlist auditing (`QueryAuditingServiceTests`, including reflection/Unicode/multi-statement bypass attempts), OpenAI HTTP client (`OpenAiResponsesClientTests`), model discovery (`FindModelServiceTests`), query generation (`GenerateQueryWithAIServiceTests`), and `NoTracking` Roslyn execution (`MainServiceTests`).

---

## Running Tests Locally (.NET SDK)

From the **repository root**:

```powershell
dotnet test backend/DemographCube.slnx
```

### Collect Code Coverage

```powershell
dotnet test backend/DemographCube.slnx --collect:"XPlat Code Coverage"
```

---

## Running Tests with Docker

You can run the entire test suite inside a container using the official .NET 11 SDK image (`mcr.microsoft.com/dotnet/sdk:11.0`) without installing the .NET SDK locally.

**PowerShell (Windows):**
```powershell
docker run --rm `
  -v "${PWD}:/src" `
  -w /src `
  mcr.microsoft.com/dotnet/sdk:11.0 `
  dotnet test backend/DemographCube.slnx
```

**Bash (Linux / macOS):**
```bash
docker run --rm \
  -v "$(pwd):/src" \
  -w /src \
  mcr.microsoft.com/dotnet/sdk:11.0 \
  dotnet test backend/DemographCube.slnx
```
