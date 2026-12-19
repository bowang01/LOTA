using LOTA.DataAccess.Data;
using LOTA.Model;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace LOTAWeb;

public sealed class VisitorMidnightReset(IServiceScopeFactory scopes, ILogger<VisitorMidnightReset> logger)
    : BackgroundService
{
    private static readonly TimeZoneInfo Auckland = TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland");

    public static DateOnly LocalDate(DateTimeOffset now) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, Auckland).DateTime);

    public static DateTime NextMidnightUtc(DateTimeOffset now) =>
        TimeZoneInfo.ConvertTimeToUtc(LocalDate(now).AddDays(1).ToDateTime(TimeOnly.MinValue), Auckland);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var midnight = DateTime.UtcNow;
        while (!stoppingToken.IsCancellationRequested)
        {
            var remaining = midnight - DateTime.UtcNow;
            if (remaining > TimeSpan.Zero)
            {
                await Task.Delay(remaining > TimeSpan.FromMinutes(1) ? TimeSpan.FromMinutes(1) : remaining, stoppingToken);
                continue;
            }

            using var scope = scopes.CreateScope();
            var gate = scope.ServiceProvider.GetRequiredService<VisitorGate>();
            await gate.EnterAsync(stoppingToken);
            try
            {
                scope.ServiceProvider.GetRequiredService<VisitorSession>().Active = true;
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                await VisitorDatabase.PrepareAsync(db, scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>());
                gate.Ready = true;
                midnight = NextMidnightUtc(DateTimeOffset.UtcNow);
            }
            catch (Exception error)
            {
                gate.Ready = false;
                logger.LogError(error, "Unable to prepare visitor data. Retrying in one minute.");
                midnight = DateTime.UtcNow.AddMinutes(1);
            }
            finally { gate.Exit(); }
        }
    }
}

internal static class VisitorDatabase
{
    public const string Catalog = "LOTA_Visitor_Demo";

    public static string ConnectionString(string? primary)
    {
        var connection = new SqlConnectionStringBuilder(primary);
        if (string.IsNullOrWhiteSpace(connection.InitialCatalog)
            || string.Equals(connection.InitialCatalog, Catalog, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The primary database must have its own catalog.");
        connection.InitialCatalog = Catalog;
        return connection.ConnectionString;
    }

    public static async Task PrepareAsync(ApplicationDbContext db, UserManager<ApplicationUser> users)
    {
        var connection = new SqlConnectionStringBuilder(db.Database.GetConnectionString());
        if (connection.InitialCatalog != Catalog)
            throw new InvalidOperationException("Visitor mode requires its dedicated database.");

        var today = VisitorMidnightReset.LocalDate(DateTimeOffset.UtcNow);
        var day = today.Year * 10000 + today.Month * 100 + today.Day;
        connection.InitialCatalog = "master";
        await using var master = new SqlConnection(connection.ConnectionString);
        await master.OpenAsync();
        await using var command = master.CreateCommand();
        command.CommandText = """
            DECLARE @result int;
            EXEC @result = sp_getapplock @Resource = N'LOTA_Visitor_Demo initialization',
                @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 60000;
            IF @result < 0 THROW 50001, 'Could not lock visitor database initialization.', 1;
            """;
        command.CommandTimeout = 90;
        await command.ExecuteNonQueryAsync();
        try
        {
            command.CommandText = """
                IF DB_ID(N'LOTA_Visitor_Demo') IS NULL SELECT -1;
                ELSE IF OBJECT_ID(N'LOTA_Visitor_Demo.dbo.VisitorSeedComplete', N'U') IS NULL
                    THROW 50001, 'The existing database has no visitor ownership marker.', 1;
                ELSE EXEC(N'SELECT COALESCE(MAX(Id), -2) FROM [LOTA_Visitor_Demo].[dbo].[VisitorSeedComplete]');
                """;
            var storedDay = (int)(await command.ExecuteScalarAsync())!;
            if (storedDay == -2 || storedDay > 0 && storedDay < day)
            {
                await using var visitorConnection = new SqlConnection(db.Database.GetConnectionString());
                SqlConnection.ClearPool(visitorConnection);
                command.CommandText = """
                    ALTER DATABASE [LOTA_Visitor_Demo] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [LOTA_Visitor_Demo];
                    """;
                await command.ExecuteNonQueryAsync();
                storedDay = -1;
            }
            if (storedDay == -1)
            {
                await db.GetService<IRelationalDatabaseCreator>().CreateAsync();
                await db.Database.ExecuteSqlRawAsync("""
                    CREATE TABLE [VisitorSeedComplete] ([Id] int NOT NULL PRIMARY KEY);
                    INSERT INTO [VisitorSeedComplete] ([Id]) VALUES (0);
                    """);
                storedDay = 0;
            }

            await db.Database.MigrateAsync();
            if (storedDay == 0)
            {
                await using var transaction = await db.Database.BeginTransactionAsync();
                await VisitorDataSeeder.SeedAsync(db, users);
                await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [VisitorSeedComplete] SET [Id] = {day} WHERE [Id] = 0");
                await transaction.CommitAsync();
            }
        }
        finally
        {
            command.CommandText = "EXEC sp_releaseapplock @Resource = N'LOTA_Visitor_Demo initialization', @LockOwner = 'Session'";
            await command.ExecuteNonQueryAsync();
        }
    }
}
