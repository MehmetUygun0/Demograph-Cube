using Microsoft.AspNetCore.Mvc;

namespace DemographCube.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
    /// <summary>
    /// Returns a simple health status response.
    /// </summary>
    [HttpGet]
    public IActionResult Get()
    {
        return Ok(new { status = "ok", service = "DemographCube.Api", timestamp = DateTime.UtcNow });
    }
}
