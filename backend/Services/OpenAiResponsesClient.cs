using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DemographCube.Api.Services.Interfaces;

namespace DemographCube.Api.Services;

public class OpenAiResponsesClient : IOpenAiResponsesClient
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;

    public OpenAiResponsesClient(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _configuration = configuration;
    }

    public async Task<string> CreateStructuredOutputAsync(
        OpenAiResponsesRequest request,
        CancellationToken cancellationToken = default)
    {
        var apiKey = _configuration["AI:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("AI:ApiKey is not configured.");
        }

        var baseUrl = _configuration["AI:BaseUrl"];
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            throw new InvalidOperationException("AI:BaseUrl is not configured.");
        }

        var payload = BuildPayload(request);

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, baseUrl);
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        httpRequest.Content = JsonContent.Create(payload);

        using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
        response.EnsureSuccessStatusCode();

        var rawJson = await response.Content.ReadAsStringAsync(cancellationToken);
        return ExtractOutputText(rawJson);
    }

    public static string ExtractOutputText(string rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return string.Empty;
        }

        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            if (!doc.RootElement.TryGetProperty("output", out var outputElement) ||
                outputElement.ValueKind != JsonValueKind.Array)
            {
                return string.Empty;
            }

            var text = outputElement.EnumerateArray()
                .Where(x => x.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array)
                .SelectMany(x => x.GetProperty("content").EnumerateArray())
                .Where(c => c.TryGetProperty("text", out var textProp) && textProp.ValueKind == JsonValueKind.String)
                .Select(c => c.GetProperty("text").GetString())
                .FirstOrDefault(t => !string.IsNullOrWhiteSpace(t));

            return text ?? string.Empty;
        }
        catch (JsonException)
        {
            return string.Empty;
        }
    }

    private static Dictionary<string, object?> BuildPayload(OpenAiResponsesRequest request)
    {
        var payload = new Dictionary<string, object?>
        {
            ["model"] = request.Model,
            ["instructions"] = request.Instructions,
            ["input"] = request.Input,
            ["max_output_tokens"] = request.MaxOutputTokens,
            ["text"] = new
            {
                format = new
                {
                    type = "json_schema",
                    name = request.SchemaName,
                    strict = true,
                    schema = request.Schema
                }
            }
        };

        if (!string.IsNullOrWhiteSpace(request.ReasoningEffort))
        {
            payload["reasoning"] = new { effort = request.ReasoningEffort };
        }

        if (!string.IsNullOrWhiteSpace(request.ServiceTier))
        {
            payload["service_tier"] = request.ServiceTier;
        }

        return payload;
    }
}
