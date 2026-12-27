# Demograph Cube

[![.NET 11](https://img.shields.io/badge/.NET-11-512BD4?style=flat-square&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![Next.js 16](https://img.shields.io/badge/Next.js-16-000000?style=flat-square&logo=nextdotjs&logoColor=white)](https://nextjs.org/)
[![React 19](https://img.shields.io/badge/React-19-61DAFB?style=flat-square&logo=react&logoColor=black)](https://react.dev/)
[![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?style=flat-square&logo=docker&logoColor=white)](docker-compose.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-green?style=flat-square)](LICENSE)
[![CI](https://img.shields.io/github/actions/workflow/status/MehmetUygun0/Demograph-Cube/ci.yml?branch=main&style=flat-square&logo=githubactions&logoColor=white&label=CI)](https://github.com/MehmetUygun0/Demograph-Cube/actions/workflows/ci.yml)

**Dil / Language:** **TR** | [EN](README.md)

**Demograph Cube**, Microsoft SQL Server üzerindeki Türkiye demografik veri ambarını (`TrCube`) doğal Türkçe sorularla sorgulayan, sonuçları gerçek zamanlı sunan ve veri yapısına göre etkileşimli grafik panolarına dönüştüren tam yığın (full-stack) bir analitik uygulamasıdır.

---

## Temel Özellikler

- **Doğal Dil → EF Core LINQ Hattı:** OpenAI Responses API ile önce en uygun veri ambarı tablosunu/görünümünü (`EntityTypes`) seçer, ardından yalnızca o şema üzerinden salt-okunur LINQ sorgusu üretir.
- **Sorgu AST Denetimi & Salt-Okunur Yürütme:** Üretilen sorgular `QueryAuditingService` üzerinde Roslyn C# Syntax Tree (AST) izin listesiyle (allowlist) doğrulanır, `CSharpScript` ile derlenir ve en az yetkili salt-okunur DB bağlantısı (`AsNoTracking`) üzerinde çalıştırılır.
- **Gerçek Zamanlı İlerleme (SSE):** `POST /api/prompt/stream` üzerinden tablo bulma, sorgu üretme ve veritabanı yürütme adımları canlı olarak arayüze aktarılır.
- **Akıllı & Dinamik Görselleştirme:** Zaman serisi verilerinde AI maliyeti olmadan `TimeSeriesDashboard` şablonu kullanılır; diğer veri şekillerinde ilk 2 örnek üzerinden dinamik TSX/Recharts dashboard üretilir ve `Sucrase` ile tarayıcıda güvenli biçimde çalıştırılır.
- **API Sağlamlığı & Clean Architecture:** `FluentValidation` ile `PromptRequest` doğrulaması (5–1000 karakter, en az 3 kelime), `IExceptionHandler` + standart `ProblemDetails` global hata yönetimi, `DbContextPool` + global `AsNoTracking`, `Serilog` yapılandırılmış loglama, güvenilir proxy destekli IP bazlı Rate Limiting (`429`) ve veritabanı sağlık / AI yapılandırma kontrolü (`GET /api/health`).

---

## Teknoloji Yığını

| Katman | Teknolojiler |
| --- | --- |
| **Backend** | .NET 11 (Clean Architecture: `Domain`, `Application`, `Infrastructure`, `Api`), ASP.NET Core Web API, Entity Framework Core 11 (`DbContextPool`, global `AsNoTracking`), FluentValidation, Serilog, `IExceptionHandler` (`ProblemDetails`), Roslyn (`Microsoft.CodeAnalysis.CSharp.Scripting`), SonarAnalyzer.CSharp, OpenAPI |
| **Frontend & BFF** | Next.js 16 (App Router), React 19, TypeScript, Tailwind CSS, Recharts, Sucrase, Lucide React |
| **Testler** | xUnit, Moq, Microsoft.EntityFrameworkCore.InMemory |
| **Altyapı** | Docker, Docker Compose |

---

## Proje Yapısı

```text
Demograph Cube/
├── backend/                     # .NET 11 Clean Architecture çözümü
│   ├── DemographCube.slnx       # Solution dosyası
│   ├── Directory.Build.props    # SonarAnalyzer.CSharp derleme zamanı analizi
│   ├── Dockerfile               # Çok projeli multi-stage build
│   └── src/
│       ├── DemographCube.Domain/          # 17 Entity/View modeli ve EntityTypes enum'u
│       ├── DemographCube.Application/     # DTO'lar, arayüzler, servisler, FluentValidation, AiOptions
│       ├── DemographCube.Infrastructure/  # TrCubeContext (DbContextPool + NoTracking), RoslynQueryExecutor, OpenAiResponsesClient
│       └── DemographCube.Api/             # Prompt/Health/Test controller'ları, GlobalExceptionHandler, Serilog, Program.cs
├── frontend/                    # Next.js 16 arayüz ve BFF route'ları
│   └── src/
│       ├── app/api/             # /api/prompt, /api/prompt/stream, /api/visualize
│       ├── components/          # GeminiChatWorkspace, DynamicDashboardRenderer, grafik bileşenleri
│       └── lib/                 # dynamicDashboard.ts, jsonSampler.ts
├── tests/                       # Backend xUnit + Moq birim testleri
├── docs/
│   ├── SRS.md                   # Yazılım Gereksinimleri Belirtimi
│   └── Architecture.md          # Sistem Mimarisi, Diyagramlar ve Veritabanı Kataloğu
└── docker-compose.yml           # Production Backend & Frontend orkestrasyonu (.env üzerinden harici MSSQL)
```

---

## Kurulum ve Yapılandırma

### 1. Veritabanı Kurulumu

Anonimleştirilmiş SQL Server veritabanı yedeğini (**~1,76 GB**) GitHub Releases üzerinden doğrudan indirebilirsiniz:

- **Doğrudan İndirme:** [Veritabanı Yedeğini İndir (`db-v1.0`)](https://github.com/MehmetUygun0/Demograph-Cube/releases/download/db-v1.0/TrCube.bak)
- **Release Sayfası:** [GitHub Releases — `db-v1.0`](https://github.com/MehmetUygun0/Demograph-Cube/releases/tag/db-v1.0)

İndirdiğiniz `.bak` dosyasını Microsoft SQL Server üzerine geri yükleyin:
- **SSMS ile:** *Databases* → sağ tık → **Restore Database...** → *Device* → indirdiğiniz `.bak` dosyasını seçip **OK** ile geri yükleyin.
- **T-SQL ile:**
  ```sql
  RESTORE DATABASE TrCube
  FROM DISK = N'C:\path\to\TrCube.bak'
  WITH RECOVERY;
  ```
  *(Not: SQL Server veri klasörünüz farklıysa önce `RESTORE FILELISTONLY FROM DISK = N'C:\path\to\TrCube.bak'` ile mantıksal adları görüp `WITH MOVE` ekleyebilirsiniz.)*

### 2. Ortam Değişkenleri

1. **Backend (`backend/.env`):**
   `backend/.env.example` dosyasını referans alarak `backend/.env` dosyasını oluşturun/güncelleyin:
   ```env
   FRONTEND_URL=http://localhost:3000
   ConnectionStrings__DefaultConnection=Server=YOUR_DB_HOST,1433;Database=TrCube;User Id=trcube_readonly;Password=SIFRENIZ;Encrypt=True;TrustServerCertificate=False;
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
   > **Not:** Docker/Production kullanımı için `ConnectionStrings__DefaultConnection` değerini yalnızca `SELECT` yetkisine sahip salt-okunur bir SQL kullanıcısı ile tanımlayın. Yerel Windows geliştirmede (`dotnet run`) bu satırı bırakmayarak `backend/src/DemographCube.Api/appsettings.json` içindeki `DefaultConnection` (`Trusted_Connection=True`) değerini kullanabilirsiniz. Gerçek API anahtarları ve parolalar repoya gömülmez.

2. **Frontend (`frontend/.env.local`):**
   `frontend/.env.example` dosyasını temel alarak `frontend/.env.local` dosyasını hazırlayın (`AI_API_KEY` ve `NEXT_PUBLIC_API_URL=http://localhost:5208`).

---

## Çalıştırma

### Seçenek A: Yerel Geliştirme Ortamı

**Backend (repo kök dizininden):**
```powershell
dotnet run --project backend/src/DemographCube.Api/DemographCube.Api.csproj
```
`backend/.env` dosyası repo kökünden, `backend/` içinden veya IDE üzerinden başlatıldığında otomatik yüklenir.
Varsayılan adres: `http://localhost:5208` (OpenAPI JSON: `/openapi/v1.json`, Sağlık: `/api/health`)

**Frontend:**
```powershell
cd frontend
npm install
npm run dev
```
Tarayıcıdan `http://localhost:3000` adresini açın.

### Seçenek B: Docker Compose (Production)

`docker-compose.yml` doğrudan **Production** ortamı için yapılandırılmıştır (backend'de `ASPNETCORE_ENVIRONMENT=Production`, frontend'de `NODE_ENV=production`):
- OpenAPI (`/openapi/v1.json`) **kapalıdır**.
- `GlobalExceptionHandler`, `500` hatalarında iç hata detaylarını (`exception.Message`) gizleyerek genel `ProblemDetails` yanıtı döner.
- `Development` modu (OpenAPI ve ayrıntılı hata mesajları) için **Seçenek A** (`dotnet run`) ile yerel geliştirme ortamını kullanın.

Veritabanı container içine dahil edilmez; backend, `backend/.env` dosyasındaki `ConnectionStrings__DefaultConnection` üzerinden harici (veya host makinedeki) SQL Server'a bağlanır.

1. `backend/.env.example` dosyasını `backend/.env` olarak kopyalayın; `AI__ApiKey`, `FRONTEND_URL` ve yalnızca `SELECT` yetkisine sahip salt-okunur SQL kullanıcınızla `ConnectionStrings__DefaultConnection` değerini girin:
   - Harici SQL Server için:
     ```env
     ConnectionStrings__DefaultConnection=Server=YOUR_DB_HOST,1433;Database=TrCube;User Id=trcube_readonly;Password=SIFRENIZ;Encrypt=True;TrustServerCertificate=False;
     ```
   - Host makinedeki SQL Server için (TCP/IP port `1433` ve SQL Server Authentication etkin olmalıdır):
     ```env
     ConnectionStrings__DefaultConnection=Server=host.docker.internal,1433;Database=TrCube;User Id=trcube_readonly;Password=SIFRENIZ;TrustServerCertificate=True;
     ```
2. `frontend/.env.example` dosyasını `frontend/.env.local` olarak kopyalayın; `AI_API_KEY` ve `NEXT_PUBLIC_API_URL` değerlerini girin.
3. Container'ları derleyip başlatın:
   ```powershell
   docker compose up -d --build
   ```
   - Frontend: `http://localhost:3000`
   - Backend API: `http://localhost:5208`
   - Sağlık Kontrolü: `http://localhost:5208/api/health`

---

## Testleri Çalıştırma

Backend birim testleri `tests/` altında yer alır (`xUnit` + `Moq` + `EF Core InMemory`):

```powershell
dotnet test backend/DemographCube.slnx
```

Kapsanan test grupları:
- `PromptRequestValidatorTests` (FluentValidation boşluk, 5–1000 karakter ve en az 3 kelime kuralları)
- `GlobalExceptionHandlerTests` (`ProblemDetails` / `ValidationProblemDetails` hata yanıtları)
- `QueryAuditingServiceTests` (güvenli LINQ sorguları, mutasyon/DDL/sistem çağrısı engelleri)
- `OpenAiResponsesClientTests` (auth başlığı, payload, hata kodları, envelope ayrıştırma)
- `FindModelServiceTests` (JSON şema ayrıştırma, eksik/hatalı yanıtlar, API hataları)
- `GenerateQueryWithAIServiceTests` (şema enjeksiyonu, sorgu ayrıştırma, hata durumları)
- `MainServiceTests` (pipeline akışı, status callback sırası, `NoTracking` ile Roslyn sorgu yürütme)
- `PromptControllerTests` & `ApiPipelineTests` (SSE akışı, CORS, Rate Limiting, `DbContextPool` ve OpenAPI)

---

## Dokümantasyon

- [Yazılım Gereksinimleri Belirtimi (SRS)](docs/SRS.md)
- [Sistem Mimarisi ve Tasarım Dokümanı](docs/Architecture.md)
