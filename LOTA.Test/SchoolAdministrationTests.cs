using LOTA.DataAccess.Data;
using LOTA.Model;
using LOTA.Utility;
using LOTAWeb.Controllers.Api;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace LOTA.Test;

public sealed class SchoolAdministrationTests
{
    [Fact]
    public async Task AssignmentIsCollegeScopedAndRejectsPlatformAccounts()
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
