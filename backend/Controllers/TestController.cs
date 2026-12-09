using DemographCube.Api.DTOs;
using DemographCube.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace DemographCube.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TestController : ControllerBase
{
    private const string DefaultPrompt =
        "Ankara'da ikamet edenlerin sayıca kaçı ve yüzde kaçı Ankara kütüğüne, kaçı ve yüzde kaçı diğer illerin kütüğüne kayıtlı?";

    private readonly IMainService _mainService;

    public TestController(IMainService mainService)
    {
        _mainService = mainService;
    }

    [HttpGet]
    public async Task<IActionResult> RunDefaultTest(CancellationToken cancellationToken, [FromQuery] string? prompt = null)
    {
        var promptController = new PromptController(_mainService);
        var request = new PromptRequest
        {
            Prompt = string.IsNullOrWhiteSpace(prompt) ? DefaultPrompt : prompt
        };
        return await promptController.Post(request, cancellationToken);
    }
}
