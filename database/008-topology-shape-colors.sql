/* NetInfraCanvas migration 008: persist per-diagram shape appearance. */
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF COL_LENGTH(N'dbo.TopologyNodes', N'NodeStyleJson') IS NULL
BEGIN
    ALTER TABLE dbo.TopologyNodes ADD NodeStyleJson nvarchar(max) NOT NULL
        CONSTRAINT DF_TopologyNodes_NodeStyleJson DEFAULT N'{}';
END;

IF NOT EXISTS (
    SELECT 1
    FROM sys.default_constraints dc
    JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
    WHERE dc.parent_object_id = OBJECT_ID(N'dbo.TopologyNodes')
      AND c.name = N'NodeStyleJson'
)
BEGIN
    EXEC sys.sp_executesql N'
        ALTER TABLE dbo.TopologyNodes
        ADD CONSTRAINT DF_TopologyNodes_NodeStyleJson
        DEFAULT N''{}'' FOR NodeStyleJson;';
END;

/* A dynamic batch is required because the column may have been added above. */
IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.TopologyNodes')
      AND name = N'CK_TopologyNodes_NodeStyleJson_IsJson'
)
BEGIN
    EXEC sys.sp_executesql N'
        ALTER TABLE dbo.TopologyNodes
        ADD CONSTRAINT CK_TopologyNodes_NodeStyleJson_IsJson
        CHECK (ISJSON(NodeStyleJson) = 1);';
END;

COMMIT TRANSACTION;
