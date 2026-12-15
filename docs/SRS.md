# Yazılım Gereksinimleri Belirtimi (SRS) — Demograph Cube

## 1. Giriş

### 1.1 Amaç
**Demograph Cube**, Türkiye demografik veri ambarı üzerinde tutulan olgu (Fact), boyut (Dimension), özet küp (Cube) ve görünüm (View) verilerinin teknik SQL/LINQ bilgisi gerektirmeden **doğal Türkçe sorularla** sorgulanmasını, sonuçların gerçek zamanlı olarak üretilmesini ve verinin yapısına uygun **etkileşimli grafik/tablo panolarına (dashboard)** dönüştürülmesini amaçlayan tam yığın (full-stack) bir web uygulamasıdır.

### 1.2 Ana Bileşenler
- **Backend API (`backend/src/`, .NET 11 — Clean Architecture):** `Domain`, `Application`, `Infrastructure` ve `Api` katmanlarından oluşur. Gelen istekleri `FluentValidation` ile doğrular, uygun veritabanı tablosunu seçer, salt-okunur EF Core LINQ sorgusu üretir, Roslyn C# Syntax Tree (AST) izin listesiyle denetler, `DbContextPool` ve global `AsNoTracking` ile SQL Server üzerinde çalıştırır; hataları `IExceptionHandler` (`ProblemDetails`) ve `Serilog` ile yönetir.
- **Frontend & BFF (`frontend/`, Next.js 16 / React 19):** Sohbet tabanlı kullanıcı arayüzü sunar, backend ile SSE/JSON iletişimini proxy'ler (`ProblemDetails` hata yanıtlarını normalize eder), dönen JSON verisinin ilk 2 örneğini inceleyerek zaman serisi şemalarında hazır bileşenle (0 token), diğer durumlarda AI ile dinamik TSX/Recharts dashboard bileşeni üretip tarayıcıda kontrollü kapsamda derler.
- **Veritabanı (Microsoft SQL Server):** 10 özet küp tablosu (`Cube_*`), 4 görünüm (`vw_*`), 2 boyut tablosu (`DimCity`, `DimDate`) ve 1 ana nüfus olgu tablosundan (`FactPopulation`) oluşan salt-okunur veri ambarı.

## 2. Paydaşlar ve Kullanıcı Profilleri

| Rol | Açıklama | Temel Beklenti |
| --- | --- | --- |
| **Araştırmacı / Analist** | Demografi, göç, isim trendi ve yaşam süresi verilerini inceleyen kullanıcı | Türkçe soru sorarak hızlı, doğru veri ve grafik elde etmek |
| **Geliştirici / Sistem Yöneticisi** | Sistemi kuran, test eden ve izleyen teknik sorumlu | Temiz mimari, yapılandırılmış loglama, container desteği, CI/test edilebilirlik ve güvenlik |

---

## 3. Fonksiyonel Gereksinimler (FR)

| ID | Gereksinim Adı | Açıklama | Öncelik |
| --- | --- | --- | --- |
| **FR-01** | Doğal Dil ile Tablo Seçimi | Sistem, kullanıcının Türkçe sorusunu analiz ederek `EntityTypes` kapsamındaki 17 tablo/görünümden en uygun olan tekil varlığı seçmelidir; öncelik özet küp ve görünümlere verilmelidir. İlişkisiz sorularda `Success=false` dönmelidir. | Yüksek |
| **FR-02** | Salt-Okunur LINQ Sorgusu Üretimi | Sistem, seçilen varlığın gerçek C# özellik adları ve tiplerine göre `_context.<EntityName>` üzerinden başlayan ve asenkron sonlandırıcı (`ToListAsync`, `CountAsync` vb.) ile biten geçerli bir EF Core LINQ sorgusu üretmelidir. | Yüksek |
| **FR-03** | AST İzin Listesi ile Sorgu Denetimi | Üretilen her sorgu çalıştırılmadan önce `QueryAuditingService` üzerinde Roslyn `CSharpSyntaxTree` (AST) pozitif izin listesiyle (allowlist) doğrulanmalıdır: yalnızca tekil `await _context.<İzinli17Tablo>...<AsyncTerminal>()` ifadesi, izinli LINQ/Math metotları ve izinli kök tanımlayıcılar (`_context`, `Math`, lambda parametreleri) kabul edilmeli; mutasyonlar, ham SQL, `new Sınıf()`, `typeof`, `global::`, `using`, bloklar ve çoklu ifadeler reddedilmelidir. | Kritik |
| **FR-04** | Dinamik Sorgu Yürütme | Denetimi geçen LINQ sorgusu `RoslynQueryExecutor` (`CSharpScript.EvaluateAsync`) ile derlenip havuzlanmış EF Core `DbContext` (`AddDbContextPool`) ve global `AsNoTracking` üzerinde çalıştırılarak sonuç listesi döndürülmelidir. | Yüksek |
| **FR-05** | Gerçek Zamanlı İlerleme Akışı (SSE) | `POST /api/prompt/stream` uç noktası; `finding_model`, `model_found`, `generating_query` ve `running_query` aşamalarını `status` olayları, nihai sonucu ise `result` olayı olarak aktarmalıdır. | Orta |
| **FR-06** | Girdi Doğrulama (FluentValidation) | `PromptRequest`, `PromptRequestValidator` ile doğrulanmalıdır: boş/yalnızca boşluk olamaz, kırpılmış toplam uzunluğu **5 ile 1000 karakter** arasında olmalı ve `Split` ile **en az 3 kelime** içermelidir. Geçersiz isteklerde `POST /api/prompt` üzerinde `400 ValidationProblemDetails`, `POST /api/prompt/stream` üzerinde ise `result` hata olayı dönmelidir. | Yüksek |
| **FR-07** | İstek Hızı Sınırlama (Rate Limiting) | `/api/prompt` ve `/api/prompt/stream` uç noktaları istemci IP adresine göre sabit pencere (varsayılan: 60 saniyede 20 istek) hız sınırına tabi olmalı, aşım durumunda `429 Too Many Requests` (`ProblemDetails`) dönmelidir. | Orta |
| **FR-08** | Zaman Serisi Tespiti (0-Token Şablon) | Frontend BFF (`/api/visualize`), gelen JSON örneğinde en az 4 kayıtlık bir zaman serisi (`Year`/`BirthYear`/`Date` vb. + sayısal metrik) tespit ettiğinde AI çağrısı yapmadan `TimeSeriesDashboard` bileşeni üretmelidir. | Orta |
| **FR-09** | Dinamik Dashboard Üretimi ve Derleme | Zaman serisi olmayan sonuçlarda `/api/visualize` ilk en fazla 2 örnek kaydı AI'a göndererek Türkçe TSX/Recharts bileşeni üretmeli, `Sucrase` ile sözdizimini doğrulamalı ve tarayıcıda kontrollü kapsamda (`react`, `recharts`, `lucide-react`) render etmelidir. | Yüksek |
| **FR-10** | Hata Sınırı ve Tam Ekran Görünüm | Dinamik bileşen derleme veya çalışma zamanı hataları `DashboardErrorBoundary` ile izole edilmeli, kullanıcıya anlaşılır Türkçe hata mesajı gösterilmeli ve panolar tam ekran açılabilmelidir. | Orta |
| **FR-11** | Sohbet Oturumu ve Tema Yönetimi | Kullanıcılar birden fazla sohbet oturumu oluşturabilmeli, oturumlar arasında geçiş yapabilmeli, oturum silebilmeli ve açık/koyu tema seçebilmelidir (tarayıcı `localStorage` üzerinden). | Düşük |
| **FR-12** | Sistem Sağlık Kontrolü | `GET /api/health` uç noktası `IDatabaseHealthChecker` (`CanConnectAsync`) ve `AiOptions` yapılandırmasını kontrol ederek sağlıklıysa `200 OK` (`Healthy`/`Degraded`), veritabanına ulaşılamıyorsa `503 Service Unavailable` (`Unhealthy`) dönmelidir. | Yüksek |
| **FR-13** | Global Hata Yönetimi ve Yapılandırılmış Loglama | İşlenmeyen tüm hatalar `GlobalExceptionHandler` (`IExceptionHandler`) tarafından yakalanıp standart RFC 7807/9457 `ProblemDetails` (`400`, `499`, `502`, `504`, `500` + `traceId`) olarak dönülmeli; HTTP istekleri ve servis olayları `Serilog` ile Console ve günlük dosyaya yapılandırılmış biçimde kaydedilmelidir. | Yüksek |

---

## 4. Fonksiyonel Olmayan Gereksinimler (NFR)

| Kategori | ID | Gereksinim |
| --- | --- | --- |
| **Performans** | NFR-01 | EF Core SQL sorgu zaman aşımı 30 saniye olarak yapılandırılmalıdır (`CommandTimeout(30)`). |
| **Performans** | NFR-02 | EF Core `DbContext`, `AddDbContextPool` (`poolSize: 128`) ve tüm sorgularda global `QueryTrackingBehavior.NoTracking` ile yapılandırılmalıdır. |
| **Performans** | NFR-03 | Frontend `/api/prompt` BFF proxy zaman aşımı 60 sn, `/api/prompt/stream` 150 sn, `/api/visualize` 90 sn olmalıdır. |
| **Gizlilik ve Token Maliyeti** | NFR-04 | `/api/visualize` uç noktası AI modeline tüm veri setini değil, yalnızca en fazla ilk 2 örnek JSON kaydını göndermelidir. |
| **Güvenlik** | NFR-05 | API anahtarları (`AI:ApiKey`, `AI_API_KEY`) kaynak koda veya `appsettings.json` dosyasına gömülmemeli; ortam değişkenleri / `.env` üzerinden sağlanmalıdır. |
| **Güvenlik** | NFR-06 | Tarayıcıda dinamik çalıştırılan AI bileşenlerinde `eval`/`new Function` engellenmeli; `fetch`, `XMLHttpRequest`, `localStorage`, `sessionStorage` ve `WebSocket` erişimleri gölgelenmelidir. |
| **Güvenlik (En Az Yetki)** | NFR-07 | SQL Server bağlantısı yalnızca ilgili 17 tablo/görünüm üzerinde `SELECT` yetkisine sahip salt-okunur kullanıcı (`readonly_user`) ile yapılmalıdır; AST denetimi derinlemesine savunma katmanıdır ve tek başına tam süreç sandbox'ı olarak değerlendirilmemelidir. |
| **Kod Kalitesi & CI** | NFR-08 | Backend projeleri `SonarAnalyzer.CSharp` ile derleme zamanında sıfır uyarıyla derlenmeli; GitHub Actions (`.github/workflows/ci.yml`) her `main` push/PR'ında `restore`/`build`/`test` ve frontend `tsc`/`lint` kontrollerini çalıştırmalıdır. |
| **Test Edilebilirlik** | NFR-09 | Backend çekirdek servisleri, validator'lar, `GlobalExceptionHandler` ve HTTP pipeline (CORS, Rate Limiting, `ProblemDetails`, `DbContextPool`, `NoTracking`, OpenAPI) harici bağımlılık olmadan birim ve entegrasyon testleriyle doğrulanabilir olmalıdır. |

---

## 5. Kullanım Senaryoları (Use Cases)

### UC-01: Doğal Dil Sorusuyla Demografik Analiz ve Görselleştirme
1. **Aktör:** Kullanıcı
2. **Ön Koşul:** Backend ve Frontend servisleri çalışır durumda, SQL Server (salt-okunur kullanıcı ile) erişilebilir ve AI API anahtarı yapılandırılmış olmalıdır.
3. **Ana Akış:**
   1. Kullanıcı sohbet kutusuna sorusunu yazar (ör. *"Net göç bakımından en çok göç alan ilk 10 il"*).
   2. Frontend `POST /api/prompt/stream` çağrısı başlatır.
   3. Backend `PromptRequestValidator` ile isteği doğrular, `FindModelService` ile uygun tabloyu (`CubeCityMigrationSummary`) seçer ve SSE ile bildirir.
   4. Backend `GenerateQueryWithAIService` ile LINQ sorgusunu üretir.
   5. `QueryAuditingService` sorguyu Roslyn AST izin listesiyle doğrular; `RoslynQueryExecutor` sorguyu `DbContextPool` (`NoTracking`) üzerinde çalıştırır ve veriyi döner.
   6. Frontend `extractJsonSample` ile veriden örnek alır ve `POST /api/visualize` uç noktasına gönderir.
   7. Sonuç bileşeni tarayıcıda derlenerek KPI kartları, Recharts grafikleri ve tablo olarak gösterilir.
4. **Alternatif Akışlar:**
   - **A1 (Geçersiz Girdi):** Prompt boşsa, 5–1000 karakter dışındaysa veya 3 kelimeden azsa `POST /api/prompt` için `400 ValidationProblemDetails`, SSE akışında ise `result` hata olayı dönülür.
   - **A2 (İlgisiz Soru):** Tablo eşleştirilemezse kullanıcıya soruyu yeniden ifade etmesini isteyen mesaj gösterilir.
   - **A3 (Güvensiz Sorgu):** `QueryAuditingService` AST izin listesine uymayan sorguyu reddederse sorgu çalıştırılmaz ve hata mesajı dönülür.
   - **A4 (Zaman Serisi Verisi):** `/api/visualize` zaman serisi tespit ederse AI çağrısı yapmadan `TimeSeriesDashboard` şablonunu anında döndürür.

---

## 6. Gereksinim–Test İzlenebilirlik Özeti

| Gereksinim | Doğrulama Yöntemi | İlgili Test Sınıfı / Bileşeni |
| --- | --- | --- |
| FR-01 | Birim Testi (Mock `HttpMessageHandler`) | `FindModelServiceTests` |
| FR-02 | Birim Testi (Mock `HttpMessageHandler`) | `GenerateQueryWithAIServiceTests` |
| FR-03 | Birim Testi (Roslyn AST allowlist & bypass testleri) | `QueryAuditingServiceTests` |
| FR-04, NFR-02 | Birim & Entegrasyon Testi (EF Core InMemory + Pool + `NoTracking`) | `MainServiceTests`, `ApiPipelineTests` |
| FR-05, FR-06 | Birim & Entegrasyon Testi (FluentValidation + SSE) | `PromptRequestValidatorTests`, `PromptControllerTests`, `ApiPipelineTests` |
| FR-07, FR-12, FR-13 | Birim & Entegrasyon Testi (`WebApplicationFactory` + `ProblemDetails`) | `GlobalExceptionHandlerTests`, `ApiPipelineTests` |
| NFR-05, NFR-07, NFR-08 | Yapılandırma, `SonarAnalyzer.CSharp` & GitHub Actions CI | `Directory.Build.props`, `docker-compose.yml`, `.github/workflows/ci.yml` |
