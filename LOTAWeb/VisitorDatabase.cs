using System.Data;
using System.Security.Cryptography;
using System.Text;
using LOTA.DataAccess.Data;
using LOTA.Model;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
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
                var db = (VisitorDbContext)scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                await VisitorDatabase.PrepareAsync(db, scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(), stoppingToken);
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
    public static async Task PrepareAsync(VisitorDbContext db, UserManager<ApplicationUser> users, CancellationToken cancellationToken)
    {
        var model = db.GetService<IDesignTimeModel>().Model;
        var relationalModel = model.GetRelationalModel();
        if (relationalModel.Tables.Any(table => table.Schema != VisitorDbContext.Schema))
            throw new InvalidOperationException("Every visitor table must belong to the visitor schema.");

        var operations = db.GetService<IMigrationsModelDiffer>().GetDifferences(null, relationalModel);
        var commands = db.GetService<IMigrationsSqlGenerator>().Generate(operations, model);
        var definition = string.Concat(commands.Select(command => command.CommandText));
        var version = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(definition)));

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await using var command = (SqlCommand)db.Database.GetDbConnection().CreateCommand();
        command.Transaction = (SqlTransaction)transaction.GetDbTransaction();
        command.CommandTimeout = 90;
        command.CommandText = """
            DECLARE @result int;
            EXEC @result = sp_getapplock @Resource = N'LOTA visitor schema initialization',
                @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 60000;
            IF @result < 0 THROW 50001, 'Could not lock visitor schema initialization.', 1;

            IF SCHEMA_ID(N'lota_visitor') IS NULL
                SELECT CAST(1 AS bit);
            ELSE IF OBJECT_ID(N'lota_visitor.SeedState', N'U') IS NULL
                THROW 50001, 'The existing visitor schema has no ownership marker.', 1;
            ELSE
                EXEC sp_executesql N'SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM [lota_visitor].[SeedState] WHERE [SeedDate] >= @today AND [Version] = @version
                ) THEN 0 ELSE 1 END AS bit)', N'@today date, @version varchar(64)', @today, @version;
            """;
        var today = VisitorMidnightReset.LocalDate(DateTimeOffset.UtcNow).ToDateTime(TimeOnly.MinValue);
        command.Parameters.Add("@today", SqlDbType.Date).Value = today;
        command.Parameters.Add("@version", SqlDbType.VarChar, 64).Value = version;
        if ((bool)(await command.ExecuteScalarAsync(cancellationToken))!)
        {
            await db.Database.ExecuteSqlRawAsync("""
                DECLARE @schema int = SCHEMA_ID(N'lota_visitor');
                DECLARE @drop nvarchar(max);
                SELECT @drop = STRING_AGG(CONVERT(nvarchar(max),
                    N'ALTER TABLE [lota_visitor].' + QUOTENAME(t.name) + N' DROP CONSTRAINT ' + QUOTENAME(f.name) + N';'), N' ')
                    FROM sys.foreign_keys AS f JOIN sys.tables AS t ON f.parent_object_id = t.object_id
                    WHERE t.schema_id = @schema;
                IF @drop IS NOT NULL EXEC sp_executesql @drop;

                SELECT @drop = STRING_AGG(CONVERT(nvarchar(max), N'DROP TABLE [lota_visitor].' + QUOTENAME(name) + N';'), N' ')
                    FROM sys.tables WHERE schema_id = @schema;
                IF @drop IS NOT NULL EXEC sp_executesql @drop;
                """, cancellationToken);

            foreach (var migrationCommand in commands)
                await db.Database.ExecuteSqlRawAsync(migrationCommand.CommandText, cancellationToken);

            await VisitorDataSeeder.SeedAsync(db, users);
            command.CommandText = """
                CREATE TABLE [lota_visitor].[SeedState] ([SeedDate] date NOT NULL PRIMARY KEY, [Version] varchar(64) NOT NULL);
                INSERT INTO [lota_visitor].[SeedState] ([SeedDate], [Version]) VALUES (@today, @version);
                """;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }
}
