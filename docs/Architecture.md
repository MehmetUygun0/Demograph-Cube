# Sistem Mimarisi ve Tasarım Dokümanı — Demograph Cube

## 1. Genel Bakış

**Demograph Cube**, doğal Türkçe soruları veritabanı sorgularına dönüştüren ve sonuçları dinamik olarak görselleştiren katmanlı bir istemci–sunucu mimarisine sahiptir. Sistem; kullanıcı arayüzü ve BFF görevini üstlenen **Next.js 16** katmanı ile **Clean Architecture** (`Domain`, `Application`, `Infrastructure`, `Api`) yapısında kurgulanan **ASP.NET Core Web API (.NET 11)** katmanından oluşur.

---

## 2. Yüksek Seviyeli Sistem Mimarisi

```mermaid
flowchart TD
    User["Kullanıcı"]

    subgraph Frontend["Frontend - Next.js 16 / React 19"]
        Input["Doğal Dil İstek Alanı"]
        Renderer["Dinamik Dashboard Renderer"]
        Charts["Grafikler / Tablolar / Dashboard"]
    end

    subgraph Backend["Backend - ASP.NET Core Web API (Clean Architecture)"]
        Pipeline["Middleware: ExceptionHandler + Serilog + CORS + RateLimiter"]
        Validation["FluentValidation (5-1000 karakter, >= 3 kelime)"]
        AI1["FindModelService - Tablo Seçimi"]
        CheckTable{"Tablo Bulundu mu?"}
        NotFound["Tablo Bulunamadı Yanıtı"]
        AI2["GenerateQueryWithAIService - LINQ Üretimi"]
        Security["QueryAuditingService (Roslyn AST Allowlist)"]
        CheckSecurity{"AST İzinli mi?"}
        Reject["Sorguyu Reddet"]
        Execute["RoslynQueryExecutor + DbContextPool (NoTracking)"]
        JSON["JSON / SSE Yanıt"]
    end

    subgraph Database["SQL Server (Salt-Okunur Kullanıcı)"]
        DB["TrCube Veri Ambarı"]
    end

    subgraph FrontendAI["Frontend BFF (/api/visualize)"]
        AI3["Örnek Veri Analizi (max 2 kayıt)"]
        TSX["TimeSeriesDashboard veya AI TSX Üretimi"]
    end

    User --> Input
    Input -->|"Doğal Dil İsteği"| Pipeline
    Pipeline --> Validation
    Validation --> AI1
    AI1 --> CheckTable

    CheckTable -->|"Hayır"| NotFound
    CheckTable -->|"Evet"| AI2

    AI2 --> Security
    Security --> CheckSecurity

    CheckSecurity -->|"Hayır"| Reject
    CheckSecurity -->|"Evet"| Execute

    Execute --> DB
    DB --> Execute
    Execute --> JSON

    JSON -->|"JSON / SSE Response"| AI3
    AI3 --> TSX
    TSX --> Renderer
    Renderer --> Charts
    Charts --> User

    NotFound --> User
    Reject --> User
```

---

## 3. Uçtan Uca İstek Akışı (Sequence Diagram)

```mermaid
sequenceDiagram
    actor U as Kullanıcı
    participant UI as GeminiChatWorkspace
    participant BFF as Next.js BFF (/api/prompt/stream & /api/visualize)
    participant MW as Middleware (ExceptionHandler, Serilog, CORS, RateLimiter)
    participant API as PromptController (.NET 11)
    participant VAL as PromptRequestValidator (FluentValidation)
    participant MS as MainService (Application)
    participant FM as FindModelService
    participant GQ as GenerateQueryWithAIService
    participant QA as QueryAuditingService (AST Allowlist)
    participant EX as RoslynQueryExecutor (Infrastructure)
    participant DB as SQL Server (TrCubeContext Pool + NoTracking)

    U->>UI: Türkçe soru gönderir
    UI->>BFF: POST /api/prompt/stream
    BFF->>MW: POST /api/prompt/stream
    MW->>API: Rate Limit & CORS onaylandı
    API->>VAL: ValidateAsync(PromptRequest)
    API->>MS: ProcessPromptAsync(prompt, onStatus)
    MS-->>API: status: finding_model
    API-->>BFF: SSE event: status
    MS->>FM: FindModelAsync(prompt)
    FM-->>MS: EntityTypes + Success=true
    MS-->>API: status: model_found & generating_query
    MS->>GQ: GenerateQueryDb(model, prompt)
    GQ-->>MS: EF Core LINQ Sorgusu
    MS->>QA: CheckTheQuery(generatedQuery)
    QA-->>MS: (true, "Query is safe")
    MS-->>API: PromptResponse (GeneratedQuery)
    API-->>BFF: status: running_query
    API->>MS: RunTheQueryAsync(generatedQuery)
    MS->>EX: ExecuteAsync(generatedQuery)
    EX->>DB: Roslyn EvaluateAsync (DbContextPool + NoTracking, Timeout 30s)
    DB-->>EX: Sonuç kayıtları
    EX-->>API: List<object>
    API-->>BFF: SSE event: result (data)
    BFF-->>UI: SSE event: result
    UI->>UI: extractJsonSample(data) (en fazla 2 örnek)
    UI->>BFF: POST /api/visualize
    alt Zaman serisi tespit edildi (>= 4 kayıt)
        BFF-->>UI: TimeSeriesDashboard kodu (0 token)
    else Genel veri şekli
        BFF-->>UI: AI üretimi TSX kodu (Sucrase doğrulamalı)
    end
    UI->>UI: compileDynamicDashboard() & DashboardErrorBoundary ile render
```

---

## 4. Veritabanı ve Veri Ambarı Tasarımı (`TrCube`)

`TrCubeContext` (`DemographCube.Infrastructure`), 17 veritabanı nesnesini (10 özet küp, 4 görünüm, 2 boyut tablosu ve 1 olgu tablosu) şu ayarlarla eşler:
- **`AddDbContextPool<TrCubeContext>(poolSize: 128)`** ile bağlam havuzlaması.
- **Global `QueryTrackingBehavior.NoTracking`** ile tüm sorgularda `ChangeTracker` yükünün sıfırlanması.
- **`CommandTimeout(30)`** ile uzun süren sorguların sınırlandırılması.
- Veritabanı tarafında yalnızca ilgili 17 tablo/görünüm üzerinde `SELECT` yetkisine sahip en az yetkili salt-okunur SQL kullanıcısı (`trcube_readonly`) kullanılması önerilir.

### 4.1 Entity ve View Kataloğu

| `EntityTypes` Üyesi | SQL Tablo / View Adı | Tür | Açıklama |
| --- | --- | --- | --- |
| `CubeBirthDeathMonthly` | `Cube_BirthDeathMonthly` | Cube Tablo | Yıl, ay, mevsim ve cinsiyete göre doğum/vefat sayıları |
| `CubeBirthdayDayOfYear` | `Cube_BirthdayDayOfYear` | Cube Tablo | Yılın günlerine göre doğan, hayatta olan ve vefat eden sayıları |
| `CubeCityAgeSummary` | `Cube_CityAgeSummary` | Cube Tablo | İkamet ili ve cinsiyete göre yaş ortalaması ve 5 yaş grubu (`0-14`..`65+`) |
| `CubeCityMigrationSummary` | `Cube_CityMigrationSummary` | Cube Tablo | İllere göre toplam kütük/ikamet, gelen/giden/net göç ve yüzdeler |
| `CubeFertilityByYearCity` | `Cube_FertilityByYearCity` | Cube Tablo | Kohort yılı ve ile göre anne sayısı ve ortalama çocuk sayısı |
| `CubeLifeExpectancy` | `Cube_LifeExpectancy` | Cube Tablo | Vefat yılı, memleket ili ve cinsiyete göre ortalama yaşam süresi |
| `CubeMigrationMatrix` | `Cube_MigrationMatrix` | Cube Tablo | Kütük ili → ikamet ili bazlı kişi ve hayatta olan sayıları |
| `CubeNameTrendsByYear` | `Cube_NameTrendsByYear` | Cube Tablo | Doğum yılı, ad ve cinsiyete göre Türkiye geneli isim trendi |
| `CubeNameTrendsByYearCity` | `Cube_NameTrendsByYearCity` | Cube Tablo | İl tipi (`Address`/`Homeland`), il, doğum yılı, ad ve cinsiyete göre isim trendi |
| `CubeParentAgeByYear` | `Cube_ParentAgeByYear` | Cube Tablo | Doğum yılına göre ortalama anne ve baba olma yaşı |
| `DimCity` | `DimCity` | Boyut Tablosu | Normalize edilmiş il anahtarı ve il adı (`CityKey`, `CityName`) |
| `DimDate` | `DimDate` | Boyut Tablosu | 1880–2026 tarih boyutları (`DateKey`, `Year`, `Quarter`, `Month`, `Season`, `Decade`) |
| `FactPopulation` | `FactPopulation` | Fact Tablosu | Ana nüfus tablosu (özel yaş, yaşam süresi ve göç sorguları) |
| `VwCityAgeOverall` | `vw_CityAgeOverall` | View | Cinsiyet toplamlı il bazlı yaş özeti ve yaş piramidi |
| `VwLifeExpectancySummary` | `vw_LifeExpectancySummary` | View | Cinsiyete göre genel ortalama yaşam süresi özeti |
| `VwPeakBirthDeathSeason` | `vw_PeakBirthDeathSeasons` | View | Tüm yıllar toplamında pik yapan aylar ve mevsimler |
| `VwTopNamesByYear` | `vw_TopNamesByYear` | View | Yıllara göre en popüler isimler (`RankOverall`, `RankByGender`) |

---

## 5. Bileşen Tasarımı

### 5.1 Backend (`backend/src/` — Clean Architecture)

- **`DemographCube.Domain`** *(sıfır harici NuGet bağımlılığı)*:
  - `Entities/`: 17 veri ambarı entity/view modeli.
  - `Enums/EntityTypes.cs`: İzinli tablo/görünüm kataloğu.
- **`DemographCube.Application`** *(saf iş mantığı ve sözleşmeler)*:
  - `DTOs/`: `PromptRequest` (`MinPromptLength = 5`, `MaxPromptLength = 1000`, `MinWordCount = 3`), `PromptResponse`, `FindModelResponse`, `OpenAiResponsesRequest`.
  - `Validators/PromptRequestValidator.cs`: `FluentValidation` kuralları (boşluk, 5–1000 karakter, `Split` ile en az 3 kelime).
  - `Options/AiOptions.cs`: Tip güvenli `IOptions<AiOptions>` yapılandırması.
  - `Interfaces/`: `IMainService`, `IFindModelService`, `IGenerateQueryWithAIService`, `IQueryAuditingService`, `IOpenAiResponsesClient`, `IQueryExecutor`, `IDatabaseHealthChecker`.
  - `Services/`: `FindModelService`, `GenerateQueryWithAIService` ve akışı koordine eden `MainService`.
- **`DemographCube.Infrastructure`** *(veritabanı, Roslyn ve dış HTTP adaptörleri)*:
  - `Persistence/TrCubeContext.cs`: `AddDbContextPool` + global `NoTracking` + `CommandTimeout(30)` ile EF Core bağlamı.
  - `Persistence/QueryAuditingService.cs`: Regex yerine Roslyn `CSharpSyntaxTree.ParseText` (AST) tabanlı pozitif izin listesi (allowlist) denetleyicisi.
  - `Persistence/RoslynQueryExecutor.cs`: Denetimi geçen LINQ sorgusunu `CSharpScript.EvaluateAsync` ile çalıştırır (sınırsız bellek tutmamak için `IMemoryCache` kullanmaz).
  - `Persistence/DatabaseHealthChecker.cs`: SQL Server bağlantı kontrolü (`CanConnectAsync`).
  - `AI/OpenAiResponsesClient.cs`: OpenAI Responses API için typed `HttpClient` istemcisi.
- **`DemographCube.Api`** *(ince sunum katmanı)*:
  - `Controllers/PromptController.cs`: `POST /api/prompt` (`ValidateAndThrowAsync`) ve `POST /api/prompt/stream` (SSE) uç noktaları.
  - `Controllers/HealthController.cs`: `GET /api/health` uç noktası (`200` / `503`).
  - `Controllers/TestController.cs`: Varsayılan sorgu test uç noktası (`IMainService` + `IValidator<PromptRequest>`).
  - `ExceptionHandling/GlobalExceptionHandler.cs`: `IExceptionHandler` implementasyonu; `ValidationException` (`400`), `OperationCanceledException` (`499`), `HttpRequestException` (`502`), `TimeoutException` (`504`) ve diğer hatalar (`500`) için standart `ProblemDetails` + `traceId` döner.
  - `Program.cs`: `Serilog` (`Console` + günlük dosya sink + `UseSerilogRequestLogging`), `ProblemDetails`, `RateLimiting` (`429 ProblemDetails`), CORS ve OpenAPI kaydı.
- **Statik Analiz & CI**: `backend/Directory.Build.props` ile tüm projelerde `SonarAnalyzer.CSharp` aktiftir; `.github/workflows/ci.yml` üzerinde otomatik derleme ve test çalışır.

### 5.2 Frontend (`frontend/src/`)
- **`app/api/prompt/route.ts` & `stream/route.ts`**: Next.js sunucu tarafı BFF proxy'leri; `BACKEND_API_URL` üzerinden backend'e bağlanır ve standart `ProblemDetails` (`errors`, `detail`, `title`) hata yanıtlarını normalize eder.
- **`app/api/visualize/route.ts`**: Gelen veriyi `extractJsonSample` ile en fazla 2 örneğe indirger; zaman serisi şemasında `TimeSeriesDashboard` döner, aksi halde AI'dan TSX kodu üretip `Sucrase` ile sözdizimi doğrulaması yapar.
- **`lib/dynamicDashboard.ts`**: Üretilen TSX kodunu tarayıcıda `Sucrase` ile transpile eder; `eval`/`new Function` çağrılarını yasaklar, yalnızca izinli modüllere erişim verir ve ağ/depolama globallerini gölgeler.
- **`components/DynamicDashboardRenderer.tsx`**: `DashboardErrorBoundary` ve tam ekran görünüm desteği ile derlenmiş dashboard'u render eder.
- **`components/GeminiChatWorkspace.tsx`**: Sohbet oturumlarını (`localStorage`), örnek soru akışını, SSE ilerleme durumlarını ve tema tercihini yönetir.

---

## 6. Mimari Karar Kayıtları (ADR)

- **ADR-01 — EF Core LINQ + Roslyn AST Allowlist ve Güvenlik Sınırları:** Ham SQL yerine strongly-typed `TrCubeContext` üzerinde LINQ üretilmesi kolon/tip uyumsuzluklarını azaltır. Regex kara listesi yerine `QueryAuditingService` içinde Roslyn `CSharpSyntaxTree` tabanlı pozitif izin listesi (allowlist) kullanılarak tekil `await _context.<İzinli17Tablo>...` ifadesi, izinli LINQ metotları ve izinli kök tanımlayıcılar dışındaki yapılar reddedilir. Dinamik kod derleme doğası gereği tek başına tam süreç sandbox'ı kabul edilmediğinden, veritabanı katmanında en az yetkili salt-okunur SQL kullanıcısı (`trcube_readonly`) ve `CommandTimeout(30)` ile derinlemesine savunma uygulanır; ileride dinamik derlemeyi tamamen kaldırmak için yapılandırılmış sorgu JSON'una (`QuerySpec`) geçiş yapılabilir.
- **ADR-02 — İki Aşamalı AI Sorgu Hattı (`FindModel` → `GenerateQuery`):** 17 tablonun tamamının şemasını tek prompt'a koymak yerine önce hafif bir modelle (`AI:FindModel`) tekil tablo seçilip ardından yalnızca o tablonun şemasının gönderilmesi token maliyetini ve şema halüsinasyonunu azaltır.
- **ADR-03 — Görselleştirmede İlk 2 Örnek ve 0-Token Zaman Serisi Kestirmesi:** Büyük veri setlerinin tamamını AI'a göndermek yerine yalnızca ilk 2 örneğin iletilmesi gizliliği ve maliyeti korur; zaman serisi yapısındaki verilerde (`detectTimeSeriesSchema`) AI çağrısı yapılmadan doğrudan `TimeSeriesDashboard` bileşeni dönülür.
- **ADR-04 — Sade Clean Architecture (Aşırı Soyutlamadan Kaçınma):** MediatR, AutoMapper veya generic repository katmanları eklenmeden; tek yönlü bağımlılık (`Api` → `Application` ← `Infrastructure` → `Domain`), `DbContextPool` + global `NoTracking`, `FluentValidation`, `IExceptionHandler` (`ProblemDetails`) ve `Serilog` ile okunabilir ve bakımı kolay bir yapı tercih edilmiştir.
