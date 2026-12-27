using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DemographCube.Application.DTOs;
using DemographCube.Application.Interfaces;
using DemographCube.Application.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DemographCube.Infrastructure.AI;

public sealed class OpenAiResponsesClient : IOpenAiResponsesClient
{
    private readonly HttpClient _httpClient;
    private readonly AiOptions _aiOptions;
    private readonly ILogger<OpenAiResponsesClient> _logger;

    public OpenAiResponsesClient(
        HttpClient httpClient,
        IOptions<AiOptions> aiOptions,
        ILogger<OpenAiResponsesClient> logger)
    {
        _httpClient = httpClient;
        _aiOptions = aiOptions.Value;
        _logger = logger;
    }

    public async Task<string> CreateStructuredOutputAsync(
        OpenAiResponsesRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_aiOptions.ApiKey))
        {
            throw new InvalidOperationException("AI:ApiKey is not configured.");
        }

        if (string.IsNullOrWhiteSpace(_aiOptions.BaseUrl))
        {
            throw new InvalidOperationException("AI:BaseUrl is not configured.");
        }

        var stopwatch = Stopwatch.StartNew();
        var payload = BuildPayload(request);

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, _aiOptions.BaseUrl);
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _aiOptions.ApiKey);
        httpRequest.Content = JsonContent.Create(payload);

        using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
        var rawJson = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning(
                "OpenAI isteği başarısız oldu. Model={Model}, Schema={SchemaName}, StatusCode={StatusCode}, ErrorBody={ErrorBody}",
                request.Model,
                request.SchemaName,
                (int)response.StatusCode,
                rawJson);
            response.EnsureSuccessStatusCode();
        }

        _logger.LogInformation(
            "OpenAI yanıtı alındı. Model={Model}, Schema={SchemaName}, StatusCode={StatusCode}, ElapsedMs={ElapsedMs}",
            request.Model,
            request.SchemaName,
            (int)response.StatusCode,
            stopwatch.ElapsedMilliseconds);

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
