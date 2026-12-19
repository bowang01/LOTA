using LOTA.DataAccess.Data;
using LOTA.Model;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LOTA.Test;

public sealed class VisitorDataSeederTests
{
    [Fact]
    public async Task SeedCreatesThreeRealAccountsWithSeparateCollegeRolesAndLinkedData()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
        services.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        await db.Database.EnsureCreatedAsync();
        var id = Guid.NewGuid();
        db.Colleges.Add(new College { Id = id, Code = "IT", Name = "it school" });
        var migratedTerms = await db.Trimester.ToListAsync();
        foreach (var migratedTerm in migratedTerms) migratedTerm.CollegeId = id;
        await db.SaveChangesAsync();

        await VisitorDataSeeder.SeedAsync(db, users);

        foreach (var role in new[] { "Admin", "Tutor", "Student" })
        {
            var user = await users.FindByEmailAsync($"{role.ToLowerInvariant()}@visitor.lota.test");
            Assert.NotNull(user);
            Assert.True(await users.CheckPasswordAsync(user, VisitorDataSeeder.Password));
            Assert.True(await db.CollegeMembershipRoles.AnyAsync(r => r.CollegeId == id && r.UserId == user.Id && r.Role == role));
        }
        Assert.Equal("Demo College", (await db.Colleges.SingleAsync(c => c.Id == id)).Name);
        Assert.Equal(12, await db.Course.CountAsync(c => c.CollegeId == id && c.Id.StartsWith("DEMO")));
        var student = await users.FindByEmailAsync("student@visitor.lota.test");
        Assert.Equal(6, await db.StudentCourse.CountAsync(c => c.CollegeId == id && c.StudentId == student!.Id));
        var tutor = await users.FindByEmailAsync("tutor@visitor.lota.test");
        Assert.Equal(6, await db.TrimesterCourse.CountAsync(c => c.CollegeId == id && c.TutorId == tutor!.Id));
        Assert.Contains(await db.StudentAssessmentScore.Where(s => s.StudentId == student!.Id).ToListAsync(), s => s.Status == "NotAttended");
        Assert.True(await db.StudentLOScore.AnyAsync(s => s.StudentAssessmentScore.StudentId == student!.Id && s.IsRetake && s.IsActive));
        var outcomeCounts = await db.LearningOutcome.Where(lo => lo.CollegeId == id && lo.CourseId.StartsWith("DEMO"))
            .GroupBy(lo => lo.CourseId).Select(group => group.Count()).ToListAsync();
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, outcomeCounts.Distinct().Order());
        var activeTerms = await db.Trimester.Where(t => t.CollegeId == id && t.IsActive && t.Id.StartsWith("demo-term")).ToListAsync();
        Assert.Equal(3, activeTerms.Count);
        Assert.All(activeTerms, term => Assert.Equal(2026, term.AcademicYear));
        foreach (var term in activeTerms)
            Assert.True(await db.TrimesterCourse.AnyAsync(o => o.TrimesterId == term.Id && o.IsActive == true));
        var repeatedFailures = await db.StudentLOScore.Include(s => s.AssessmentLearningOutcome)
            .Where(s => s.StudentAssessmentScore.StudentId == student!.Id && s.AssessmentLearningOutcome.LOId == "DEMO105-lo1" && s.IsActive)
            .ToListAsync();
        Assert.Equal(2, repeatedFailures.Count(s => s.Score * 2 < s.AssessmentLearningOutcome.Score));
        Assert.Single(repeatedFailures.Where(s => s.Score * 2 >= s.AssessmentLearningOutcome.Score));
        await Assert.ThrowsAsync<InvalidOperationException>(() => VisitorDataSeeder.SeedAsync(db, users));
    }
}
