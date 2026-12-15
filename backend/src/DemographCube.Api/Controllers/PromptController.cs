using System.Text.Json;
using DemographCube.Application.DTOs;
using DemographCube.Application.Interfaces;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DemographCube.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[EnableRateLimiting("prompt-policy")]
public sealed class PromptController : ControllerBase
{
    private const string SseResultEvent = "result";
    private const string SseStatusEvent = "status";
    private static readonly JsonSerializerOptions SseJsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IMainService _mainService;
    private readonly IValidator<PromptRequest> _validator;
    private readonly ILogger<PromptController> _logger;

    public PromptController(
        IMainService mainService,
        IValidator<PromptRequest> validator,
        ILogger<PromptController> logger)
    {
        _mainService = mainService;
        _validator = validator;
        _logger = logger;
    }

    [HttpPost]
    public async Task<IActionResult> Post([FromBody] PromptRequest? request, CancellationToken cancellationToken)
    {
        var dto = request ?? new PromptRequest();
        await _validator.ValidateAndThrowAsync(dto, cancellationToken);

        var trimmedPrompt = dto.Prompt.Trim();
        var result = await _mainService.ProcessPromptAsync(trimmedPrompt, cancellationToken);
        if (!result.Success || string.IsNullOrWhiteSpace(result.GeneratedQuery))
        {
            return Ok(result);
        }

        try
        {
            var data = await _mainService.RunTheQueryAsync<object>(result.GeneratedQuery, cancellationToken);
            return Ok(result with { Data = data });
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Üretilen sorgu çalıştırılırken hata oluştu. EntityType={EntityType}", result.EntityType);
            return Ok(result with
            {
                Success = false,
                Message = "SQL sorgusu üretilemedi veya çalıştırılamadı."
            });
        }
    }

    [HttpPost("stream")]
    public async Task Stream([FromBody] PromptRequest? request, CancellationToken cancellationToken)
    {
        Response.ContentType = "text/event-stream; charset=utf-8";
        Response.Headers.CacheControl = "no-cache";

        async Task SendEventAsync(string eventName, object payload)
        {
            var json = JsonSerializer.Serialize(payload, SseJsonOptions);
            await Response.WriteAsync($"event: {eventName}\ndata: {json}\n\n", cancellationToken);
            await Response.Body.FlushAsync(cancellationToken);
        }

        var dto = request ?? new PromptRequest();
        var validation = await _validator.ValidateAsync(dto, cancellationToken);
        if (!validation.IsValid)
        {
            var firstError = validation.Errors[0].ErrorMessage;
            await SendEventAsync(SseResultEvent, new PromptResponse { Success = false, Message = firstError });
            return;
        }

        var trimmedPrompt = dto.Prompt.Trim();
        var result = await _mainService.ProcessPromptAsync(
            trimmedPrompt,
            cancellationToken,
            (step, message) => SendEventAsync(SseStatusEvent, new { step, message }));

        if (!result.Success || string.IsNullOrWhiteSpace(result.GeneratedQuery))
        {
            await SendEventAsync(SseResultEvent, result);
            return;
        }

        await SendEventAsync(SseStatusEvent, new { step = "running_query", message = "Veritabanı sorgusu çalıştırılıyor..." });

        try
        {
            var data = await _mainService.RunTheQueryAsync<object>(result.GeneratedQuery, cancellationToken);
            await SendEventAsync(SseResultEvent, result with { Data = data });
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SSE akışında sorgu çalıştırılırken hata oluştu. EntityType={EntityType}", result.EntityType);
            await SendEventAsync(SseResultEvent, result with
            {
                Success = false,
                Message = "SQL sorgusu üretilemedi veya çalıştırılamadı."
            });
        }
    }
}
