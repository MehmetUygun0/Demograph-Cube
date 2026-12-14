# Demograph Cube

[![.NET 11](https://img.shields.io/badge/.NET-11-512BD4?style=flat-square&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![Next.js 16](https://img.shields.io/badge/Next.js-16-000000?style=flat-square&logo=nextdotjs&logoColor=white)](https://nextjs.org/)
[![React 19](https://img.shields.io/badge/React-19-61DAFB?style=flat-square&logo=react&logoColor=black)](https://react.dev/)
[![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?style=flat-square&logo=docker&logoColor=white)](docker-compose.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-green?style=flat-square)](LICENSE)
[![CI](https://img.shields.io/github/actions/workflow/status/MehmetUygun0/Demograph-Cube/ci.yml?branch=main&style=flat-square&logo=githubactions&logoColor=white&label=CI)](https://github.com/MehmetUygun0/Demograph-Cube/actions/workflows/ci.yml)

**Demograph Cube**, Microsoft SQL Server üzerindeki Türkiye demografik veri ambarını (`TrCube`) doğal Türkçe sorularla sorgulayan, sonuçları gerçek zamanlı sunan ve veri yapısına göre etkileşimli grafik panolarına dönüştüren tam yığın (full-stack) bir analitik uygulamasıdır.

---

## Temel Özellikler

- **Doğal Dil → EF Core LINQ Hattı:** OpenAI Responses API ile önce en uygun veri ambarı tablosunu/görünümünü (`EntityTypes`) seçer, ardından yalnızca o şema üzerinden salt-okunur LINQ sorgusu üretir.
- **Sorgu Güvenlik Denetimi & Roslyn Yürütme:** Üretilen sorgular `QueryAuditingService` kontrolünden geçer, `CSharpScript` (Roslyn) ile derlenir ve `IMemoryCache` üzerinde önbelleğe alınır.
- **Gerçek Zamanlı İlerleme (SSE):** `POST /api/prompt/stream` üzerinden tablo bulma, sorgu üretme ve veritabanı yürütme adımları canlı olarak arayüze aktarılır.
- **Akıllı & Dinamik Görselleştirme:** Zaman serisi verilerinde AI maliyeti olmadan `TimeSeriesDashboard` şablonu kullanılır; diğer veri şekillerinde ilk 2 örnek üzerinden dinamik TSX/Recharts dashboard üretilir ve `Sucrase` ile tarayıcıda güvenli biçimde çalıştırılır.
- **API Sağlamlığı:** `PromptRequest` girdi doğrulaması (2–1000 karakter), IP bazlı Rate Limiting (`429`) ve veritabanı/AI sağlık kontrolü (`GET /api/health`).

---

## Teknoloji Yığını

| Katman | Teknolojiler |
| --- | --- |
| **Backend** | .NET 11 (`DemographCube.Api`), ASP.NET Core Web API, Entity Framework Core 11 (SQL Server), Roslyn (`Microsoft.CodeAnalysis.CSharp.Scripting`), OpenAPI |
| **Frontend & BFF** | Next.js 16 (App Router), React 19, TypeScript, Tailwind CSS, Recharts, Sucrase, Lucide React |
| **Testler** | xUnit, Moq, Microsoft.EntityFrameworkCore.InMemory |
| **Altyapı** | Docker, Docker Compose |

---

## Proje Yapısı

```text
Demograph Cube/
├── backend/                     # .NET 11 Web API
│   ├── Controllers/             # PromptController, HealthController, TestController
│   ├── Data/                    # TrCubeContext (EF Core DbContext)
│   ├── DTOs/                    # EntityTypes, PromptRequest/Response, FindModelResponse
│   ├── Entities/                # 17 Cube, Dim, Fact ve View modeli
│   └── Services/                # OpenAiResponsesClient, FindModel, GenerateQuery, Auditing, MainService
├── frontend/                    # Next.js 16 arayüz ve BFF route'ları
│   └── src/
│       ├── app/api/             # /api/prompt, /api/prompt/stream, /api/visualize
│       ├── components/          # GeminiChatWorkspace, DynamicDashboardRenderer, grafik bileşenleri
│       └── lib/                 # dynamicDashboard.ts, jsonSampler.ts
├── tests/                       # Backend xUnit + Moq birim testleri
├── docs/
│   ├── SRS.md                   # Yazılım Gereksinimleri Belirtimi
│   └── Architecture.md          # Sistem Mimarisi, Diyagramlar ve Veritabanı Kataloğu
└── docker-compose.yml           # Backend ve Frontend orkestrasyonu (harici MSSQL bağlantılı)
```

---

## Kurulum ve Yapılandırma

### 1. Veritabanı (`TrCube`)

Projenin çalışabilmesi için Microsoft SQL Server üzerinde `TrCube` veritabanının kurulu olması gerekir.

- **Veritabanı İndirme Bağlantısı:** <!-- TODO: Veritabanı indirme linki eklenecek --> _Yakında eklenecektir (hazırlanıyor)_

> **Not:** Bağlantı eklendikten sonra veritabanı yedeğini (`.bak`) SQL Server Management Studio (SSMS) veya `RESTORE DATABASE` komutu ile `TrCube` adıyla geri yükleyebilirsiniz.

### 2. Ortam Değişkenleri

1. **Backend (`backend/.env`):**
   `backend/.env.example` dosyasını referans alarak `backend/.env` dosyasını oluşturun/güncelleyin:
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
   > **Not:** Yerel geliştirmede `backend/appsettings.json` içindeki `DefaultConnection` (`Server=localhost;Database=TrCube;Trusted_Connection=True;TrustServerCertificate=True;`) kullanılır; gerçek API anahtarları repoya gömülmez.

2. **Frontend (`frontend/.env.local`):**
   `frontend/.env.example` dosyasını temel alarak `frontend/.env.local` dosyasını hazırlayın (`AI_API_KEY` ve `NEXT_PUBLIC_API_URL=http://localhost:5208`).

---

## Çalıştırma

### Seçenek A: Yerel Geliştirme Ortamı

**Backend:**
```powershell
dotnet run --project backend/DemographCube.Api.csproj
```
Varsayılan adres: `http://localhost:5208` (OpenAPI JSON: `/openapi/v1.json`, Sağlık: `/api/health`)

**Frontend:**
```powershell
cd frontend
npm install
npm run dev
```
Tarayıcıdan `http://localhost:3000` adresini açın.

### Seçenek B: Docker Compose (Yerel/Harici MSSQL ile)

Veritabanı container içine dahil edilmez; backend container'ı `host.docker.internal` üzerinden host makinedeki SQL Server'a bağlanır.

1. Host SQL Server'da TCP/IP (port `1433`) ve SQL Server Authentication'ın etkin olduğundan emin olun.
2. `docker-compose.yml` içindeki `ConnectionStrings__DefaultConnection` satırını (veya kök dizinde `.env` içinde `DOCKER_DB_CONNECTION`) kendi SQL kullanıcı adı/şifrenizle güncelleyin:
   ```text
   Server=host.docker.internal,1433;Database=TrCube;User Id=sa;Password=SIFRENIZ;TrustServerCertificate=True;
   ```
3. Container'ları derleyip başlatın:
   ```powershell
   docker compose up --build
   ```
   - Frontend: `http://localhost:3000`
   - Backend API: `http://localhost:5208`
   - Sağlık Kontrolü: `http://localhost:5208/api/health`

---

## Testleri Çalıştırma

Backend birim testleri `tests/` altında yer alır (`xUnit` + `Moq` + `EF Core InMemory`):

```powershell
dotnet test tests/DemographCube.Api.Tests.csproj
```

Kapsanan servisler:
- `QueryAuditingServiceTests` (güvenli LINQ sorguları, mutasyon/DDL/sistem çağrısı engelleri)
- `OpenAiResponsesClientTests` (auth başlığı, payload, hata kodları, envelope ayrıştırma)
- `FindModelServiceTests` (JSON şema ayrıştırma, eksik/hatalı yanıtlar, API hataları)
- `GenerateQueryWithAIServiceTests` (şema enjeksiyonu, sorgu ayrıştırma, hata durumları)
- `MainServiceTests` (pipeline akışı, status callback sırası, Roslyn sorgu yürütme)

---

## Dokümantasyon

- [Yazılım Gereksinimleri Belirtimi (SRS)](docs/SRS.md)
- [Sistem Mimarisi ve Tasarım Dokümanı](docs/Architecture.md)
