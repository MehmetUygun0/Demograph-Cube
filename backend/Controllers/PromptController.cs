using System.Text.Json;
using DemographCube.Api.DTOs;
using DemographCube.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DemographCube.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[EnableRateLimiting("prompt-policy")]
public class PromptController : ControllerBase
{
    private const string SseResultEvent = "result";
    private const string SseStatusEvent = "status";
    private static readonly JsonSerializerOptions SseJsonOptions = new(JsonSerializerDefaults.Web);
    private readonly IMainService _mainService;

    public PromptController(IMainService mainService)
    {
        _mainService = mainService;
    }

    [HttpPost]
    public async Task<IActionResult> Post([FromBody] PromptRequest request, CancellationToken cancellationToken)
    {
        var validationError = ValidatePrompt(request?.Prompt);
        if (validationError is not null)
        {
            return BadRequest(new { success = false, message = validationError });
        }

        var trimmedPrompt = request!.Prompt.Trim();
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
        catch
        {
            return Ok(result with
            {
                Success = false,
                Message = "SQL sorgusu üretilemedi veya çalıştırılamadı."
            });
        }
    }

    [HttpPost("stream")]
    public async Task Stream([FromBody] PromptRequest request, CancellationToken cancellationToken)
    {
        Response.ContentType = "text/event-stream; charset=utf-8";
        Response.Headers.CacheControl = "no-cache";

        async Task SendEventAsync(string eventName, object payload)
        {
            var json = JsonSerializer.Serialize(payload, SseJsonOptions);
            await Response.WriteAsync($"event: {eventName}\ndata: {json}\n\n", cancellationToken);
            await Response.Body.FlushAsync(cancellationToken);
        }

        var validationError = ValidatePrompt(request?.Prompt);
        if (validationError is not null)
        {
            await SendEventAsync(SseResultEvent, new PromptResponse { Success = false, Message = validationError });
            return;
        }

        var trimmedPrompt = request!.Prompt.Trim();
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
        catch
        {
            await SendEventAsync(SseResultEvent, result with
            {
                Success = false,
                Message = "SQL sorgusu üretilemedi veya çalıştırılamadı."
            });
        }
    }

    private static string? ValidatePrompt(string? prompt)
    {
        if (string.IsNullOrWhiteSpace(prompt))
        {
            return "Prompt boş olamaz.";
        }

        var trimmedLength = prompt.Trim().Length;
        if (trimmedLength < PromptRequest.MinPromptLength || trimmedLength > PromptRequest.MaxPromptLength)
        {
            return $"Prompt {PromptRequest.MinPromptLength} ile {PromptRequest.MaxPromptLength} karakter arasında olmalıdır.";
        }

        return null;
    }
}
