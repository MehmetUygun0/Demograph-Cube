using DemographCube.Api.Data;
using Microsoft.AspNetCore.Mvc;

namespace DemographCube.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
    private readonly TrCubeContext _context;
    private readonly IConfiguration _configuration;

    public HealthController(TrCubeContext context, IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    /// <summary>
    /// Veritabanı bağlantısını ve temel servis yapılandırmasını kontrol eder.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        bool databaseConnected;
        try
        {
            databaseConnected = await _context.Database.CanConnectAsync(cancellationToken);
        }
        catch
        {
            databaseConnected = false;
        }

        var aiConfigured = !string.IsNullOrWhiteSpace(_configuration["AI:ApiKey"]);
        var status = !databaseConnected
            ? "Unhealthy"
            : aiConfigured
                ? "Healthy"
                : "Degraded";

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
