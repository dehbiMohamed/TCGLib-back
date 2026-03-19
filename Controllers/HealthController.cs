using Microsoft.AspNetCore.Mvc;

namespace TCGLib.Back.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class HealthController : ControllerBase
{
    [HttpGet]
    public ActionResult<object> Get()
    {
        return Ok(new
        {
            status = "ok",
            service = "TCGLib.Back",
            utcTime = DateTime.UtcNow,
        });
    }
}
