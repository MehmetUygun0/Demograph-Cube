using System.Text;
using System.Text.Json;
using DemographCube.Api.Controllers;
using DemographCube.Application.DTOs;
using DemographCube.Application.Interfaces;
using DemographCube.Application.Validators;
using DemographCube.Domain.Enums;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace DemographCube.Api.Tests.Controllers;

public class PromptControllerTests
{
    private readonly Mock<IMainService> _mainServiceMock = new();
    private readonly PromptRequestValidator _validator = new();

    private PromptController CreateSut(out MemoryStream responseBody)
    {
        responseBody = new MemoryStream();
        var controller = new PromptController(
            _mainServiceMock.Object,
            _validator,
            NullLogger<PromptController>.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };
        controller.HttpContext.Response.Body = responseBody;
        return controller;
    }

    private static List<(string Event, JsonElement Data)> ParseSseEvents(MemoryStream body)
    {
        body.Position = 0;
        var raw = Encoding.UTF8.GetString(body.ToArray());
        var blocks = raw.Split("\n\n", StringSplitOptions.RemoveEmptyEntries);
        var events = new List<(string, JsonElement)>();

        foreach (var block in blocks)
        {
            string? eventName = null;
            string? dataJson = null;

            foreach (var line in block.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.StartsWith("event: ", StringComparison.Ordinal))
                {
                    eventName = line["event: ".Length..];
                }
                else if (line.StartsWith("data: ", StringComparison.Ordinal))
                {
                    dataJson = line["data: ".Length..];
                }
            }

            if (eventName is not null && dataJson is not null)
            {
                using var doc = JsonDocument.Parse(dataJson);
                events.Add((eventName, doc.RootElement.Clone()));
            }
        }

        return events;
    }

    public static IEnumerable<object?[]> InvalidPrompts()
    {
        yield return [null, "Prompt boş olamaz."];
        yield return ["", "Prompt boş olamaz."];
        yield return ["   ", "Prompt boş olamaz."];
        yield return ["abcd", $"Prompt {PromptRequest.MinPromptLength} ile {PromptRequest.MaxPromptLength} karakter arasında olmalıdır."];
        yield return ["  a b  ", $"Prompt {PromptRequest.MinPromptLength} ile {PromptRequest.MaxPromptLength} karakter arasında olmalıdır."];
        yield return [$"a b {new string('x', PromptRequest.MaxPromptLength)}", $"Prompt {PromptRequest.MinPromptLength} ile {PromptRequest.MaxPromptLength} karakter arasında olmalıdır."];
        yield return ["ankara nüfusu", $"Prompt en az {PromptRequest.MinWordCount} kelime olmalıdır."];
    }

    [Theory]
    [MemberData(nameof(InvalidPrompts))]
    public async Task Post_ThrowsValidationException_WhenPromptIsInvalid(string? prompt, string expectedMessage)
    {
        var sut = CreateSut(out _);

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            sut.Post(new PromptRequest { Prompt = prompt! }, CancellationToken.None));

        Assert.Contains(ex.Errors, e => e.ErrorMessage == expectedMessage);
        _mainServiceMock.Verify(
            x => x.ProcessPromptAsync(It.IsAny<string>(), It.IsAny<CancellationToken>(), It.IsAny<Func<string, string, Task>?>()),
            Times.Never);
    }

    [Theory]
    [InlineData(PromptRequest.MinPromptLength)]
    [InlineData(PromptRequest.MaxPromptLength)]
    public async Task Post_AcceptsBoundaryPromptLengths(int length)
    {
        var sut = CreateSut(out _);
        var prompt = $"a b {new string('c', length - 4)}";

        _mainServiceMock
            .Setup(x => x.ProcessPromptAsync(prompt, It.IsAny<CancellationToken>(), null))
            .ReturnsAsync(new PromptResponse { Success = false, Message = "Tamam" });

        var actionResult = await sut.Post(new PromptRequest { Prompt = prompt }, CancellationToken.None);

        Assert.IsType<OkObjectResult>(actionResult);
        _mainServiceMock.Verify(x => x.ProcessPromptAsync(prompt, It.IsAny<CancellationToken>(), null), Times.Once);
    }

    [Theory]
    [MemberData(nameof(InvalidPrompts))]
    public async Task Stream_EmitsResultErrorEvent_WhenPromptIsInvalid(string? prompt, string expectedMessage)
    {
        var sut = CreateSut(out var responseBody);

        await sut.Stream(new PromptRequest { Prompt = prompt! }, CancellationToken.None);

        Assert.Equal("text/event-stream; charset=utf-8", sut.Response.ContentType);
        Assert.Equal("no-cache", sut.Response.Headers.CacheControl.ToString());

        var events = ParseSseEvents(responseBody);
        var evt = Assert.Single(events);
        Assert.Equal("result", evt.Event);
        Assert.False(evt.Data.GetProperty("success").GetBoolean());
        Assert.Equal(expectedMessage, evt.Data.GetProperty("message").GetString());
        _mainServiceMock.Verify(
            x => x.ProcessPromptAsync(It.IsAny<string>(), It.IsAny<CancellationToken>(), It.IsAny<Func<string, string, Task>?>()),
            Times.Never);
    }

    [Fact]
    public async Task Post_ReturnsFailureResponse_WhenRunTheQueryThrows()
    {
        var sut = CreateSut(out _);
        const string query = "await _context.DimCity.ToListAsync()";

        _mainServiceMock
            .Setup(x => x.ProcessPromptAsync("tüm illeri listele", It.IsAny<CancellationToken>(), null))
            .ReturnsAsync(new PromptResponse
            {
                Success = true,
                EntityType = EntityTypes.DimCity,
                GeneratedQuery = query
            });
        _mainServiceMock
            .Setup(x => x.RunTheQueryAsync<object>(query, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("DB hatası"));

        var actionResult = await sut.Post(new PromptRequest { Prompt = "  tüm illeri listele  " }, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(actionResult);
        var response = Assert.IsType<PromptResponse>(okResult.Value);
        Assert.False(response.Success);
        Assert.Equal("SQL sorgusu üretilemedi veya çalıştırılamadı.", response.Message);
    }

    [Fact]
    public async Task Post_RethrowsOperationCanceledException_WhenRunTheQueryIsCanceled()
    {
        var sut = CreateSut(out _);
        const string query = "await _context.DimCity.ToListAsync()";

        _mainServiceMock
            .Setup(x => x.ProcessPromptAsync("tüm illeri listele", It.IsAny<CancellationToken>(), null))
            .ReturnsAsync(new PromptResponse
            {
                Success = true,
                EntityType = EntityTypes.DimCity,
                GeneratedQuery = query
            });
        _mainServiceMock
            .Setup(x => x.RunTheQueryAsync<object>(query, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            sut.Post(new PromptRequest { Prompt = "tüm illeri listele" }, CancellationToken.None));
    }

    [Fact]
    public async Task Stream_EmitsFailureResultEvent_WhenRunTheQueryThrows()
    {
        var sut = CreateSut(out var responseBody);
        const string query = "await _context.DimCity.ToListAsync()";

        _mainServiceMock
            .Setup(x => x.ProcessPromptAsync("tüm illeri listele", It.IsAny<CancellationToken>(), It.IsAny<Func<string, string, Task>?>()))
            .ReturnsAsync(new PromptResponse
            {
                Success = true,
                EntityType = EntityTypes.DimCity,
                GeneratedQuery = query
            });
        _mainServiceMock
            .Setup(x => x.RunTheQueryAsync<object>(query, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("DB hatası"));

        await sut.Stream(new PromptRequest { Prompt = "tüm illeri listele" }, CancellationToken.None);

        var events = ParseSseEvents(responseBody);
        Assert.Equal(2, events.Count);
        Assert.Equal("status", events[0].Event);
        Assert.Equal("running_query", events[0].Data.GetProperty("step").GetString());
        Assert.Equal("result", events[1].Event);
        Assert.False(events[1].Data.GetProperty("success").GetBoolean());
        Assert.Equal("SQL sorgusu üretilemedi veya çalıştırılamadı.", events[1].Data.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Stream_RethrowsOperationCanceledException_WhenRunTheQueryIsCanceled()
    {
        var sut = CreateSut(out _);
        const string query = "await _context.DimCity.ToListAsync()";

        _mainServiceMock
            .Setup(x => x.ProcessPromptAsync("tüm illeri listele", It.IsAny<CancellationToken>(), It.IsAny<Func<string, string, Task>?>()))
            .ReturnsAsync(new PromptResponse
            {
                Success = true,
                EntityType = EntityTypes.DimCity,
                GeneratedQuery = query
            });
        _mainServiceMock
            .Setup(x => x.RunTheQueryAsync<object>(query, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            sut.Stream(new PromptRequest { Prompt = "tüm illeri listele" }, CancellationToken.None));
    }

    [Fact]
    public async Task Stream_SetsSseHeadersAndEmitsStatusBeforeResult_WhenPipelineSucceeds()
    {
        var sut = CreateSut(out var responseBody);
        const string query = "await _context.DimCity.ToListAsync()";

        _mainServiceMock
            .Setup(x => x.ProcessPromptAsync("tüm illeri listele", It.IsAny<CancellationToken>(), It.IsAny<Func<string, string, Task>?>()))
            .Returns<string, CancellationToken, Func<string, string, Task>?>(async (_, _, onStatus) =>
            {
                if (onStatus is not null)
                {
                    await onStatus("finding_model", "Tablo aranıyor...");
                    await onStatus("generating_query", "Sorgu üretiliyor...");
                }

                return new PromptResponse
                {
                    Success = true,
                    EntityType = EntityTypes.DimCity,
                    GeneratedQuery = query
                };
            });
        _mainServiceMock
            .Setup(x => x.RunTheQueryAsync<object>(query, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new { CityName = "ankara" }]);

        await sut.Stream(new PromptRequest { Prompt = "tüm illeri listele" }, CancellationToken.None);

        Assert.Equal("text/event-stream; charset=utf-8", sut.Response.ContentType);
        Assert.Equal("no-cache", sut.Response.Headers.CacheControl.ToString());

        var events = ParseSseEvents(responseBody);
        Assert.Equal(4, events.Count);
        Assert.Equal(("status", "finding_model"), (events[0].Event, events[0].Data.GetProperty("step").GetString()));
        Assert.Equal(("status", "generating_query"), (events[1].Event, events[1].Data.GetProperty("step").GetString()));
        Assert.Equal(("status", "running_query"), (events[2].Event, events[2].Data.GetProperty("step").GetString()));
        Assert.Equal("result", events[3].Event);
        Assert.True(events[3].Data.GetProperty("success").GetBoolean());
        Assert.Single(events[3].Data.GetProperty("data").EnumerateArray());
    }
}
