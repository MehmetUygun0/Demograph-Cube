using System.Reflection;
using System.Text;
using System.Text.Json;
using DemographCube.Api.DTOs;
using DemographCube.Api.Models;
using DemographCube.Api.Services.Interfaces;

namespace DemographCube.Api.Services;

public class GenerateQueryWithAIService : IGenerateQueryWithAIService
{
    private readonly IOpenAiResponsesClient _openAiClient;
    private readonly IConfiguration _configuration;
    private static readonly string basePrompt = """
        You are a .NET Entity Framework Core (EF Core) LINQ query generator.
        Task: Generate ONLY a single valid, read-only EF Core LINQ query for the user's question using the provided Entity schema.

        Rules:
        1. Use ONLY the Entity name and exact property names/types given below. Never invent columns or entities.
        2. The DbContext variable is `_context`, and each DbSet name matches the Entity name (`_context.<EntityName>`).
        3. Always start with `await _context.<EntityName>` and end with an async terminal method (`.ToListAsync()`, `.FirstOrDefaultAsync()`, `.CountAsync()`, `.SumAsync()`, etc.).
        4. Follow EF Core SQL translation rules: after `GroupBy(...)`, use only `Key` and aggregate calls (`Count()`, `Sum()`, `Average()`, `Min()`, `Max()`). NEVER use `GroupBy(...).SelectMany(...)` or `OrderBy`/`Take` inside a group. If the schema already has rank columns (`RankByGender`, `RankOverall`), filter directly with `Where(x => x.RankByGender <= N)` instead of `GroupBy`.
        5. For Turkish text filters (cities, names), preserve Turkish characters (do not transliterate ı/İ/ş/ğ/ü/ö/ç to ASCII) and default to lowercase (e.g., "izmir", "istanbul", "alperen"). For `CityType` in `CubeNameTrendsByYearCity`, use `"Address"` (residence city) or `"Homeland"` (hometown/registry city).
        6. Read-only queries ONLY. NEVER use `Add`, `Update`, `Remove`, `SaveChanges`, `ExecuteDelete`, `ExecuteUpdate`, `FromSqlRaw`, `ExecuteSqlRaw`, or any mutating call.
        7. Return ONLY valid JSON with no extra text or markdown:
           {"query": ""}
        8. If the schema is insufficient or the request mutates data, return `{"query": ""}`.

        Available Entity and Columns:

        """;

    public GenerateQueryWithAIService(IOpenAiResponsesClient openAiClient, IConfiguration configuration)
    {
        _openAiClient = openAiClient;
        _configuration = configuration;
    }

    private static readonly Dictionary<EntityTypes, Type> EntityTypeMap = new()
    {
        [EntityTypes.CubeBirthdayDayOfYear] = typeof(CubeBirthdayDayOfYear),
        [EntityTypes.CubeBirthDeathMonthly] = typeof(CubeBirthDeathMonthly),
        [EntityTypes.CubeCityAgeSummary] = typeof(CubeCityAgeSummary),
        [EntityTypes.CubeCityMigrationSummary] = typeof(CubeCityMigrationSummary),
        [EntityTypes.CubeFertilityByYearCity] = typeof(CubeFertilityByYearCity),
        [EntityTypes.CubeLifeExpectancy] = typeof(CubeLifeExpectancy),
        [EntityTypes.CubeMigrationMatrix] = typeof(CubeMigrationMatrix),
        [EntityTypes.CubeNameTrendsByYear] = typeof(CubeNameTrendsByYear),
        [EntityTypes.CubeNameTrendsByYearCity] = typeof(CubeNameTrendsByYearCity),
        [EntityTypes.CubeParentAgeByYear] = typeof(CubeParentAgeByYear),
        [EntityTypes.DimCity] = typeof(DimCity),
        [EntityTypes.DimDate] = typeof(DimDate),
        [EntityTypes.FactPopulation] = typeof(FactPopulation),
        [EntityTypes.VwCityAgeOverall] = typeof(VwCityAgeOverall),
        [EntityTypes.VwLifeExpectancySummary] = typeof(VwLifeExpectancySummary),
        [EntityTypes.VwPeakBirthDeathSeason] = typeof(VwPeakBirthDeathSeason),
        [EntityTypes.VwTopNamesByYear] = typeof(VwTopNamesByYear)
    };

    private static readonly Dictionary<EntityTypes, string> EntityColumnsCache = BuildEntityColumnsCache();

    public async Task<string> GenerateQueryDb(FindModelResponse findModelResponse, string promptOfUser, CancellationToken cancellationToken = default)
    {
        if (findModelResponse is null || !findModelResponse.Success || string.IsNullOrWhiteSpace(promptOfUser))
        {
            return string.Empty;
        }

        string prompt1 = BuildEntityColumnsText(findModelResponse);
        if (string.IsNullOrWhiteSpace(prompt1))
        {
            return string.Empty;
        }

        var model = _configuration["AI:Model"] ?? "gpt-5-nano";
        var reasoningEffort = _configuration["AI:ReasoningEffort"] ?? "low";
        var serviceTier = _configuration["AI:ServiceTier"] ?? "fast";
        var maxOutputTokens = _configuration.GetValue<int?>("AI:MaxOutputTokens") ?? 2500;
        var instructions = $"{basePrompt}{prompt1}";

        var aiOutputText = await _openAiClient.CreateStructuredOutputAsync(
            new OpenAiResponsesRequest
            {
                Model = model,
                Instructions = instructions,
                Input = promptOfUser,
                MaxOutputTokens = maxOutputTokens,
                ReasoningEffort = reasoningEffort,
                ServiceTier = serviceTier,
                SchemaName = "generate_query_response",
                Schema = new
                {
                    type = "object",
                    properties = new
                    {
                        query = new
                        {
                            type = "string"
                        }
                    },
                    required = new[] { "query" },
                    additionalProperties = false
                }
            },
            cancellationToken);

        return ParseQueryResponse(aiOutputText);
    }

    private static string ParseQueryResponse(string text)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            using var queryDoc = JsonDocument.Parse(text);
            if (queryDoc.RootElement.TryGetProperty("query", out var queryProp) &&
                queryProp.ValueKind == JsonValueKind.String)
            {
                return queryProp.GetString()?.Trim() ?? string.Empty;
            }

            return string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string BuildEntityColumnsText(FindModelResponse findModelResponse)
    {
        if (findModelResponse is null || !EntityColumnsCache.TryGetValue(findModelResponse.EntityType, out var columnsText))
        {
            return string.Empty;
        }

        return columnsText;
    }

    private static Dictionary<EntityTypes, string> BuildEntityColumnsCache()
    {
        var cache = new Dictionary<EntityTypes, string>(EntityTypeMap.Count);
        var nullabilityContext = new NullabilityInfoContext();

        foreach (var (entityType, clrType) in EntityTypeMap)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Entity: {clrType.Name}");

            var properties = clrType.GetProperties(BindingFlags.Public | BindingFlags.Instance);
            foreach (var property in properties)
            {
                var typeName = FormatTypeName(property, nullabilityContext);
                sb.AppendLine($"- {property.Name} ({typeName})");
            }

            cache[entityType] = sb.ToString().TrimEnd();
        }

        return cache;
    }

    private static string FormatTypeName(PropertyInfo property, NullabilityInfoContext nullabilityContext)
    {
        var type = property.PropertyType;
        var underlyingType = Nullable.GetUnderlyingType(type);
        var isNullableValueType = underlyingType is not null;
        var targetType = underlyingType ?? type;

        var alias = targetType switch
        {
            var t when t == typeof(string) => "string",
            var t when t == typeof(int) => "int",
            var t when t == typeof(long) => "long",
            var t when t == typeof(short) => "short",
            var t when t == typeof(byte) => "byte",
            var t when t == typeof(decimal) => "decimal",
            var t when t == typeof(double) => "double",
            var t when t == typeof(float) => "float",
            var t when t == typeof(bool) => "bool",
            _ => targetType.Name
        };

        if (isNullableValueType)
        {
            return $"{alias}?";
        }

        if (!targetType.IsValueType && nullabilityContext.Create(property).ReadState == NullabilityState.Nullable)
        {
            return $"{alias}?";
        }

        return alias;
    }
}
