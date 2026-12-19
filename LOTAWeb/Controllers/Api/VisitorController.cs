using LOTA.DataAccess.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LOTAWeb.Controllers.Api;

[ApiController]
[Route("api/visitor")]
public sealed class VisitorController(IConfiguration configuration) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Get()
    {
        Response.Headers.CacheControl = "no-store";
        if (!configuration.GetValue<bool>("Visitor:Enabled")) return NotFound();
        return Ok(new { password = VisitorDataSeeder.Password, accounts = new[] {
            new { role = "College Admin", email = "admin@visitor.lota.test" },
            new { role = "Tutor", email = "tutor@visitor.lota.test" },
            new { role = "Student", email = "student@visitor.lota.test" }
        } });
    }
}
