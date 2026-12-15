# DemographCube.Api.Tests

**Dil / Language:** **TR** | [EN](README.md)

**Demograph Cube** backend'i (`net11.0`, Clean Architecture) için **xUnit**, **Moq**, **Microsoft.EntityFrameworkCore.InMemory** ve **Microsoft.AspNetCore.Mvc.Testing** kullanılarak hazırlanmış otomatik birim ve entegrasyon test paketi.

Tüm testler kendi içinde izoledir: bellek içi (in-memory) EF Core veritabanı, sahte (mock) AI/servis bağımlılıkları ve `WebApplicationFactory<Program>` kullanır. Bu sayede testleri çalıştırmak için **harici SQL Server veya OpenAI API anahtarı gerekmez**.

---

## Test Paketine Genel Bakış

```text
tests/
├── Controllers/
│   └── PromptControllerTests.cs         # Doğrulama, hata yönetimi, iptal ve SSE akışı
├── ExceptionHandling/
│   └── GlobalExceptionHandlerTests.cs   # IExceptionHandler + ProblemDetails / ValidationProblemDetails
├── Helpers/
│   └── StubHttpMessageHandler.cs        # HTTP istemci testleri için yeniden kullanılabilir stub handler
├── Integration/
│   └── ApiPipelineTests.cs              # WebApplicationFactory pipeline testleri (ProblemDetails, Rate Limiting, CORS, DbContextPool, NoTracking, OpenAPI)
├── Services/
│   ├── FindModelServiceTests.cs         # Varlık/tablo seçimi, JSON ayrıştırma, API hata yönetimi
│   ├── GenerateQueryWithAIServiceTests.cs # Şema enjeksiyonu, LINQ sorgusu ayrıştırma, hata durumları
│   ├── MainServiceTests.cs              # Orkestrasyon, durum geri çağrıları, NoTracking Roslyn yürütmesi
│   ├── OpenAiResponsesClientTests.cs    # Yetkilendirme başlıkları, istek gövdesi, HTTP hata & zarf ayrıştırma
│   └── QueryAuditingServiceTests.cs     # Roslyn C# AST izin listesi ve mutasyon/bypass denemeleri
└── Validators/
    └── PromptRequestValidatorTests.cs   # FluentValidation (boşluk, 5–1000 karakter, >= 3 kelime)
```

### Kapsanan Alanlar

- **Doğrulayıcılar (`PromptRequestValidatorTests`)**
  - FluentValidation kurallarını doğrular: boş/yalnızca boşluk içeren istemleri, kırpılmış uzunluğu `5–1000` karakter dışında kalanları ve `3` kelimeden az (`Split`) istemleri reddeder.
- **Hata Yönetimi (`GlobalExceptionHandlerTests`)**
  - `IExceptionHandler`'ın `traceId` içeren standart RFC 7807/9457 `ProblemDetails` / `ValidationProblemDetails` yanıtları (`400`, `502`, `500`) ürettiğini; Production ortamında iç hata detaylarını gizleyip Development ortamında gösterdiğini doğrular.
- **Controller'lar (`PromptControllerTests`)**
  - `POST /api/prompt` ucunun geçersiz istemlerde `ValidationException` fırlattığını ve sınır uzunluklarını (`5` ve `1000` karakter, ≥ 3 kelime) kabul ettiğini; `POST /api/prompt/stream` ucunun ise SSE `result` hata olayı yaydığını doğrular.
  - Sorgu yürütme hata yönetimini, `OperationCanceledException` iletimini ve SSE `status` → `result` olay sırasını test eder.
- **Entegrasyon (`ApiPipelineTests`)**
  - **Rate Limiting (`prompt-policy`):** `429 Too Many Requests` yanıtının `application/problem+json` (`ProblemDetails`) döndürdüğünü ve `/api/health` ucunun etkilenmediğini doğrular.
  - **Doğrulama & Üst Akış Hataları:** Canlı HTTP hattı üzerinden `400 ValidationProblemDetails` ve `502 ProblemDetails` yanıtlarını test eder.
  - **EF Core Havuzlama & NoTracking:** EF Core `DbContext` örneklerinin `AddDbContextPool` ile yeniden kullanıldığını ve global olarak `QueryTrackingBehavior.NoTracking` ile yapılandırıldığını doğrular.
  - **CORS (`FrontendPolicy`) & OpenAPI:** İzinli/izinsiz origin kontrollerini ve `/openapi/v1.json` ucunu doğrular.
- **Servisler (`Services/*`)**
  - Roslyn C# AST izin listesi denetimi (`QueryAuditingServiceTests`; reflection, Unicode ve çoklu ifade bypass denemeleri dahil), OpenAI HTTP istemcisi (`OpenAiResponsesClientTests`), model keşfi (`FindModelServiceTests`), sorgu üretimi (`GenerateQueryWithAIServiceTests`) ve `NoTracking` Roslyn yürütmesi (`MainServiceTests`).

---

## Testleri Yerelde Çalıştırma (.NET SDK)

**Repo kök dizininden:**

```powershell
dotnet test backend/DemographCube.slnx
```

### Kod Kapsama (Code Coverage) Toplama

```powershell
dotnet test backend/DemographCube.slnx --collect:"XPlat Code Coverage"
```

---

## Testleri Docker ile Çalıştırma

Yerelde .NET SDK kurmadan, resmi .NET 11 SDK imajı (`mcr.microsoft.com/dotnet/sdk:11.0`) ile tüm test paketini bir container içinde çalıştırabilirsiniz.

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
