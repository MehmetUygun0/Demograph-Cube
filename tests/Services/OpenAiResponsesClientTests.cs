using System.Net;
using System.Text.Json;
using DemographCube.Application.DTOs;
using DemographCube.Application.Options;
using DemographCube.Api.Tests.Helpers;
using DemographCube.Infrastructure.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DemographCube.Api.Tests.Services;

public class OpenAiResponsesClientTests
{
    private static IOptions<AiOptions> BuildOptions(
        string apiKey = "test-key",
        string baseUrl = "https://mock.openai.local/v1/responses") =>
        Microsoft.Extensions.Options.Options.Create(new AiOptions
        {
            ApiKey = apiKey,
            BaseUrl = baseUrl
        });

    private static OpenAiResponsesRequest CreateRequest() => new()
    {
        Model = "gpt-4.1-mini",
        Instructions = "Test instructions",
        Input = "Test input",
        SchemaName = "test_schema",
        Schema = new { type = "object" },
        MaxOutputTokens = 512,
        ReasoningEffort = "low",
        ServiceTier = "fast"
    };

    [Fact]
    public async Task CreateStructuredOutputAsync_ThrowsInvalidOperationException_WhenApiKeyMissing()
    {
        var handler = new StubHttpMessageHandler((_, _) => StubHttpMessageHandler.JsonResponse("{}"));
        var sut = new OpenAiResponsesClient(
            new HttpClient(handler),
            BuildOptions(apiKey: ""),
            NullLogger<OpenAiResponsesClient>.Instance);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sut.CreateStructuredOutputAsync(CreateRequest()));

        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task CreateStructuredOutputAsync_SendsBearerAuthAndExtractsOutputText()
    {
        var envelope = StubHttpMessageHandler.WrapResponsesApiOutput("""{"ok":true}""");
        var handler = new StubHttpMessageHandler((_, _) => StubHttpMessageHandler.JsonResponse(envelope));
        var sut = new OpenAiResponsesClient(
            new HttpClient(handler),
            BuildOptions(),
            NullLogger<OpenAiResponsesClient>.Instance);

        var result = await sut.CreateStructuredOutputAsync(CreateRequest());

        Assert.Equal("""{"ok":true}""", result);
        Assert.Equal(1, handler.CallCount);
        Assert.Equal("Bearer", handler.LastRequest?.Headers.Authorization?.Scheme);
        Assert.Equal("test-key", handler.LastRequest?.Headers.Authorization?.Parameter);
        Assert.Equal("https://mock.openai.local/v1/responses", handler.LastRequest?.RequestUri?.ToString());

        using var sentDoc = JsonDocument.Parse(handler.LastRequestBody!);
        Assert.Equal("gpt-4.1-mini", sentDoc.RootElement.GetProperty("model").GetString());
        Assert.Equal("low", sentDoc.RootElement.GetProperty("reasoning").GetProperty("effort").GetString());
        Assert.Equal("fast", sentDoc.RootElement.GetProperty("service_tier").GetString());
        Assert.Equal("json_schema", sentDoc.RootElement.GetProperty("text").GetProperty("format").GetProperty("type").GetString());
    }

    [Fact]
    public async Task CreateStructuredOutputAsync_ThrowsHttpRequestException_OnNonSuccessStatus()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            StubHttpMessageHandler.JsonResponse("""{"error":"unauthorized"}""", HttpStatusCode.Unauthorized));
        var sut = new OpenAiResponsesClient(
            new HttpClient(handler),
            BuildOptions(),
            NullLogger<OpenAiResponsesClient>.Instance);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            sut.CreateStructuredOutputAsync(CreateRequest()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{not-valid-json")]
    [InlineData("""{"id":"1"}""")]
    [InlineData("""{"output":[{"content":[]}]}""")]
    public void ExtractOutputText_ReturnsEmpty_WhenEnvelopeInvalidOrMissingText(string rawJson)
    {
        var extracted = OpenAiResponsesClient.ExtractOutputText(rawJson);

        Assert.Equal(string.Empty, extracted);
    }
}
