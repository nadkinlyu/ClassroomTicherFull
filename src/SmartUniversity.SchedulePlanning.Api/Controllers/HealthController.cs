using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SmartUniversity.SchedulePlanning.Api.Controllers;

[ApiController]
[AllowAnonymous]
public sealed class HealthController : ControllerBase
{
    [HttpGet("/health")]
    public IActionResult Get() => Ok(new
    {
        status = "ok",
        service = "SmartUniversity.SchedulePlanning.Api",
        time = DateTimeOffset.UtcNow
    });
}
