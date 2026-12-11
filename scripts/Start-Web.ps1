$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($env:VITE_API_URL)) { $env:VITE_API_URL = 'http://localhost:5000' }
Push-Location (Join-Path $PSScriptRoot '..\web')
try { npm run dev } finally { Pop-Location }
