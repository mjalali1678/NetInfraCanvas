/* NetInfraCanvas migration 009: let topology items link to a detail topology. */
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF COL_LENGTH(N'dbo.TopologyNodes', N'LinkedTopologyId') IS NULL
BEGIN
    ALTER TABLE dbo.TopologyNodes ADD LinkedTopologyId uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys
    WHERE parent_object_id = OBJECT_ID(N'dbo.TopologyNodes')
      AND name = N'FK_TopologyNodes_LinkedTopology'
)
BEGIN
    EXEC sys.sp_executesql N'
        ALTER TABLE dbo.TopologyNodes
        ADD CONSTRAINT FK_TopologyNodes_LinkedTopology
        FOREIGN KEY (LinkedTopologyId) REFERENCES dbo.Topologies(Id);';
END;

COMMIT TRANSACTION;
