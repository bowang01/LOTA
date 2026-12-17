using LOTA.DataAccess.Data;
using LOTA.Model;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using System.Security.Claims;
using LOTAWeb.Controllers.Api;

namespace LOTA.Test;

public sealed class CollegeAccessServiceTests
{
    [Fact]
    public async Task RolesAreScopedToEachCollegeAndUnknownMembershipIsDenied()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var disabled = Guid.NewGuid();
        var user = new ApplicationUser { Id = "member", UserName = "member", FirstName = "Test", LastName = "User", IsActive = true };
        db.Users.Add(user);
        db.Colleges.AddRange(
            new College { Id = first, Code = "A", Name = "College A" },
            new College { Id = second, Code = "B", Name = "College B" },
            new College { Id = disabled, Code = "C", Name = "College C", IsActive = false });
        db.CollegeMemberships.AddRange(
            new CollegeMembership { CollegeId = first, UserId = user.Id },
            new CollegeMembership { CollegeId = second, UserId = user.Id },
            new CollegeMembership { CollegeId = disabled, UserId = user.Id });
        db.CollegeMembershipRoles.AddRange(
            new CollegeMembershipRole { CollegeId = first, UserId = user.Id, Role = "Admin" },
            new CollegeMembershipRole { CollegeId = first, UserId = user.Id, Role = "Tutor" },
            new CollegeMembershipRole { CollegeId = second, UserId = user.Id, Role = "Student" });
        await db.SaveChangesAsync();

        var access = new CollegeAccessService(db);
        var memberships = await access.GetMembershipsAsync(user.Id);
        Assert.Equal(2, memberships.Count);
        Assert.Equal(new[] { "Admin", "Tutor" }, memberships.Single(m => m.Id == first).Roles.OrderBy(r => r));
        Assert.Equal(new[] { "Student" }, memberships.Single(m => m.Id == second).Roles);
        Assert.Null(await access.GetAccessAsync(user.Id, disabled));
        Assert.Null(await access.GetAccessAsync(user.Id, Guid.NewGuid()));
        Assert.Null(await access.GetAccessAsync("another-user", first));

        static AuthorizationFilterContext Context(string userId, Guid collegeId)
        {
            var http = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, userId) }, "test")) };
            var route = new RouteData();
            route.Values["collegeId"] = collegeId.ToString();
            return new AuthorizationFilterContext(new ActionContext(http, route, new ActionDescriptor()), new List<IFilterMetadata>());
        }
        var filter = new CollegeAuthorizationFilter(access, new[] { "Admin" });
        var adminContext = Context(user.Id, first);
        await filter.OnAuthorizationAsync(adminContext);
        Assert.Null(adminContext.Result);
        var otherCollegeContext = Context(user.Id, second);
        await filter.OnAuthorizationAsync(otherCollegeContext);
        Assert.IsType<ForbidResult>(otherCollegeContext.Result);
        var tutorFilter = new CollegeAuthorizationFilter(access, new[] { "Tutor" });
        var studentOnlyContext = Context(user.Id, second);
        await tutorFilter.OnAuthorizationAsync(studentOnlyContext);
        Assert.IsType<ForbidResult>(studentOnlyContext.Result);
        var strangerContext = Context("another-user", first);
        await filter.OnAuthorizationAsync(strangerContext);
        Assert.IsType<ForbidResult>(strangerContext.Result);

        var membership = await db.CollegeMemberships.FindAsync(first, user.Id);
        membership!.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Null(await access.GetAccessAsync(user.Id, first));
        var disabledContext = Context(user.Id, first);
        await filter.OnAuthorizationAsync(disabledContext);
        Assert.IsType<ForbidResult>(disabledContext.Result);
    }
}
