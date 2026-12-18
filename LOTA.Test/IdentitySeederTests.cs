using LOTA.DataAccess.Data;
using LOTA.Model;
using LOTA.Utility;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LOTA.Test;

public class IdentitySeederTests
{
    [Fact]
    public async Task BootstrapKeepsLegacyAdministratorsAndRequiresExplicitCredentials()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(connection));
        services.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.EnsureCreatedAsync();
        var initialCount = await db.Users.CountAsync();
        IdentitySeeder.SetRolesAndAdmin(provider);
        Assert.Equal(initialCount, await db.Users.CountAsync());

        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var legacy = new ApplicationUser { UserName = "legacy", Email = "legacy@example.test", FirstName = "Legacy", LastName = "Admin" };
        Assert.True((await users.CreateAsync(legacy)).Succeeded);
        Assert.True((await users.AddToRoleAsync(legacy, Roles.Role_Admin)).Succeeded);
        configuration["ADMIN_FORCE_RESET"] = "true";
        configuration["ADMIN_EMAIL"] = legacy.Email;
        configuration["ADMIN_PASSWORD"] = $"Generated!1{Guid.NewGuid():N}";
        IdentitySeeder.SetRolesAndAdmin(provider);
        Assert.True(await db.Users.AnyAsync(u => u.Id == legacy.Id));
        Assert.False(await users.IsInRoleAsync(legacy, Roles.Role_SuperAdmin));

        configuration["ADMIN_EMAIL"] = "school@example.test";
        IdentitySeeder.SetRolesAndAdmin(provider);
        IdentitySeeder.SetRolesAndAdmin(provider);
        var school = await db.Users.SingleAsync(u => u.Email == "school@example.test");
        Assert.True(await users.IsInRoleAsync(school, Roles.Role_SuperAdmin));
        Assert.False(await db.CollegeMemberships.AnyAsync(m => m.UserId == school.Id));
        Assert.True(await db.Users.AnyAsync(u => u.Id == legacy.Id));
    }
}
