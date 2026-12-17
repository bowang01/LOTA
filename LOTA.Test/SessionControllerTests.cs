using System.Security.Claims;
using LOTAWeb.Controllers.Api;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LOTA.Test;

public class SessionControllerTests
{
    [Fact]
    public void Get_ReturnsTheAuthenticatedUsersIdentity()
    {
        var controller = ControllerWithClaims(
            new Claim(ClaimTypes.NameIdentifier, "user-1"),
            new Claim(ClaimTypes.Name, "alex@example.test"));

        var response = Assert.IsType<OkObjectResult>(controller.Get().Result);
        var session = Assert.IsType<SessionResponse>(response.Value);
        Assert.Equal("user-1", session.UserId);
        Assert.Equal("alex@example.test", session.UserName);
    }

    [Fact]
    public void Get_RejectsAnIdentityWithoutUserId()
    {
        var controller = ControllerWithClaims(new Claim(ClaimTypes.Name, "alex"));
        Assert.IsType<UnauthorizedResult>(controller.Get().Result);
    }

    private static SessionController ControllerWithClaims(params Claim[] claims) => new()
    {
        ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"))
            }
        }
    };
}
