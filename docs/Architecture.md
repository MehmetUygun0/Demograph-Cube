# Sistem Mimarisi ve Tasarım Dokümanı — Demograph Cube

## 1. Genel Bakış

**Demograph Cube**, doğal Türkçe soruları veritabanı sorgularına dönüştüren ve sonuçları dinamik olarak görselleştiren katmanlı bir istemci–sunucu mimarisine sahiptir. Sistem; kullanıcı arayüzü görevini üstlenen **Next.js** katmanı ve sorgu üretimi, güvenlik denetimi ve EF Core yürütmesini yöneten **ASP.NET Core Web API** katmanından oluşur.

---

## 2. Yüksek Seviyeli Sistem Mimarisi

```flowchart TD
    User["Kullanıcı"]

    subgraph Frontend["Frontend - Next.js / React 19"]
        Input["Doğal Dil İstek Alanı"]
        Renderer["Dinamik Dashboard Renderer"]
        Charts["Grafikler / Tablolar / Dashboard"]
    end

    subgraph Backend["Backend - ASP.NET Core Web API"]
        Request["Kullanıcı İsteğini Al"]

        AI1["OpenAI - İlgili Tabloyu Belirle"]
        CheckTable{"Tablo Bulundu mu?"}
        NotFound["Tablo Bulunamadı Yanıtı"]

        AI2["OpenAI - EF Core LINQ Sorgusu Üret"]

        Security["Sorgu Güvenlik Analizi"]
        CheckSecurity{"Sorgu Güvenli mi?"}
        Reject["Sorguyu Reddet"]

        Roslyn["Roslyn - Runtime C# Derleme"]
        Execute["EF Core ile Sorguyu Çalıştır"]
        JSON["Sonucu JSON Formatına Dönüştür"]
    end

    subgraph Database["SQL Server"]
        DB["TrCube Veri Ambarı"]
    end

    subgraph FrontendAI["Frontend AI İşlemleri"]
        AI3["OpenAI - JSON Verisini Analiz Et"]
        TSX["Grafik / Dashboard TSX Kodu Üret"]
    end

    User --> Input
    Input -->|"Doğal Dil İsteği"| Request

    Request --> AI1
    AI1 --> CheckTable

    CheckTable -->|"Hayır"| NotFound
    CheckTable -->|"Evet"| AI2

    AI2 --> Security
    Security --> CheckSecurity

    CheckSecurity -->|"Hayır"| Reject
    CheckSecurity -->|"Evet"| Roslyn

    Roslyn --> Execute
    Execute --> DB
    DB --> Execute
    Execute --> JSON

    JSON -->|"JSON Response"| AI3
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
    participant API as PromptController (.NET 11)
    participant MS as MainService
    participant FM as FindModelService
    participant GQ as GenerateQueryWithAIService
    participant QA as QueryAuditingService
    participant DB as SQL Server (TrCubeContext)

    U->>UI: Türkçe soru gönderir
    UI->>BFF: POST /api/prompt/stream
    BFF->>API: POST /api/prompt/stream (Rate Limit + Validation)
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
    MS->>DB: Roslyn CSharpScript + IMemoryCache ile LINQ yürütme
    DB-->>MS: Sonuç kayıtları
    MS-->>API: List<object>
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

`TrCubeContext`, 17 veritabanı nesnesini (10 özet küp, 4 görünüm, 2 boyut tablosu ve 1 olgu tablosu) EF Core `NoTracking` varsayılanıyla eşler.
Hiçbir bağlantı INSERT, UPDATE, DELETE, MERGE, TRUNCATE, ALTER veya DROP işlemi yapamaz.
Çünkü kod tarafına ek olarak database tarafında da bu işlemler engellendi.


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

### 5.1 Backend (`backend/`)
- **`Controllers/PromptController.cs`**: `POST /api/prompt` ve `POST /api/prompt/stream` uç noktalarını sunar; `PromptRequest` doğrulaması ve `prompt-policy` rate limit uygular.
- **`Controllers/HealthController.cs`**: `GET /api/health` üzerinde `TrCubeContext.Database.CanConnectAsync` ve `AI:ApiKey` yapılandırmasını kontrol ederek `Healthy` / `Degraded` (`200`) veya `Unhealthy` (`503`) döner.
- **`Services/OpenAiResponsesClient.cs`**: `FindModelService` ve `GenerateQueryWithAIService` tarafından paylaşılan OpenAI Responses API HTTP ve JSON çıktı ayrıştırma istemcisi (`IOpenAiResponsesClient`).
- **`Services/FindModelService.cs`**: Kullanıcı sorusuna en uygun `EntityTypes` değerini strict JSON schema ile seçer.
- **`Services/GenerateQueryWithAIService.cs`**: Seçilen varlığın reflection ile çıkarılmış kolon şemasını kullanarak salt-okunur EF Core LINQ sorgusu üretir.
- **`Services/QueryAuditingService.cs`**: Mutasyon, ham SQL, DDL ve tehlikeli sistem/dosya kalıplarını regex ile reddeder.
- **`Services/MainService.cs`**: Tüm akışı koordine eder; sorguları Roslyn (`CSharpScript`) ile derler, `IMemoryCache` içinde 30 dk kayan süreyle önbelleğe alır ve yürütür.

### 5.2 Frontend (`frontend/src/`)
- **`app/api/prompt/route.ts` & `stream/route.ts`**: Next.js sunucu tarafı BFF proxy'leri; `BACKEND_API_URL` (Docker içinde `http://backend:8080`, yerelde `http://localhost:5208`) üzerinden backend'e bağlanır ve localhost geliştirme self-signed TLS yönlendirmelerini yönetir.
- **`app/api/visualize/route.ts`**: Gelen veriyi `extractJsonSample` ile en fazla 2 örneğe indirger; zaman serisi şemasında `TimeSeriesDashboard` döner, aksi halde AI'dan TSX kodu üretip `Sucrase` ile sözdizimi doğrulaması yapar.
- **`lib/dynamicDashboard.ts`**: Üretilen TSX kodunu tarayıcıda `Sucrase` ile transpile eder; `eval`/`new Function` çağrılarını yasaklar, yalnızca `react`, `recharts`, `lucide-react`, `TimeSeriesDashboard` ve `TrendComposedChart` modüllerine izin verir, ağ/depolama globallerini gölgeler.
- **`components/DynamicDashboardRenderer.tsx`**: `DashboardErrorBoundary` ve tam ekran görünüm desteği ile derlenmiş dashboard'u render eder.
- **`components/GeminiChatWorkspace.tsx`**: Sohbet oturumlarını (`localStorage`), örnek soru akışını, SSE ilerleme durumlarını ve tema tercihini yönetir.

---

## 6. Mimari Karar Kayıtları (ADR)

- **ADR-01 — Ham SQL Yerine EF Core LINQ + Roslyn Kullanımı:** Modelin veritabanına doğrudan ham SQL göndermesi yerine strongly-typed `TrCubeContext` varlıkları üzerinden LINQ üretilmesi, kolon/tip uyuşmazlıklarını derleme aşamasında yakalamayı ve `QueryAuditingService` + `QueryScriptGlobals` ile salt-okunur yürütme sınırını korumayı sağlar.
- **ADR-02 — İki Aşamalı AI Sorgu Hattı (`FindModel` → `GenerateQuery`):** 17 tablonun tamamının şemasını tek prompt'a koymak yerine önce hafif bir modelle (`AI:FindModel`) tekil tablo seçilip ardından yalnızca o tablonun şemasının gönderilmesi token maliyetini ve şema halüsinasyonunu azaltır.
- **ADR-03 — Görselleştirmede İlk 2 Örnek ve 0-Token Zaman Serisi Kestirmesi:** Büyük veri setlerinin tamamını AI'a göndermek yerine yalnızca ilk 2 örneğin iletilmesi gizliliği ve maliyeti korur; zaman serisi yapısındaki verilerde (`detectTimeSeriesSchema`) AI çağrısı yapılmadan doğrudan `TimeSeriesDashboard` bileşeni dönülür. Bu da AI çağrısı için tasarruf demek.
