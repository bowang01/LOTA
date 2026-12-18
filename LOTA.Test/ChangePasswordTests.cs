using System.Security.Claims;
using LOTA.DataAccess.Data;
using LOTA.Model;
using LOTAWeb.Controllers.Api;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace LOTA.Test;

public sealed class ChangePasswordTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PasswordAndFirstLoginFlagChangeTogether(bool required)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(connection));
        services.AddIdentityCore<ApplicationUser>().AddEntityFrameworkStores<ApplicationDbContext>();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.EnsureCreatedAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { UserName = "test", FirstName = "Test", LastName = "User", IsActive = true, MustChangePassword = required };
        var current = $"Original!9{Guid.NewGuid():N}";
        var next = $"Updated!2{Guid.NewGuid():N}";
        Assert.True((await users.CreateAsync(user, current)).Succeeded);
        var signIn = new Mock<SignInManager<ApplicationUser>>(users, new HttpContextAccessor(),
            Mock.Of<IUserClaimsPrincipalFactory<ApplicationUser>>(), null!, null!, null!, null!);
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.Id)], "test"));
        var auth = new AuthController(signIn.Object, users, Mock.Of<IAntiforgery>())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = principal } }
        };

        Assert.IsType<BadRequestObjectResult>(await auth.ChangePassword(new(current, current)));
        Assert.IsType<BadRequestObjectResult>(await auth.ChangePassword(new("wrong", next)));
        Assert.IsType<BadRequestObjectResult>(await auth.ChangePassword(new(current, "weakpassword")));
        Assert.Equal(required, (await db.Users.AsNoTracking().SingleAsync(u => u.Id == user.Id)).MustChangePassword);
        Assert.Equal(required, user.MustChangePassword);
        Assert.True(await users.CheckPasswordAsync(user, current));
        signIn.Verify(s => s.RefreshSignInAsync(It.IsAny<ApplicationUser>()), Times.Never());
        signIn.Verify(s => s.SignOutAsync(), Times.Never());

        Assert.IsType<NoContentResult>(await auth.ChangePassword(new(current, next)));
        var saved = await db.Users.AsNoTracking().SingleAsync(u => u.Id == user.Id);
        Assert.False(saved.MustChangePassword);
        Assert.True(await users.CheckPasswordAsync(saved, next));
        Assert.False(await users.CheckPasswordAsync(saved, current));
        signIn.Verify(s => s.RefreshSignInAsync(user), required ? Times.Once() : Times.Never());
        signIn.Verify(s => s.SignOutAsync(), required ? Times.Never() : Times.Once());
    }
}
