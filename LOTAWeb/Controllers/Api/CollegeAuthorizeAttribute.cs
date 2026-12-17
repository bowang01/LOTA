using System.Security.Claims;
using LOTA.DataAccess.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace LOTAWeb.Controllers.Api;

/// <summary>Checks active membership and a college-scoped role for a route's collegeId.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class CollegeAuthorizeAttribute : TypeFilterAttribute
{
    public CollegeAuthorizeAttribute(params string[] roles) : base(typeof(CollegeAuthorizationFilter))
    {
        Arguments = new object[] { roles };
    }
}

public sealed class CollegeAuthorizationFilter(CollegeAccessService access, string[] roles) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var userId = context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (context.HttpContext.User.Identity?.IsAuthenticated != true || string.IsNullOrWhiteSpace(userId))
        {
            context.Result = new UnauthorizedResult();
            return;
        }

        if (!Guid.TryParse(context.RouteData.Values["collegeId"]?.ToString(), out var collegeId))
        {
            context.Result = new BadRequestResult();
            return;
        }

        var membership = await access.GetAccessAsync(userId, collegeId, context.HttpContext.RequestAborted);
        if (membership is null || (roles.Length > 0 && !membership.Roles.Any(role => roles.Contains(role, StringComparer.Ordinal))))
            context.Result = new ForbidResult();
    }
}
