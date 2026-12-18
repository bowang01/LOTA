using LOTA.DataAccess.Data;
using LOTA.Model;
using LOTA.Utility;
using LOTAWeb.Controllers.Api;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace LOTA.Test;

public sealed class SchoolAdministrationTests
{
    [Fact]
    public async Task CollegeStatusAndAdminRemovalPreserveOtherMembershipsAndRoles()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(connection));
        services.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.EnsureCreatedAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var controller = new SchoolAdministrationController(db, users);
        var access = new CollegeAccessService(db);
        foreach (var code in new[] { "one", "two" })
            Assert.Equal(201, Assert.IsType<ObjectResult>(await controller.CreateCollege(new(code, code), default)).StatusCode);
        Assert.IsType<ConflictObjectResult>(await controller.CreateCollege(new("Duplicate", "ONE"), default));
        var first = (await db.Colleges.SingleAsync(c => c.Code == "ONE")).Id;
        var other = (await db.Colleges.SingleAsync(c => c.Code == "TWO")).Id;
        Assert.IsType<ConflictObjectResult>(await controller.UpdateCollege(first, new("Other", "two"), default));
        Assert.IsType<NotFoundResult>(await controller.UpdateCollege(Guid.NewGuid(), new("Other", "abc"), default));
        Assert.IsType<NoContentResult>(await controller.UpdateCollege(first, new("Science", "sci"), default));
        Assert.Equal("SCI", (await db.Colleges.AsNoTracking().SingleAsync(c => c.Id == first)).Code);
        var request = new CreateCollegeAdministratorRequest("member@example.test", "Test", "Member", $"New!1{Guid.NewGuid():N}");
        Assert.Equal(201, Assert.IsType<ObjectResult>(await controller.CreateCollegeAdministrator(first, request, default)).StatusCode);
        var user = await db.Users.SingleAsync(u => u.Email == request.Email);
        Assert.True(user.MustChangePassword);
        Assert.Empty(await users.GetRolesAsync(user));
        Assert.IsType<NoContentResult>(await controller.AddCollegeAdministrator(other, new(request.Email), default));
        db.CollegeMembershipRoles.Add(new CollegeMembershipRole { CollegeId = first, UserId = user.Id, Role = Roles.Role_Tutor });
        await db.SaveChangesAsync();
        controller.ControllerContext = new ControllerContext { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext() };
        var directory = Assert.IsType<OkObjectResult>(await controller.Administrators(default));
        var entries = System.Text.Json.JsonSerializer.SerializeToElement(directory.Value).EnumerateArray()
            .Where(m => m.GetProperty("UserId").GetString() == user.Id).ToList();
        Assert.Equal(2, entries.Count);
        Assert.All(entries, m => Assert.True(m.GetProperty("MustChangePassword").GetBoolean()));
        var list = Assert.IsType<OkObjectResult>(await controller.Colleges(default));
        var science = System.Text.Json.JsonSerializer.SerializeToElement(list.Value).EnumerateArray().Single(c => c.GetProperty("Id").GetGuid() == first);
        Assert.Equal("Science", science.GetProperty("Name").GetString());
        Assert.Equal(1, science.GetProperty("ActiveAdminCount").GetInt32());
        Assert.IsType<NoContentResult>(await controller.SetCollegeStatus(first, new(false), default));
        Assert.Null(await access.GetAccessAsync(user.Id, first));
        Assert.IsType<NotFoundResult>(await controller.AddCollegeAdministrator(first, new(request.Email), default));
        Assert.IsType<NoContentResult>(await controller.SetCollegeStatus(first, new(true), default));
        Assert.Equal(2, (await access.GetAccessAsync(user.Id, first))!.Roles.Count);
        Assert.IsType<NoContentResult>(await controller.RemoveCollegeAdministrator(first, user.Id, default));
        Assert.Equal(Roles.Role_Tutor, Assert.Single((await access.GetAccessAsync(user.Id, first))!.Roles));
        Assert.Equal(Roles.Role_Admin, Assert.Single((await access.GetAccessAsync(user.Id, other))!.Roles));
        Assert.True(await db.Users.AnyAsync(u => u.Id == user.Id));
    }

    [Fact]
    public async Task LegacySuperAdminAssignmentsDoNotGrantAccessOrCountAsCollegeAdministrators()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var id = Guid.NewGuid();
        db.Colleges.Add(new College { Id = id, Name = "Computing", Code = "COMP" });
        var schoolRole = new IdentityRole(Roles.Role_SuperAdmin) { NormalizedName = "SUPERADMIN" };
        db.Roles.Add(schoolRole);
        foreach (var userId in new[] { "college-admin", "school-admin" })
        {
            db.Users.Add(new ApplicationUser { Id = userId, UserName = userId, FirstName = "Test", LastName = "User", IsActive = true });
            db.CollegeMemberships.Add(new CollegeMembership { CollegeId = id, UserId = userId });
            db.CollegeMembershipRoles.Add(new CollegeMembershipRole { CollegeId = id, UserId = userId, Role = Roles.Role_Admin });
        }
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = "school-admin", RoleId = schoolRole.Id });
        await db.SaveChangesAsync();
        var access = new CollegeAccessService(db);
        Assert.Empty(await access.GetMembershipsAsync("school-admin"));
        Assert.Null(await access.GetAccessAsync("school-admin", id));
        Assert.NotNull(await access.GetAccessAsync("college-admin", id));
        var users = new Mock<UserManager<ApplicationUser>>(Mock.Of<IUserStore<ApplicationUser>>(), null!, null!, null!, null!, null!, null!, null!, null!);
        var controller = new SchoolAdministrationController(db, users.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext() }
        };
        var members = new CollegesController(access, db) { ControllerContext = controller.ControllerContext };
        foreach (var result in new[] { await controller.Administrators(default), await controller.CollegeAdministrators(id, default), await members.Members(id, default) })
        {
            var rows = System.Text.Json.JsonSerializer.SerializeToElement(Assert.IsType<OkObjectResult>(result).Value);
            Assert.Equal("college-admin", Assert.Single(rows.EnumerateArray()).GetProperty("UserId").GetString());
        }
        var list = Assert.IsType<OkObjectResult>(await controller.Colleges(default));
        var college = System.Text.Json.JsonSerializer.SerializeToElement(list.Value).EnumerateArray().Single(c => c.GetProperty("Id").GetGuid() == id);
        Assert.Equal(1, college.GetProperty("ActiveAdminCount").GetInt32());
    }

    [Fact]
    public async Task AssignmentIsCollegeScopedAndRejectsSuperAdminAccounts()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var collegeA = new College { Id = Guid.NewGuid(), Name = "A", Code = "A" };
        var collegeB = new College { Id = Guid.NewGuid(), Name = "B", Code = "B" };
        var member = new ApplicationUser { Id = "member", UserName = "member@example.test", FirstName = "Test", LastName = "User", IsActive = true };
        db.Colleges.AddRange(collegeA, collegeB);
        db.Users.Add(member);
        await db.SaveChangesAsync();

        var store = new Mock<IUserStore<ApplicationUser>>();
        var users = new Mock<UserManager<ApplicationUser>>(store.Object, null!, null!, null!, null!, null!, null!, null!, null!);
        users.Setup(u => u.FindByEmailAsync(member.UserName!)).ReturnsAsync(member);
        users.Setup(u => u.IsInRoleAsync(member, It.IsAny<string>())).ReturnsAsync(false);
        var controller = new SchoolAdministrationController(db, users.Object);
        var request = new AddCollegeAdministratorRequest(member.UserName!);
        Assert.IsType<NoContentResult>(await controller.AddCollegeAdministrator(collegeA.Id, request, default));
        Assert.IsType<NoContentResult>(await controller.AddCollegeAdministrator(collegeA.Id, request, default));
        var roles = await db.CollegeMembershipRoles.ToListAsync();
        Assert.Single(roles);
        Assert.Equal(collegeA.Id, roles[0].CollegeId);
        Assert.Equal(Roles.Role_Admin, roles[0].Role);
        Assert.Empty(await db.CollegeMemberships.Where(m => m.CollegeId == collegeB.Id).ToListAsync());

        users.Setup(u => u.IsInRoleAsync(member, Roles.Role_SuperAdmin)).ReturnsAsync(true);
        Assert.IsType<ConflictObjectResult>(await controller.AddCollegeAdministrator(collegeB.Id, request, default));
        Assert.Empty(await db.CollegeMemberships.Where(m => m.CollegeId == collegeB.Id).ToListAsync());
    }
}
