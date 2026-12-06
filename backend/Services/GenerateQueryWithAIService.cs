using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using DemographCube.Api.DTOs;
using DemographCube.Api.Models;
using DemographCube.Api.Services.Interfaces;
using Microsoft.Extensions.Configuration;

namespace DemographCube.Api.Services;

public class GenerateQueryWithAIService : IGenerateQueryWithAIService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;

    public GenerateQueryWithAIService(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _configuration = configuration;
    }

    private static readonly Dictionary<EntitiesTypyes, Type> EntityTypeMap = new()
    {
        [EntitiesTypyes.CubeBirthdayDayOfYear] = typeof(CubeBirthdayDayOfYear),
        [EntitiesTypyes.CubeBirthDayMonthly] = typeof(CubeBirthDeathMonthly),
        [EntitiesTypyes.CubeCityAgeSummary] = typeof(CubeCityAgeSummary),
        [EntitiesTypyes.CubeCityMigrationSummary] = typeof(CubeCityMigrationSummary),
        [EntitiesTypyes.CubeFertilityByYearCity] = typeof(CubeFertilityByYearCity),
        [EntitiesTypyes.CubeLifeExpectancy] = typeof(CubeLifeExpectancy),
        [EntitiesTypyes.CubeMigrationMatrix] = typeof(CubeMigrationMatrix),
        [EntitiesTypyes.CubeNameTrendsByYear] = typeof(CubeNameTrendsByYear),
        [EntitiesTypyes.CubeParentAgeByYear] = typeof(CubeParentAgeByYear),
        [EntitiesTypyes.DimCity] = typeof(DimCity),
        [EntitiesTypyes.DimDate] = typeof(DimDate),
        [EntitiesTypyes.FactPopulation] = typeof(FactPopulation),
        [EntitiesTypyes.VwCityAgeOverall] = typeof(VwCityAgeOverall),
        [EntitiesTypyes.VwLifeExpectancySummary] = typeof(VwLifeExpectancySummary),
        [EntitiesTypyes.VwPeakBirthDeathSeason] = typeof(VwPeakBirthDeathSeason),
        [EntitiesTypyes.VwTopNamesByYear] = typeof(VwTopNamesByYear)
    };

    public string BuildEntityColumnsText(FindModelResponse findModelResponse)
    {
        if (findModelResponse?.EntityType is null || findModelResponse.EntityType.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        var nullabilityContext = new NullabilityInfoContext();

        foreach (var entityEnum in findModelResponse.EntityType.Distinct())
        {
            if (!EntityTypeMap.TryGetValue(entityEnum, out var clrType))
            {
                continue;
            }

            if (sb.Length > 0)
            {
                sb.AppendLine();
            }

            sb.AppendLine($"Entity: {clrType.Name}");

            var properties = clrType.GetProperties(BindingFlags.Public | BindingFlags.Instance);
            foreach (var property in properties)
            {
                var typeName = FormatTypeName(property, nullabilityContext);
                sb.AppendLine($"- {property.Name} ({typeName})");
            }
        }

        return sb.ToString().TrimEnd();
    }

    public async Task<string> SendToModelAsync(string input)
    {
        var apiKey = _configuration["AI:ApiKey"];
        var baseUrl = _configuration["AI:BaseUrl"] ?? "https://api.openai.com/v1/responses";
        var model = _configuration["AI:Model"] ?? "gpt-5-nano";
        var reasoningEffort = _configuration["AI:ReasoningEffort"] ?? "minimal";
        var maxOutputTokens = _configuration.GetValue<int?>("AI:MaxOutputTokens") ?? 220;

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("AI:ApiKey is not configured.");
        }

        var payload = new
        {
            model,
            input,
            reasoning = new { effort = reasoningEffort },
            max_output_tokens = maxOutputTokens
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, baseUrl);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = JsonContent.Create(payload);

        using var response = await _httpClient.SendAsync(request);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadAsStringAsync();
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
