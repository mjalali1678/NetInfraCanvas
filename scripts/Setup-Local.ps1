$ErrorActionPreference = 'Stop'

$userSecretsId = 'netinfracanvas-local-development-2026'
$secretsDirectory = Join-Path $env:APPDATA "Microsoft\UserSecrets\$userSecretsId"
$secretsFile = Join-Path $secretsDirectory 'secrets.json'
New-Item -ItemType Directory -Force -Path $secretsDirectory | Out-Null

$secrets = @{}
if (Test-Path -LiteralPath $secretsFile) {
    $existing = Get-Content -LiteralPath $secretsFile -Raw | ConvertFrom-Json
    foreach ($property in $existing.PSObject.Properties) { $secrets[$property.Name] = [string]$property.Value }
}

$server = Read-Host 'SQL Server address [172.16.20.2]'
if ([string]::IsNullOrWhiteSpace($server)) { $server = '172.16.20.2' }
$database = Read-Host 'Database name [NetInfraCanvas]'
if ([string]::IsNullOrWhiteSpace($database)) { $database = 'NetInfraCanvas' }
$sqlUser = Read-Host 'SQL username [sa]'
if ([string]::IsNullOrWhiteSpace($sqlUser)) { $sqlUser = 'sa' }
$securePassword = Read-Host -Prompt 'SQL password (input is hidden)' -AsSecureString
$pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($securePassword)
try {
    $plainPassword = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer)
    $connection = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
    $connection['Data Source'] = $server
    $connection['Initial Catalog'] = $database
    $connection['User ID'] = $sqlUser
    $connection['Password'] = $plainPassword
    $connection['Encrypt'] = $true
    $connection['TrustServerCertificate'] = $true
    $secrets['ConnectionStrings:DefaultConnection'] = $connection.ConnectionString
} finally {
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer)
    Remove-Variable plainPassword -ErrorAction SilentlyContinue
}

if (-not $secrets.ContainsKey('Jwt:Issuer')) { $secrets['Jwt:Issuer'] = 'NetInfraCanvas' }
if (-not $secrets.ContainsKey('Jwt:Audience')) { $secrets['Jwt:Audience'] = 'NetInfraCanvas.Web' }
if (-not $secrets.ContainsKey('Jwt:SigningKey')) {
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    $bytes = New-Object byte[] 32
    $rng.GetBytes($bytes)
    $secrets['Jwt:SigningKey'] = [Convert]::ToBase64String($bytes)
    $rng.Dispose()
}
if (-not $secrets.ContainsKey('Encryption:Key')) {
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    $bytes = New-Object byte[] 32
    $rng.GetBytes($bytes)
    $secrets['Encryption:Key'] = [Convert]::ToBase64String($bytes)
    $rng.Dispose()
}
$secrets['Bootstrap:SetupKey'] = [Guid]::NewGuid().ToString('N')

$secrets | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $secretsFile -Encoding UTF8
try {
    $currentSid = [Security.Principal.WindowsIdentity]::GetCurrent().User
    $acl = New-Object System.Security.AccessControl.FileSecurity
    $acl.SetOwner($currentSid)
    $acl.SetAccessRuleProtection($true, $false)
    $rule = New-Object System.Security.AccessControl.FileSystemAccessRule($currentSid, 'FullControl', 'Allow')
    $acl.AddAccessRule($rule)
    Set-Acl -LiteralPath $secretsFile -AclObject $acl
} catch {
    Write-Warning 'Could not set a private file ACL. The settings file is outside the Git repository; check its Windows permissions.'
}

Write-Host ''
Write-Host 'Local settings saved outside the repository.' -ForegroundColor Green
Write-Host 'You will not need to enter the SQL password when starting the app.'
Write-Host 'If this is the first administrator setup, use this setup key once:'
Write-Host $secrets['Bootstrap:SetupKey'] -ForegroundColor Yellow
Write-Host 'Keep the setup key and this Windows account private. Do not commit the secrets file.'
