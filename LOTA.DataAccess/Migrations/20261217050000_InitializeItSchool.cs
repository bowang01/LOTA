using LOTA.DataAccess.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LOTA.DataAccess.Migrations;

/// <summary>Associates existing users and their known Identity roles with the specified college.</summary>
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261217050000_InitializeItSchool")]
public sealed class InitializeItSchool : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM [Colleges] WHERE [Code] = N'IT' AND [Name] <> N'it school')
                THROW 50001, 'College code IT is already used by a different college.', 1;

            IF NOT EXISTS (SELECT 1 FROM [Colleges] WHERE [Code] = N'IT')
                INSERT INTO [Colleges] ([Id], [Name], [Code], [IsActive])
                VALUES (NEWID(), N'it school', N'IT', 1);

            DECLARE @collegeId uniqueidentifier = (SELECT [Id] FROM [Colleges] WHERE [Code] = N'IT');

            INSERT INTO [CollegeMemberships] ([CollegeId], [UserId], [IsActive])
            SELECT @collegeId, u.[Id], 1
            FROM [AspNetUsers] AS u
            WHERE NOT EXISTS (
                SELECT 1 FROM [CollegeMemberships] AS m
                WHERE m.[CollegeId] = @collegeId AND m.[UserId] = u.[Id]);

            INSERT INTO [CollegeMembershipRoles] ([CollegeId], [UserId], [Role])
            SELECT @collegeId, ur.[UserId], CASE r.[NormalizedName]
                WHEN N'ADMIN' THEN N'Admin'
                WHEN N'TUTOR' THEN N'Tutor'
                WHEN N'STUDENT' THEN N'Student'
                END
            FROM [AspNetUserRoles] AS ur
            INNER JOIN [AspNetRoles] AS r ON r.[Id] = ur.[RoleId]
            WHERE r.[NormalizedName] IN (N'ADMIN', N'TUTOR', N'STUDENT')
              AND NOT EXISTS (
                  SELECT 1 FROM [CollegeMembershipRoles] AS mr
                  WHERE mr.[CollegeId] = @collegeId AND mr.[UserId] = ur.[UserId]
                    AND mr.[Role] = CASE r.[NormalizedName]
                        WHEN N'ADMIN' THEN N'Admin'
                        WHEN N'TUTOR' THEN N'Tutor'
                        WHEN N'STUDENT' THEN N'Student'
                    END);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Restore a database backup to undo the IT school data migration.");
}
