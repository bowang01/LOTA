using System.Security.Claims;
using LOTA.DataAccess.Data;
using Microsoft.EntityFrameworkCore;

namespace LOTAWeb.Middleware;

/// <summary>Prevents legacy global endpoints from exposing data once more colleges exist.</summary>
public sealed class LegacyCollegeGuard(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ApplicationDbContext db, CollegeAccessService access)
    {
        var path = context.Request.Path;
        var role = path.StartsWithSegments("/api/admin") || path.StartsWithSegments("/Admin") ? "Admin"
            : path.StartsWithSegments("/Tutor") ? "Tutor"
            : path.StartsWithSegments("/Student") ? "Student"
            : null;
        var collegeManagement = path.StartsWithSegments("/api/colleges");
        if ((role is null && !collegeManagement) || context.User.Identity?.IsAuthenticated != true)
        {
            await next(context);
            return;
        }

        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var isSuperAdmin = !string.IsNullOrEmpty(userId) && await db.UserRoles
            .Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.NormalizedName })
            .AnyAsync(r => r.UserId == userId && r.NormalizedName == "SUPERADMIN", context.RequestAborted);
        if (isSuperAdmin)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        if (role is null)
        {
            await next(context);
            return;
        }

        // Business records have not yet been partitioned, so no global endpoint is safe with multiple colleges.
        var colleges = await db.Colleges.AsNoTracking().Select(c => c.Id).Take(2).ToListAsync(context.RequestAborted);
        if (colleges.Count != 1)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return;
        }

        var membership = string.IsNullOrEmpty(userId) ? null : await access.GetAccessAsync(userId, colleges[0], context.RequestAborted);
        if (membership is null || !membership.Roles.Contains(role, StringComparer.Ordinal))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        // Legacy write paths do not yet set or validate CollegeId.
        if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method))
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return;
        }

        await next(context);
    }
}
