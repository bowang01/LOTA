using System.Security.Claims;
using LOTA.DataAccess.Data;
using LOTA.Utility;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LOTAWeb.Controllers.Api;

[ApiController]
[Route("api/colleges")]
[Authorize]
[TypeFilter(typeof(RequireCompletedPasswordChangeFilter))]
public sealed class CollegesController(CollegeAccessService access, ApplicationDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        Response.Headers.CacheControl = "no-store";
        return Ok(await access.GetMembershipsAsync(userId, cancellationToken));
    }

    [HttpGet("{collegeId:guid}/access")]
    public async Task<IActionResult> GetAccess(Guid collegeId, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var membership = await access.GetAccessAsync(userId, collegeId, cancellationToken);
        if (membership is null) return Forbid();
        Response.Headers.CacheControl = "no-store";
        return Ok(membership);
    }

    [HttpGet("{collegeId:guid}/members")]
    [CollegeAuthorize(Roles.Role_Admin)]
    public async Task<IActionResult> Members(Guid collegeId, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var members = await db.BusinessMemberships.AsNoTracking()
            .Where(m => m.CollegeId == collegeId)
            .OrderBy(m => m.User.LastName).ThenBy(m => m.User.FirstName)
            .Select(m => new
            {
                m.UserId, m.User.FirstName, m.User.LastName, m.User.Email,
                m.IsActive, userIsActive = m.User.IsActive,
                roles = m.Roles.Select(r => r.Role).ToList()
            }).ToListAsync(cancellationToken);
        return Ok(members);
    }
}
