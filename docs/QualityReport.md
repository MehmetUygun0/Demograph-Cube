# Kod Kalitesi ve Statik Analiz Raporu — Demograph Cube

- **Proje:** Demograph Cube (`MehmetUygun0/Demograph-Cube`)
- **Rapor Tarihi:** 15.12.2026
- **Kapsam:** Backend (`.NET 11`, Clean Architecture + xUnit Test Paketi) ve Frontend (`Next.js 16` / `TypeScript`)

---

## 1. Özet Sonuçlar

| Kontrol Alanı | Araç / Yöntem | Komut | Sonuç |
| --- | --- | --- | --- |
| **Backend Derleme & Statik Analiz** | .NET 11 SDK + `SonarAnalyzer.CSharp` (`10.38.0.16364`) | `dotnet build backend/DemographCube.slnx --configuration Release` | **Başarılı** (`0 Uyarı`, `0 Hata`) |
| **Backend Birim & Entegrasyon Testleri** | `xUnit` + `Moq` + `EF Core InMemory` + `WebApplicationFactory` | `dotnet test backend/DemographCube.slnx --configuration Release --no-build` | **Başarılı** (`148/148` geçti, `0` başarısız, `0` atlanan) |
| **Frontend Tip Kontrolü** | `TypeScript` (`tsc --noEmit`) | `npm --prefix frontend run typecheck` | **Başarılı** (`0` hata) |
| **Frontend Kod Analizi (Lint)** | `ESLint` (`eslint-config-next`) | `npm --prefix frontend run lint` | **Başarılı** (`0` hata) |

---

## 2. Backend Statik Analizi (`SonarAnalyzer.CSharp`)

`backend/Directory.Build.props` üzerinden tüm C# projelerine (`Domain`, `Application`, `Infrastructure`, `Api`, `Tests`) derleme zamanında **`SonarAnalyzer.CSharp` v10.38.0.16364** uygulanmaktadır.

15.12.2026 tarihli `Release` derlemesinde:
- `DemographCube.Domain` — `0` uyarı, `0` hata
- `DemographCube.Application` — `0` uyarı, `0` hata
- `DemographCube.Infrastructure` — `0` uyarı, `0` hata
- `DemographCube.Api` — `0` uyarı, `0` hata
- `DemographCube.Api.Tests` — `0` uyarı, `0` hata

---

## 3. Test Sonuçları (`DemographCube.Api.Tests`)

- **Toplam Test:** `148`
- **Başarılı:** `148`
- **Başarısız:** `0`
- **Atlanan:** `0`
- **Süre:** `6 s`

---

## 4. SonarQube / SonarCloud Sunucu Durumu

Bu repoda şu an harici bir **SonarQube** veya **SonarCloud** sunucusu (`sonar-project.properties` veya CI üzerinde `sonar-scanner` adımı) yapılandırılmamıştır; Sonar kuralları yerel ve CI derlemelerinde `SonarAnalyzer.CSharp` NuGet analizörü üzerinden çalıştırılmaktadır.

İleride SonarCloud veya SonarQube sunucusu bağlandığında Quality Gate ve Code Coverage ekran görüntüleri bu bölüme eklenebilir.
