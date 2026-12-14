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
    $migrationCheck = $connection.CreateCommand()
    $migrationCheck.CommandText = "SELECT CASE WHEN OBJECT_ID(N'dbo.TopologyNodes',N'U') IS NOT NULL AND OBJECT_ID(N'dbo.DeviceVlans',N'U') IS NOT NULL AND OBJECT_ID(N'dbo.DynamicListRows',N'U') IS NOT NULL THEN 1 ELSE 0 END"
    if ([int]$migrationCheck.ExecuteScalar() -ne 1) {
        throw 'Database migrations 001-011 are required. Run .\scripts\Update-Database.ps1 first.'
    }

    $demoPath = Join-Path $repoRoot 'database\demo-network-topology.sql'
    $command = $connection.CreateCommand()
    $command.CommandTimeout = 120
    $command.CommandText = Get-Content -LiteralPath $demoPath -Raw
    [void]$command.ExecuteNonQuery()
    Write-Host 'Demo Network Lab is ready. Existing rows were not updated or deleted.' -ForegroundColor Green
    Write-Host 'Open Topology management in the app, then open Demo Network Lab.'
}
catch {
    Write-Error "Demo data installation failed: $($_.Exception.Message)"
    throw
}
finally {
    $connection.Dispose()
}
