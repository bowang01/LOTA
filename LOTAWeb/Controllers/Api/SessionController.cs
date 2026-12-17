using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LOTAWeb.Controllers.Api;

/// <summary>Information about the currently authenticated Identity session.</summary>
[ApiController]
[Route("api/session")]
[Authorize]
public sealed class SessionController : ControllerBase
{
    [HttpGet]
    public ActionResult<SessionResponse> Get()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        return Ok(new SessionResponse(userId, User.Identity?.Name));
    }
}

public sealed record SessionResponse(string UserId, string? UserName);
