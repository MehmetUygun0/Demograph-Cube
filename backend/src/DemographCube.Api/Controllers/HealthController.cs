using DemographCube.Application.Interfaces;
using DemographCube.Application.Options;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace DemographCube.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class HealthController : ControllerBase
{
    private readonly IDatabaseHealthChecker _databaseHealthChecker;
    private readonly AiOptions _aiOptions;

    public HealthController(
        IDatabaseHealthChecker databaseHealthChecker,
        IOptions<AiOptions> aiOptions)
    {
        _databaseHealthChecker = databaseHealthChecker;
        _aiOptions = aiOptions.Value;
    }

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var databaseConnected = await _databaseHealthChecker.CanConnectAsync(cancellationToken);
        var aiConfigured = !string.IsNullOrWhiteSpace(_aiOptions.ApiKey);

        var status = "Unhealthy";
        if (databaseConnected)
        {
            status = aiConfigured ? "Healthy" : "Degraded";
        }

        var payload = new
        {
            status,
            service = "DemographCube.Api",
            timestamp = DateTime.UtcNow,
            checks = new
            {
                database = databaseConnected ? "Healthy" : "Unhealthy",
                aiConfiguration = aiConfigured ? "Configured" : "Missing"
            }
        };

        return databaseConnected
            ? Ok(payload)
            : StatusCode(StatusCodes.Status503ServiceUnavailable, payload);
    }
}
