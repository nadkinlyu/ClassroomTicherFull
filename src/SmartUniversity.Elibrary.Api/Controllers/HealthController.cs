using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SmartUniversity.Elibrary.Api.Controllers;

[ApiController]
public sealed class HealthController : ControllerBase
{
    [HttpGet("/health")]
    [AllowAnonymous]
    public IActionResult Get() => Ok(new
    {
        status = "Healthy",
        service = "SmartUniversity.Elibrary.Api",
        utc = DateTime.UtcNow
    });
}
