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

    $topologyCheck = $connection.CreateCommand()
    $topologyCheck.CommandText = "SELECT CASE WHEN OBJECT_ID(N'dbo.Topologies',N'U') IS NOT NULL AND COL_LENGTH(N'dbo.InfrastructureNodes',N'IconKey') IS NOT NULL THEN 1 ELSE 0 END"
    if ([int]$topologyCheck.ExecuteScalar() -eq 1) {
        Write-Host 'Migration 005 is already applied.' -ForegroundColor Green
    }
    else {
        $topologyPath = Join-Path $repoRoot 'database\005-topologies-and-asset-icons.sql'
        $topologySql = Get-Content -LiteralPath $topologyPath -Raw
        Write-Host "Applying migration 005 to SQL Server '$($builder.DataSource)', database '$($builder.InitialCatalog)'..."
        $topologyCommand = $connection.CreateCommand()
        $topologyCommand.CommandTimeout = 120
        $topologyCommand.CommandText = $topologySql
        [void]$topologyCommand.ExecuteNonQuery()
    }

    $handlesCheck = $connection.CreateCommand()
    $handlesCheck.CommandText = "SELECT CASE WHEN COL_LENGTH(N'dbo.CableConnections',N'SourceHandle') IS NOT NULL AND COL_LENGTH(N'dbo.CableConnections',N'TargetHandle') IS NOT NULL THEN 1 ELSE 0 END"
    if ([int]$handlesCheck.ExecuteScalar() -eq 1) {
        Write-Host 'Migration 006 is already applied.' -ForegroundColor Green
    }
    else {
        $handlesPath = Join-Path $repoRoot 'database\006-connection-handle-anchors.sql'
        $handlesSql = Get-Content -LiteralPath $handlesPath -Raw
        Write-Host "Applying migration 006 to SQL Server '$($builder.DataSource)', database '$($builder.InitialCatalog)'..."
        $handlesCommand = $connection.CreateCommand()
        $handlesCommand.CommandTimeout = 120
        $handlesCommand.CommandText = $handlesSql
        [void]$handlesCommand.ExecuteNonQuery()
    }

    $layerCheck = $connection.CreateCommand()
    $layerCheck.CommandText = "SELECT CASE WHEN COL_LENGTH(N'dbo.TopologyNodes',N'ZIndex') IS NOT NULL THEN 1 ELSE 0 END"
    if ([int]$layerCheck.ExecuteScalar() -eq 1) {
        Write-Host 'Migration 007 is already applied.' -ForegroundColor Green
    }
    else {
        $layerPath = Join-Path $repoRoot 'database\007-topology-node-layer-order.sql'
        $layerSql = Get-Content -LiteralPath $layerPath -Raw
        Write-Host "Applying migration 007 to SQL Server '$($builder.DataSource)', database '$($builder.InitialCatalog)'..."
        $layerCommand = $connection.CreateCommand()
        $layerCommand.CommandTimeout = 120
        $layerCommand.CommandText = $layerSql
        [void]$layerCommand.ExecuteNonQuery()
    }

    $styleCheck = $connection.CreateCommand()
    $styleCheck.CommandText = "SELECT CASE WHEN COL_LENGTH(N'dbo.TopologyNodes',N'NodeStyleJson') IS NOT NULL AND EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.TopologyNodes') AND name=N'CK_TopologyNodes_NodeStyleJson_IsJson') AND EXISTS (SELECT 1 FROM sys.default_constraints dc JOIN sys.columns c ON c.object_id=dc.parent_object_id AND c.column_id=dc.parent_column_id WHERE dc.parent_object_id=OBJECT_ID(N'dbo.TopologyNodes') AND c.name=N'NodeStyleJson') THEN 1 ELSE 0 END"
    if ([int]$styleCheck.ExecuteScalar() -eq 1) {
        Write-Host 'Migration 008 is already applied.' -ForegroundColor Green
    }
    else {
        $stylePath = Join-Path $repoRoot 'database\008-topology-shape-colors.sql'
        $styleSql = Get-Content -LiteralPath $stylePath -Raw
        Write-Host "Applying migration 008 to SQL Server '$($builder.DataSource)', database '$($builder.InitialCatalog)'..."
        $styleCommand = $connection.CreateCommand()
        $styleCommand.CommandTimeout = 120
        $styleCommand.CommandText = $styleSql
        [void]$styleCommand.ExecuteNonQuery()
    }

    $referenceCheck = $connection.CreateCommand()
    $referenceCheck.CommandText = "SELECT CASE WHEN COL_LENGTH(N'dbo.TopologyNodes',N'LinkedTopologyId') IS NOT NULL AND EXISTS (SELECT 1 FROM sys.foreign_keys WHERE parent_object_id=OBJECT_ID(N'dbo.TopologyNodes') AND name=N'FK_TopologyNodes_LinkedTopology') THEN 1 ELSE 0 END"
    if ([int]$referenceCheck.ExecuteScalar() -eq 1) {
        Write-Host 'Migration 009 is already applied.' -ForegroundColor Green
    }
    else {
        $referencePath = Join-Path $repoRoot 'database\009-topology-node-references.sql'
        $referenceSql = Get-Content -LiteralPath $referencePath -Raw
        Write-Host "Applying migration 009 to SQL Server '$($builder.DataSource)', database '$($builder.InitialCatalog)'..."
        $referenceCommand = $connection.CreateCommand()
        $referenceCommand.CommandTimeout = 120
        $referenceCommand.CommandText = $referenceSql
        [void]$referenceCommand.ExecuteNonQuery()
    }

    $passwordTypeCheck = $connection.CreateCommand()
    $passwordTypeCheck.CommandText = "SELECT CASE WHEN EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.PropertyDefinitions') AND name=N'CK_PropertyDefinitions_Type' AND definition LIKE N'%Password%') THEN 1 ELSE 0 END"
    if ([int]$passwordTypeCheck.ExecuteScalar() -eq 1) {
        Write-Host 'Migration 010 is already applied.' -ForegroundColor Green
    }
    else {
        $passwordTypePath = Join-Path $repoRoot 'database\010-password-asset-properties.sql'
        $passwordTypeSql = Get-Content -LiteralPath $passwordTypePath -Raw
        Write-Host "Applying migration 010 to SQL Server '$($builder.DataSource)', database '$($builder.InitialCatalog)'..."
        $passwordTypeCommand = $connection.CreateCommand()
        $passwordTypeCommand.CommandTimeout = 120
        $passwordTypeCommand.CommandText = $passwordTypeSql
        [void]$passwordTypeCommand.ExecuteNonQuery()
    }

    $networkSchemaCheck = $connection.CreateCommand()
    $networkSchemaCheck.CommandText = "SELECT CASE WHEN COL_LENGTH(N'dbo.DevicePorts',N'Description') IS NOT NULL AND OBJECT_ID(N'dbo.DeviceVlans',N'U') IS NOT NULL AND OBJECT_ID(N'dbo.DevicePortVlans',N'U') IS NOT NULL AND EXISTS(SELECT 1 FROM sys.foreign_keys WHERE name=N'FK_DevicePortVlans_Port' AND parent_object_id=OBJECT_ID(N'dbo.DevicePortVlans')) AND EXISTS(SELECT 1 FROM sys.foreign_keys WHERE name=N'FK_DevicePortVlans_Vlan' AND parent_object_id=OBJECT_ID(N'dbo.DevicePortVlans')) AND EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'UX_DevicePortVlans_OneUntagged' AND object_id=OBJECT_ID(N'dbo.DevicePortVlans')) THEN 1 ELSE 0 END"
    if ([int]$networkSchemaCheck.ExecuteScalar() -eq 1) {
        Write-Host 'Migration 011 is already applied.' -ForegroundColor Green
    }
    else {
        $networkSchemaPath = Join-Path $repoRoot 'database\011-network-ports-and-vlans.sql'
        $networkSchemaSql = Get-Content -LiteralPath $networkSchemaPath -Raw
        Write-Host "Applying migration 011 to SQL Server '$($builder.DataSource)', database '$($builder.InitialCatalog)'..."
        $networkSchemaCommand = $connection.CreateCommand()
        $networkSchemaCommand.CommandTimeout = 120
        $networkSchemaCommand.CommandText = $networkSchemaSql
        [void]$networkSchemaCommand.ExecuteNonQuery()
    }

    Write-Host 'Asset types, topology tools, encrypted properties, device ports, and VLANs are ready.' -ForegroundColor Green
}
catch {
    Write-Error "Database migration failed: $($_.Exception.Message)"
    throw
}
finally {
    $connection.Dispose()
}
