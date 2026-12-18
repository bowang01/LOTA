using LOTA.DataAccess.Data;
using LOTA.Utility;
using LOTA.Model;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace LOTAWeb.Controllers.Api;

[ApiController]
[Route("api/school")]
[Authorize]
[TypeFilter(typeof(RequireCompletedPasswordChangeFilter))]
[TypeFilter(typeof(UniqueConstraintExceptionFilter))]
[TypeFilter(typeof(RequireSuperAdminFilter))]
public sealed class SchoolAdministrationController(ApplicationDbContext db, UserManager<ApplicationUser> users) : ControllerBase
{
    [HttpGet("colleges")]
    public async Task<IActionResult> Colleges(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var colleges = await db.Colleges.AsNoTracking().OrderBy(c => c.Name)
            .Select(c => new
            {
                c.Id, c.Name, c.Code, c.IsActive,
                ActiveAdminCount = db.BusinessMemberships.Count(m => m.CollegeId == c.Id && m.IsActive && m.User.IsActive
                    && m.Roles.Any(r => r.Role == Roles.Role_Admin))
            })
            .ToListAsync(cancellationToken);
        return Ok(colleges);
    }

    [HttpPost("colleges")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCollege(CreateCollegeRequest request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(code))
            return BadRequest(new { message = "College name and code are required." });
        if (await db.Colleges.AnyAsync(c => c.Code == code, cancellationToken))
            return Conflict(new { message = "That college code is already in use." });
        var college = new College { Id = Guid.NewGuid(), Name = name, Code = code, IsActive = true };
        db.Colleges.Add(college);
        await db.SaveChangesAsync(cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new { college.Id, college.Name, college.Code, college.IsActive });
    }

    [HttpPut("colleges/{collegeId:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateCollege(Guid collegeId, CreateCollegeRequest request, CancellationToken cancellationToken)
    {
        var college = await db.Colleges.SingleOrDefaultAsync(c => c.Id == collegeId, cancellationToken);
        if (college == null) return NotFound();
        var code = request.Code.Trim().ToUpperInvariant();
        var name = request.Name.Trim();
        if (name.Length == 0 || code.Length == 0)
            return BadRequest(new { message = "College name and code are required." });
        if (await db.Colleges.AnyAsync(c => c.Id != collegeId && c.Code == code, cancellationToken))
            return Conflict(new { message = "That college code is already in use." });
        college.Name = name;
        college.Code = code;
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPut("colleges/{collegeId:guid}/status")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetCollegeStatus(Guid collegeId, CollegeStatusRequest request, CancellationToken cancellationToken)
    {
        var college = await db.Colleges.SingleOrDefaultAsync(c => c.Id == collegeId, cancellationToken);
        if (college is null) return NotFound();
        college.IsActive = request.IsActive;
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost("colleges/{collegeId:guid}/administrators")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddCollegeAdministrator(Guid collegeId, AddCollegeAdministratorRequest request, CancellationToken cancellationToken)
    {
        if (!await db.Colleges.AnyAsync(c => c.Id == collegeId && c.IsActive, cancellationToken)) return NotFound();
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null || !user.IsActive) return NotFound(new { message = "An active account with that email was not found." });
        if (await users.IsInRoleAsync(user, Roles.Role_SuperAdmin))
            return Conflict(new { message = "Super administrator accounts cannot be assigned as college administrators." });
        var membership = await db.CollegeMemberships.Include(m => m.Roles)
            .SingleOrDefaultAsync(m => m.CollegeId == collegeId && m.UserId == user.Id, cancellationToken);
        if (membership is not null && !membership.IsActive)
            return Conflict(new { message = "The existing college membership is inactive." });
        if (membership is null)
        {
            membership = new CollegeMembership { CollegeId = collegeId, UserId = user.Id, IsActive = true };
            db.CollegeMemberships.Add(membership);
        }
        if (!membership.Roles.Any(r => r.Role == Roles.Role_Admin))
            membership.Roles.Add(new CollegeMembershipRole { CollegeId = collegeId, UserId = user.Id, Role = Roles.Role_Admin });
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpGet("administrators")]
    public Task<IActionResult> Administrators(CancellationToken cancellationToken)
        => ListAdministrators(null, cancellationToken);

    [HttpGet("colleges/{collegeId:guid}/administrators")]
    public async Task<IActionResult> CollegeAdministrators(Guid collegeId, CancellationToken cancellationToken)
    {
        if (!await db.Colleges.AnyAsync(c => c.Id == collegeId, cancellationToken)) return NotFound();
        return await ListAdministrators(collegeId, cancellationToken);
    }

    private async Task<IActionResult> ListAdministrators(Guid? collegeId, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var administrators = await db.BusinessMemberships.AsNoTracking()
            .Where(m => (collegeId == null || m.CollegeId == collegeId) && m.IsActive && m.Roles.Any(r => r.Role == Roles.Role_Admin))
            .Select(m => new { m.CollegeId, m.UserId, m.User.Email, m.User.FirstName, m.User.LastName, m.User.IsActive, m.User.MustChangePassword })
            .OrderBy(m => m.Email).ThenBy(m => m.CollegeId).ToListAsync(cancellationToken);
        return Ok(administrators);
    }

    [HttpDelete("colleges/{collegeId:guid}/administrators/{userId}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveCollegeAdministrator(Guid collegeId, string userId, CancellationToken cancellationToken)
    {
        var role = await db.CollegeMembershipRoles.SingleOrDefaultAsync(r => r.CollegeId == collegeId && r.UserId == userId && r.Role == Roles.Role_Admin, cancellationToken);
        if (role is null) return NotFound();
        db.CollegeMembershipRoles.Remove(role);
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost("colleges/{collegeId:guid}/administrators/new")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCollegeAdministrator(Guid collegeId, CreateCollegeAdministratorRequest request, CancellationToken cancellationToken)
    {
        if (!await db.Colleges.AnyAsync(c => c.Id == collegeId && c.IsActive, cancellationToken)) return NotFound();
        if (await users.FindByEmailAsync(request.Email) is not null)
            return Conflict(new { message = "An account with this email already exists. Assign the existing account instead." });
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var user = new ApplicationUser
        {
            UserName = request.Email, Email = request.Email, EmailConfirmed = true,
            FirstName = request.FirstName, LastName = request.LastName,
            IsActive = true, MustChangePassword = true
        };
        var created = await users.CreateAsync(user, request.TemporaryPassword);
        if (!created.Succeeded)
            return BadRequest(new { message = string.Join(" ", created.Errors.Select(error => error.Description)) });
        db.CollegeMemberships.Add(new CollegeMembership { CollegeId = collegeId, UserId = user.Id, IsActive = true });
        db.CollegeMembershipRoles.Add(new CollegeMembershipRole { CollegeId = collegeId, UserId = user.Id, Role = Roles.Role_Admin });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new { user.Id, user.Email, user.FirstName, user.LastName });
    }
}

public sealed record CreateCollegeRequest([Required, MaxLength(100)] string Name, [Required, MaxLength(50), RegularExpression("^[A-Za-z0-9_-]+$")] string Code);
public sealed record CollegeStatusRequest([property: System.Text.Json.Serialization.JsonRequired] bool IsActive);
public sealed record AddCollegeAdministratorRequest([Required, EmailAddress, MaxLength(256)] string Email);
public sealed record CreateCollegeAdministratorRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MaxLength(50)] string FirstName,
    [Required, MaxLength(50)] string LastName,
    [Required] string TemporaryPassword);

public sealed class RequireSuperAdminFilter(UserManager<ApplicationUser> users) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var user = await users.GetUserAsync(context.HttpContext.User);
        if (user is null || !user.IsActive)
            context.Result = new UnauthorizedResult();
        else if (user.MustChangePassword || !await users.IsInRoleAsync(user, Roles.Role_SuperAdmin))
            context.Result = new ForbidResult();
    }
}
