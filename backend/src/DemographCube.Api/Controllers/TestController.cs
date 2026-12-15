using DemographCube.Application.DTOs;
using DemographCube.Application.Interfaces;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace DemographCube.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class TestController : ControllerBase
{
    private const string DefaultPrompt =
        "Ankara'da ikamet edenlerin sayıca kaçı ve yüzde kaçı Ankara kütüğüne, kaçı ve yüzde kaçı diğer illerin kütüğüne kayıtlı?";

    private readonly IMainService _mainService;
    private readonly IValidator<PromptRequest> _validator;

    public TestController(IMainService mainService, IValidator<PromptRequest> validator)
    {
        _mainService = mainService;
        _validator = validator;
    }

    [HttpGet]
    public async Task<IActionResult> RunDefaultTest(
        CancellationToken cancellationToken,
        [FromQuery] string? prompt = null)
    {
        var request = new PromptRequest
        {
            Prompt = string.IsNullOrWhiteSpace(prompt) ? DefaultPrompt : prompt
        };

        await _validator.ValidateAndThrowAsync(request, cancellationToken);

        var result = await _mainService.ProcessPromptAsync(request.Prompt.Trim(), cancellationToken);
        if (!result.Success || string.IsNullOrWhiteSpace(result.GeneratedQuery))
        {
            return Ok(result);
        }

        var data = await _mainService.RunTheQueryAsync<object>(result.GeneratedQuery, cancellationToken);
        return Ok(result with { Data = data });
    }
}
