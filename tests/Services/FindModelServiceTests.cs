using System.Net;
using DemographCube.Application.Options;
using DemographCube.Application.Services;
using DemographCube.Api.Tests.Helpers;
using DemographCube.Domain.Enums;
using DemographCube.Infrastructure.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DemographCube.Api.Tests.Services;

public class FindModelServiceTests
{
    private static IOptions<AiOptions> BuildOptions() =>
        Microsoft.Extensions.Options.Options.Create(new AiOptions
        {
            ApiKey = "test-key",
            BaseUrl = "https://mock.openai.local/v1/responses",
            FindModel = "gpt-4.1-mini",
            MaxOutputTokens = 1500
        });

    private static FindModelService CreateSut(StubHttpMessageHandler handler)
    {
        var options = BuildOptions();
        var client = new OpenAiResponsesClient(new HttpClient(handler), options, NullLogger<OpenAiResponsesClient>.Instance);
        return new FindModelService(client, options, NullLogger<FindModelService>.Instance);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task FindModelAsync_ReturnsFailureWithoutCallingApi_WhenPromptIsEmpty(string prompt)
    {
        var handler = new StubHttpMessageHandler((_, _) => StubHttpMessageHandler.JsonResponse("{}"));
        var sut = CreateSut(handler);

        var result = await sut.FindModelAsync(prompt);

        Assert.False(result.Success);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task FindModelAsync_ParsesValidEntityTypeAndSuccessTrue()
    {
        var envelope = StubHttpMessageHandler.WrapResponsesApiOutput(
            """{"entityType":"CubeCityMigrationSummary","success":true}""");
        var handler = new StubHttpMessageHandler((_, _) => StubHttpMessageHandler.JsonResponse(envelope));
        var sut = CreateSut(handler);

        var result = await sut.FindModelAsync("En çok göç alan iller hangileri?");

        Assert.True(result.Success);
        Assert.Equal(EntityTypes.CubeCityMigrationSummary, result.EntityType);
    }

    [Fact]
    public async Task FindModelAsync_ReturnsFailure_WhenAiIndicatesNoMatchingTable()
    {
        var envelope = StubHttpMessageHandler.WrapResponsesApiOutput(
            """{"entityType":null,"success":false}""");
        var handler = new StubHttpMessageHandler((_, _) => StubHttpMessageHandler.JsonResponse(envelope));
        var sut = CreateSut(handler);

        var result = await sut.FindModelAsync("Hava durumu nedir?");

        Assert.False(result.Success);
    }

    [Fact]
    public async Task FindModelAsync_ReturnsFailure_WhenSuccessTrueButEntityTypeIsNull()
    {
        var envelope = StubHttpMessageHandler.WrapResponsesApiOutput(
            """{"entityType":null,"success":true}""");
        var handler = new StubHttpMessageHandler((_, _) => StubHttpMessageHandler.JsonResponse(envelope));
        var sut = CreateSut(handler);

        var result = await sut.FindModelAsync("Test sorusu");

        Assert.False(result.Success);
    }

    [Theory]
    [InlineData("{invalid json")]
    [InlineData("""{"entityType":"NonExistentTable","success":true}""")]
    [InlineData("")]
    public async Task FindModelAsync_ReturnsFailure_WhenAiReturnsMalformedOrUnknownSchema(string innerText)
    {
        var envelope = StubHttpMessageHandler.WrapResponsesApiOutput(innerText);
        var handler = new StubHttpMessageHandler((_, _) => StubHttpMessageHandler.JsonResponse(envelope));
        var sut = CreateSut(handler);

        var result = await sut.FindModelAsync("Test sorusu");

        Assert.False(result.Success);
    }

    [Fact]
    public async Task FindModelAsync_ReturnsFailure_WhenResponsesEnvelopeHasNoOutput()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            StubHttpMessageHandler.JsonResponse("""{"id":"resp_empty","output":[]}"""));
        var sut = CreateSut(handler);

        var result = await sut.FindModelAsync("Test sorusu");

        Assert.False(result.Success);
    }

    [Fact]
    public async Task FindModelAsync_ThrowsHttpRequestException_WhenApiReturnsServerError()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            StubHttpMessageHandler.JsonResponse("""{"error":"server error"}""", HttpStatusCode.InternalServerError));
        var sut = CreateSut(handler);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            sut.FindModelAsync("Test sorusu"));
    }
}
