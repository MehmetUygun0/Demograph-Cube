using System.Text.Json;
using System.Text.Json.Serialization;
using DemographCube.Application.DTOs;
using DemographCube.Application.Interfaces;
using DemographCube.Application.Options;
using DemographCube.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DemographCube.Application.Services;

public sealed class FindModelService : IFindModelService
{
    private readonly IOpenAiResponsesClient _openAiClient;
    private readonly AiOptions _aiOptions;
    private readonly ILogger<FindModelService> _logger;

    private static readonly string[] AllowedEntityNames = Enum.GetNames<EntityTypes>();

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly string BasePrompt = """
        You are a database table/entity selector.
        Task: Analyze the user's question and select the SINGLE most suitable table (Entity) name from the list below.

        Rules:
        1. Select ONLY one exact table name from the list below. Never invent a name.
        2. Prefer matching summary cube/view tables first; choose `FactPopulation` only if summary tables cannot answer the question.
        3. If the question is unrelated to these tables or no table fits, return `success: false` and `entityType: null`.
        4. Return ONLY valid JSON with no extra text or markdown:
           {"entityType": "", "success": true}
           Or when no table matches:
           {"entityType": null, "success": false}

        Available Tables:
        """;

    private static readonly string TablesCatalog = """
        CubeBirthDeathMonthly : Yıllara, Aylara ve Mevsimlere Göre Doğum/Vefat Sayıları (olay yılı, olay ayı, ay adı, mevsim, cinsiyet, doğum sayısı, vefat sayısı)
        VwPeakBirthDeathSeason : Doğum ve Vefatların Pik Yaptığı Aylar ve Mevsimler (tüm yıllar toplamı; ay adı, mevsim, toplam doğum sayısı, toplam vefat sayısı)
        CubeBirthdayDayOfYear : Yılın Her Günü İçin Doğum Günü Sayısı (doğum ayı, doğum günü, ay adı, toplam doğan sayısı, hayatta olan sayısı, vefat eden sayısı)
        CubeLifeExpectancy : Ortalama Yaşam Süresi (vefat yılı, memleket/kütük ili, cinsiyet, ortalama yaşam süresi yılı)
        VwLifeExpectancySummary : Cinsiyete Göre Genel Ortalama Yaşam Süresi Özeti (cinsiyet, toplam vefat sayısı, ortalama yaşam süresi yılı)
        CubeMigrationMatrix : İller Arası Göç Matrisi (kütük/memleket ili, ikamet ili, kişi ve hayatta olan sayıları)
        CubeCityMigrationSummary : En Çok Göç Alan/Veren İller ve İkamet Edenlerin Kendi Kütüğü / Başka İl Kütüğü Sayıları ile Yüzdeleri (kapsam, il adı, kendi kütüğü yüzdesi, başka il kütüğü yüzdesi, net göç sayısı)
        CubeParentAgeByYear : Yıl Bazlı Ortalama Anne ve Baba Olma Yaşı (doğum yılı, doğumda ortalama anne yaşı, doğumda ortalama baba yaşı)
        CubeNameTrendsByYear : Türkiye Geneli Tüm Zamanlar En Çok Kullanılan İsimler ve Yıl Bazlı İsim Trendleri (doğum yılı, ad/isim, cinsiyet, kişi sayısı; yıl belirtilmeyen genel en popüler isimler için bunu seç)
        CubeNameTrendsByYearCity : İllere ve Yıllara Göre İsim Trendleri ve En Çok Verilen İsimler (il tipi: Address=ikamet / Homeland=kütük, il adı, doğum yılı, ad/isim, cinsiyet, kişi sayısı)
        VwTopNamesByYear : Belirli Bir Yılda veya Yıllara Göre İlk N En Popüler İsim Sıralaması (doğum yılı, ad/isim, cinsiyet, kişi sayısı, genel sıralama, cinsiyete göre sıralama; yalnızca yıl bazlı sıralamalarda seç)
        CubeCityAgeSummary : İllere ve Cinsiyete Göre İkamet Edenlerin Yaş Ortalaması ve Yaş Piramidi (ikamet ili, cinsiyet, ortalama yaş, 0-14 yaş, 15-24 yaş, 25-44 yaş, 45-64 yaş, 65+ yaş grupları)
        VwCityAgeOverall : İllere Göre Genel İkamet Yaş Ortalaması ve Yaş Piramidi (cinsiyet toplamlı; ikamet ili, ortalama yaş, yaş grupları)
        CubeFertilityByYearCity : Yıllara ve İllere Göre Ortalama Çocuk Sayısı Değişimi (yıl tipi, kohort yılı, il adı, anne sayısı, anne başına ortalama çocuk sayısı)
        FactPopulation : Ana Nüfus Fact Tablosu (108.35M temizlenmiş kayıt; özet tablolarda olmayan özel yaş, göç, yaşam süresi ve demografi sorguları)
        DimDate : Tarih Boyut Tablosu (1880-2026 arası yıl, çeyrek, ay, mevsim ve on yıl bilgileri)
        DimCity : İl Boyut Tablosu (normalize edilmiş kütük ve ikamet il adları; il anahtarı, il adı)
        """;

    public FindModelService(
        IOpenAiResponsesClient openAiClient,
        IOptions<AiOptions> aiOptions,
        ILogger<FindModelService> logger)
    {
        _openAiClient = openAiClient;
        _aiOptions = aiOptions.Value;
        _logger = logger;
    }

    public async Task<FindModelResponse> FindModelAsync(string promptOfUser, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(promptOfUser))
        {
            return new FindModelResponse { Success = false };
        }

        var model = string.IsNullOrWhiteSpace(_aiOptions.FindModel) ? "gpt-4.1-mini" : _aiOptions.FindModel;
        var maxOutputTokens = _aiOptions.MaxOutputTokens > 0 ? _aiOptions.MaxOutputTokens : 2500;
        var instructions = $"{BasePrompt}\n{TablesCatalog}";

        var aiOutputText = await _openAiClient.CreateStructuredOutputAsync(
            new OpenAiResponsesRequest
            {
                Model = model,
                Instructions = instructions,
                Input = promptOfUser,
                MaxOutputTokens = maxOutputTokens,
                SchemaName = "find_model_response",
                Schema = new
                {
                    type = "object",
                    properties = new
                    {
                        entityType = new
                        {
                            anyOf = new object[]
                            {
                                new { type = "string", @enum = AllowedEntityNames },
                                new { type = "null" }
                            }
                        },
                        success = new { type = "boolean" }
                    },
                    required = new[] { "entityType", "success" },
                    additionalProperties = false
                }
            },
            cancellationToken);

        var parsed = ParseResponse(aiOutputText);
        if (parsed.Success)
        {
            _logger.LogInformation("Model seçildi. Model={Model}, EntityType={EntityType}", model, parsed.EntityType);
        }
        else
        {
            _logger.LogInformation("Model eşleştirilemedi. Model={Model}", model);
        }

        return parsed;
    }

    private static FindModelResponse ParseResponse(string text)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return new FindModelResponse { Success = false };
            }

            var aiResult = JsonSerializer.Deserialize<FindModelAiResult>(text, JsonOptions);
            if (aiResult is { Success: true, EntityType: not null })
            {
                return new FindModelResponse
                {
                    EntityType = aiResult.EntityType.Value,
                    Success = true
                };
            }

            return new FindModelResponse { Success = false };
        }
        catch
        {
            return new FindModelResponse { Success = false };
        }
    }

    private sealed record FindModelAiResult(EntityTypes? EntityType, bool Success);
}
