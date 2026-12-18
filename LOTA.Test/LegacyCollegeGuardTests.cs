using System.Security.Claims;
using LOTA.DataAccess.Data;
using LOTA.Model;
using LOTAWeb.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace LOTA.Test;

public sealed class LegacyCollegeGuardTests
{
    [Fact]
    public async Task LegacyDataRequiresMatchingMembershipAndIsUnavailableWithMultipleColleges()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var id = Guid.NewGuid();
        db.Users.Add(new ApplicationUser { Id = "member", UserName = "member", FirstName = "Test", LastName = "Member" });
        db.Colleges.Add(new College { Id = id, Code = "IT", Name = "IT" });
        db.CollegeMemberships.Add(new CollegeMembership { CollegeId = id, UserId = "member" });
        db.CollegeMembershipRoles.Add(new CollegeMembershipRole { CollegeId = id, UserId = "member", Role = "Admin" });
        await db.SaveChangesAsync();
        var access = new CollegeAccessService(db);
        var calls = 0;
        var guard = new LegacyCollegeGuard(_ => { calls++; return Task.CompletedTask; });

        static HttpContext Context(string userId, string path)
        {
            var context = new DefaultHttpContext();
            context.Request.Path = path;
            context.Request.Method = "GET";
            context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, userId) }, "test"));
            return context;
        }
        var admin = Context("member", "/api/admin/courses");
        await guard.InvokeAsync(admin, db, access);
        Assert.Equal(1, calls);
        var wrongRole = Context("member", "/Tutor/Home");
        await guard.InvokeAsync(wrongRole, db, access);
        Assert.Equal(StatusCodes.Status403Forbidden, wrongRole.Response.StatusCode);
        var stranger = Context("other", "/Admin/Home");
        await guard.InvokeAsync(stranger, db, access);
        Assert.Equal(StatusCodes.Status403Forbidden, stranger.Response.StatusCode);
        var legacyWrite = Context("member", "/Admin/Course/Create");
        legacyWrite.Request.Method = "POST";
        await guard.InvokeAsync(legacyWrite, db, access);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, legacyWrite.Response.StatusCode);

        var member = await db.Users.SingleAsync(u => u.Id == "member");
        member.MustChangePassword = true;
        await db.SaveChangesAsync();
        var forced = Context("member", "/Admin/Home");
        await guard.InvokeAsync(forced, db, access);
        Assert.Equal(StatusCodes.Status403Forbidden, forced.Response.StatusCode);
        member.MustChangePassword = false;
        db.Colleges.Add(new College { Id = Guid.NewGuid(), Code = "BUS", Name = "Business" });
        await db.SaveChangesAsync();
        var multiple = Context("member", "/Admin/Home");
        await guard.InvokeAsync(multiple, db, access);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, multiple.Response.StatusCode);
        Assert.Equal(1, calls);

        var schoolRole = new Microsoft.AspNetCore.Identity.IdentityRole("SuperAdmin") { NormalizedName = "SUPERADMIN" };
        db.Roles.Add(schoolRole);
        db.UserRoles.Add(new Microsoft.AspNetCore.Identity.IdentityUserRole<string> { UserId = member.Id, RoleId = schoolRole.Id });
        await db.SaveChangesAsync();
        foreach (var path in new[] { "/api/colleges", $"/api/colleges/{id}/workspace/courses", "/Admin/Home" })
        {
            var school = Context(member.Id, path);
            await guard.InvokeAsync(school, db, access);
            Assert.Equal(StatusCodes.Status403Forbidden, school.Response.StatusCode);
        }
        Assert.Equal(1, calls);
    }
}
