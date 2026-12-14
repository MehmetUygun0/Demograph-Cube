using System.Net;
using DemographCube.Api.DTOs;
using DemographCube.Api.Services;
using DemographCube.Api.Tests.Helpers;
using Microsoft.Extensions.Configuration;

namespace DemographCube.Api.Tests.Services;

public class FindModelServiceTests
{
    private static IConfiguration BuildConfig() =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AI:ApiKey"] = "test-key",
                ["AI:BaseUrl"] = "https://mock.openai.local/v1/responses",
                ["AI:FindModel"] = "gpt-4.1-mini",
                ["AI:MaxOutputTokens"] = "1500"
            })
            .Build();

    private static FindModelService CreateSut(StubHttpMessageHandler handler)
    {
        var config = BuildConfig();
        var client = new OpenAiResponsesClient(new HttpClient(handler), config);
        return new FindModelService(client, config);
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
