using LOTA.DataAccess.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace LOTA.DataAccess.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261217120000_ConsolidateSuperAdmin")]
public sealed class ConsolidateSuperAdmin : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        IF NOT EXISTS (SELECT 1 FROM [AspNetRoles] WHERE [NormalizedName] = N'SUPERADMIN')
            INSERT INTO [AspNetRoles] ([Id], [Name], [NormalizedName], [ConcurrencyStamp])
            VALUES (CONVERT(nvarchar(36), NEWID()), N'SuperAdmin', N'SUPERADMIN', CONVERT(nvarchar(36), NEWID()));

        DECLARE @roleId nvarchar(450) = (SELECT [Id] FROM [AspNetRoles] WHERE [NormalizedName] = N'SUPERADMIN');
        INSERT INTO [AspNetUserRoles] ([UserId], [RoleId])
        SELECT DISTINCT ur.[UserId], @roleId
        FROM [AspNetUserRoles] ur JOIN [AspNetRoles] r ON r.[Id] = ur.[RoleId]
        WHERE r.[NormalizedName] IN (N'PLATFORMADMIN', N'SCHOOLSUPERADMIN')
          AND NOT EXISTS (SELECT 1 FROM [AspNetUserRoles] existing WHERE existing.[UserId] = ur.[UserId] AND existing.[RoleId] = @roleId);
        DELETE ur FROM [AspNetUserRoles] ur JOIN [AspNetRoles] r ON r.[Id] = ur.[RoleId]
        WHERE r.[NormalizedName] IN (N'PLATFORMADMIN', N'SCHOOLSUPERADMIN');
        IF EXISTS (SELECT 1 FROM [AspNetRoleClaims] WHERE [RoleId] IN (SELECT [Id] FROM [AspNetRoles] WHERE [NormalizedName] IN (N'PLATFORMADMIN', N'SCHOOLSUPERADMIN')))
            THROW 50001, 'Legacy administrator role claims require review before consolidation.', 1;
        DELETE FROM [AspNetRoles] WHERE [NormalizedName] IN (N'PLATFORMADMIN', N'SCHOOLSUPERADMIN');
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Restore a database backup to recover the previous administrator role assignments.");
}
