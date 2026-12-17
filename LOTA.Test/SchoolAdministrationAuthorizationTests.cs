using System.Security.Claims;
using LOTA.Model;
using LOTA.Utility;
using LOTAWeb.Controllers.Api;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Moq;

namespace LOTA.Test;

public sealed class SchoolAdministrationAuthorizationTests
{
    [Fact]
    public async Task SchoolAccessRequiresActiveSuperAdminRoleEvenWhenCookieClaimsAdmin()
    {
        var store = new Mock<IUserStore<ApplicationUser>>();
        var users = new Mock<UserManager<ApplicationUser>>(store.Object, null!, null!, null!, null!, null!, null!, null!, null!);
        var user = new ApplicationUser { Id = "user", FirstName = "Test", LastName = "User", IsActive = true };
        users.Setup(u => u.GetUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        users.Setup(u => u.IsInRoleAsync(user, Roles.Role_SuperAdmin)).ReturnsAsync(false);
        var http = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, Roles.Role_Admin) }, "test")) };
        var context = new AuthorizationFilterContext(new ActionContext(http, new RouteData(), new ActionDescriptor()), new List<IFilterMetadata>());
        var filter = new RequireSuperAdminFilter(users.Object);
        await filter.OnAuthorizationAsync(context);
        Assert.IsType<ForbidResult>(context.Result);

        users.Setup(u => u.IsInRoleAsync(user, Roles.Role_SuperAdmin)).ReturnsAsync(true);
        context.Result = null;
        await filter.OnAuthorizationAsync(context);
        Assert.Null(context.Result);

        user.MustChangePassword = true;
        context.Result = null;
        await filter.OnAuthorizationAsync(context);
        Assert.IsType<ForbidResult>(context.Result);

        user.IsActive = false;
        context.Result = null;
        await filter.OnAuthorizationAsync(context);
        Assert.IsType<UnauthorizedResult>(context.Result);
    }

}
