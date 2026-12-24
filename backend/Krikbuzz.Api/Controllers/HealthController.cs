using System.Globalization;
using Microsoft.AspNetCore.Mvc;

namespace Krikbuzz.Api.Controllers;

[ApiController]
[Route("api/health")]
public sealed class HealthController : ControllerBase
{
    [HttpGet]
    public IActionResult Get()
    {
        Response.Headers["X-Server-Time-Ms"] =
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
        return Ok(new { status = "ok" });
    }
}
