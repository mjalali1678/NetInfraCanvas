$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$projectFile = Join-Path $repoRoot 'src\NetInfraCanvas.Api\NetInfraCanvas.Api.csproj'
[xml]$project = Get-Content -LiteralPath $projectFile -Raw
$userSecretsId = [string]$project.Project.PropertyGroup.UserSecretsId
if ([string]::IsNullOrWhiteSpace($userSecretsId)) { throw 'UserSecretsId was not found in the API project.' }

$secretsPath = Join-Path $env:APPDATA "Microsoft\UserSecrets\$userSecretsId\secrets.json"
if (-not (Test-Path -LiteralPath $secretsPath)) {
    throw 'Local SQL settings were not found. Run .\scripts\Setup-Local.ps1 first.'
}
$settings = Get-Content -LiteralPath $secretsPath -Raw | ConvertFrom-Json
$connectionString = [string]$settings.'ConnectionStrings:DefaultConnection'
if ([string]::IsNullOrWhiteSpace($connectionString)) {
    throw 'The saved SQL connection is missing. Run .\scripts\Setup-Local.ps1 first.'
}

$builder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder($connectionString)
if ($builder.InitialCatalog -ne 'NetInfraCanvas') {
    throw "The saved connection targets database '$($builder.InitialCatalog)'. This script expects NetInfraCanvas. No changes were made."
}

$connection = New-Object System.Data.SqlClient.SqlConnection($connectionString)
try {
    $connection.Open()
    $check = $connection.CreateCommand()
    $check.CommandText = "SELECT CASE WHEN OBJECT_ID(N'dbo.AssetTypes',N'U') IS NOT NULL AND OBJECT_ID(N'dbo.PropertyDefinitions',N'U') IS NOT NULL AND OBJECT_ID(N'dbo.AssetTypeProperties',N'U') IS NOT NULL THEN 1 ELSE 0 END"
    if ([int]$check.ExecuteScalar() -eq 1) {
        Write-Host 'The asset type tables already exist; migration 003 is already applied.' -ForegroundColor Green
    }
    else {
        $migrationPath = Join-Path $repoRoot 'database\003-dynamic-asset-types-and-properties.sql'
        $migrationSql = Get-Content -LiteralPath $migrationPath -Raw
        Write-Host "Applying migration 003 to SQL Server '$($builder.DataSource)', database '$($builder.InitialCatalog)'..."
        $command = $connection.CreateCommand()
        $command.CommandTimeout = 120
        $command.CommandText = $migrationSql
        [void]$command.ExecuteNonQuery()
    }

    $seedPath = Join-Path $repoRoot 'database\004-seed-asset-properties.sql'
    $seedSql = Get-Content -LiteralPath $seedPath -Raw
    $seedCommand = $connection.CreateCommand()
    $seedCommand.CommandTimeout = 120
    $seedCommand.CommandText = $seedSql
    [void]$seedCommand.ExecuteNonQuery()
    Write-Host 'Asset type tables and starter properties are ready.' -ForegroundColor Green
}
catch {
    Write-Error "Database migration failed: $($_.Exception.Message)"
    throw
}
finally {
    $connection.Dispose()
}
