$ErrorActionPreference = 'Stop'
$env:ASPNETCORE_ENVIRONMENT = 'Development'
if ([string]::IsNullOrWhiteSpace($env:ASPNETCORE_URLS)) { $env:ASPNETCORE_URLS = 'http://localhost:5000' }
Push-Location (Join-Path $PSScriptRoot '..')
$project = Join-Path $PSScriptRoot '..\src\NetInfraCanvas.Api\NetInfraCanvas.Api.csproj'
try { dotnet run --project $project } finally { Pop-Location }
