using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FeedForward.API.Controllers;

// Liveness for monitoring and the frontend: 200 when the database answers, 503 when it does not. No personal data.
[Route("api/v1/health")]
public class HealthController : ApiControllerBase
{
    private readonly IHealthService _healthService;

    public HealthController(IHealthService healthService) => _healthService = healthService;

    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(HealthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HealthResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Get()
    {
        var health = await _healthService.CheckAsync();
        return health.Database == "Up" ? Ok(health) : StatusCode(StatusCodes.Status503ServiceUnavailable, health);
    }
}
