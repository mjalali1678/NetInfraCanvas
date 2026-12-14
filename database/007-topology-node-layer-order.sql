/* NetInfraCanvas migration 007: persist diagram node stacking order. */
SET XACT_ABORT ON;
BEGIN TRANSACTION;

ALTER TABLE dbo.TopologyNodes ADD ZIndex int NOT NULL
    CONSTRAINT DF_TopologyNodes_ZIndex DEFAULT 0;

/* Execute separately so SQL Server compiles the update after the new column exists. */
EXEC sys.sp_executesql N'
    UPDATE tn
    SET ZIndex = CASE WHEN n.NodeType = ''Shape'' THEN 0 ELSE 10 END
    FROM dbo.TopologyNodes tn
    JOIN dbo.InfrastructureNodes n ON n.Id = tn.NodeId;';

COMMIT TRANSACTION;
