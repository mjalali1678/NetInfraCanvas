/* NetInfraCanvas migration 006: persist the selected side of each diagram connection. */
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF COL_LENGTH(N'dbo.CableConnections',N'SourceHandle') IS NULL
    ALTER TABLE dbo.CableConnections ADD SourceHandle nvarchar(32) NULL;
IF COL_LENGTH(N'dbo.CableConnections',N'TargetHandle') IS NULL
    ALTER TABLE dbo.CableConnections ADD TargetHandle nvarchar(32) NULL;
COMMIT TRANSACTION;
