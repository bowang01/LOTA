# One-time local bootstrap for the ADMIN_EMAIL configured in .env.
$ErrorActionPreference = 'Stop'
$values = @{}
Get-Content (Join-Path $PSScriptRoot '.env') | Where-Object { $_ -match '^(ADMIN_EMAIL|MSSQL_SA_PASSWORD)=' } | ForEach-Object {
    $parts = $_ -split '=', 2
    $values[$parts[0]] = $parts[1]
}
if (-not $values.ADMIN_EMAIL -or -not $values.MSSQL_SA_PASSWORD) { throw 'ADMIN_EMAIL and MSSQL_SA_PASSWORD are required in .env.' }
$escapedEmail = $values.ADMIN_EMAIL.Replace("'", "''")
$sql = @"
SET XACT_ABORT ON;
SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
BEGIN TRANSACTION;
DECLARE @userId nvarchar(450) = (SELECT [Id] FROM [AspNetUsers] WHERE [NormalizedEmail] = UPPER(N'$escapedEmail') AND [IsActive] = 1);
DECLARE @roleId nvarchar(450) = (SELECT [Id] FROM [AspNetRoles] WHERE [NormalizedName] = N'SUPERADMIN');
IF @userId IS NULL OR @roleId IS NULL THROW 50001, 'Active configured administrator or super administrator role not found.', 1;
IF EXISTS (SELECT 1 FROM [CollegeMemberships] WHERE [UserId] = @userId)
    OR EXISTS (SELECT 1 FROM [AspNetUserRoles] ur JOIN [AspNetRoles] r ON r.[Id] = ur.[RoleId]
        WHERE ur.[UserId] = @userId AND r.[NormalizedName] IN (N'ADMIN', N'TUTOR', N'STUDENT'))
    THROW 50003, 'Use a separate school account without legacy business roles or college memberships.', 1;
IF EXISTS (SELECT 1 FROM [AspNetUserRoles] WHERE [RoleId] = @roleId AND [UserId] <> @userId)
    THROW 50002, 'Another super administrator already exists; bootstrap stopped.', 1;
IF NOT EXISTS (SELECT 1 FROM [AspNetUserRoles] WHERE [UserId] = @userId AND [RoleId] = @roleId)
    INSERT INTO [AspNetUserRoles] ([UserId], [RoleId]) VALUES (@userId, @roleId);
COMMIT;
"@
docker exec lota-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $values.MSSQL_SA_PASSWORD -C -d LOTA_db -b -Q $sql
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Output 'Configured local super administrator.'
