using System.Net;
using DemographCube.Application.DTOs;
using DemographCube.Application.Options;
using DemographCube.Application.Services;
using DemographCube.Api.Tests.Helpers;
using DemographCube.Domain.Enums;
using DemographCube.Infrastructure.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DemographCube.Api.Tests.Services;

public class GenerateQueryWithAIServiceTests
{
    private static IOptions<AiOptions> BuildOptions() =>
        Microsoft.Extensions.Options.Options.Create(new AiOptions
        {
            ApiKey = "test-key",
            BaseUrl = "https://mock.openai.local/v1/responses",
            Model = "gpt-5.4-nano",
            ReasoningEffort = "medium",
            ServiceTier = "fast",
            MaxOutputTokens = 2500
        });

    private static GenerateQueryWithAIService CreateSut(StubHttpMessageHandler handler)
    {
        var options = BuildOptions();
        var client = new OpenAiResponsesClient(new HttpClient(handler), options, NullLogger<OpenAiResponsesClient>.Instance);
        return new GenerateQueryWithAIService(client, options, NullLogger<GenerateQueryWithAIService>.Instance);
    }

    [Fact]
    public async Task GenerateQueryDb_ReturnsEmptyWithoutCallingApi_WhenFindModelFailed()
    {
        var handler = new StubHttpMessageHandler((_, _) => StubHttpMessageHandler.JsonResponse("{}"));
        var sut = CreateSut(handler);

        var result = await sut.GenerateQueryDb(new FindModelResponse { Success = false }, "Soru");

        Assert.Equal(string.Empty, result);
        Assert.Equal(0, handler.CallCount);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GenerateQueryDb_ReturnsEmptyWithoutCallingApi_WhenPromptIsBlank(string prompt)
    {
        var handler = new StubHttpMessageHandler((_, _) => StubHttpMessageHandler.JsonResponse("{}"));
        var sut = CreateSut(handler);

        var result = await sut.GenerateQueryDb(
            new FindModelResponse { Success = true, EntityType = EntityTypes.DimCity },
            prompt);

        Assert.Equal(string.Empty, result);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task GenerateQueryDb_ParsesAndTrimsQueryAndIncludesEntitySchemaInInstructions()
    {
        var envelope = StubHttpMessageHandler.WrapResponsesApiOutput(
            """{"query":"  await _context.CubeCityAgeSummary.OrderBy(x => x.AvgAgeYears).ToListAsync()  "}""");
        var handler = new StubHttpMessageHandler((_, _) => StubHttpMessageHandler.JsonResponse(envelope));
        var sut = CreateSut(handler);

        var result = await sut.GenerateQueryDb(
            new FindModelResponse { Success = true, EntityType = EntityTypes.CubeCityAgeSummary },
            "En genç iller hangileri?");

        Assert.Equal("await _context.CubeCityAgeSummary.OrderBy(x => x.AvgAgeYears).ToListAsync()", result);
        Assert.Contains("Entity: CubeCityAgeSummary", handler.LastRequestBody);
        Assert.Contains("AddressCity", handler.LastRequestBody);
        Assert.Contains("AvgAgeYears", handler.LastRequestBody);
    }

    [Theory]
    [InlineData("{bad json")]
    [InlineData("""{"other":"value"}""")]
    [InlineData("""{"query":123}""")]
    [InlineData("")]
    public async Task GenerateQueryDb_ReturnsEmpty_WhenAiReturnsInvalidOrMissingQueryJson(string innerText)
    {
        var envelope = StubHttpMessageHandler.WrapResponsesApiOutput(innerText);
        var handler = new StubHttpMessageHandler((_, _) => StubHttpMessageHandler.JsonResponse(envelope));
        var sut = CreateSut(handler);

        var result = await sut.GenerateQueryDb(
            new FindModelResponse { Success = true, EntityType = EntityTypes.DimCity },
            "İlleri listele");

        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public async Task GenerateQueryDb_ThrowsHttpRequestException_WhenApiReturnsErrorStatus()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            StubHttpMessageHandler.JsonResponse("""{"error":"bad gateway"}""", HttpStatusCode.BadGateway));
        var sut = CreateSut(handler);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            sut.GenerateQueryDb(
                new FindModelResponse { Success = true, EntityType = EntityTypes.DimCity },
                "İlleri listele"));
    }
}
