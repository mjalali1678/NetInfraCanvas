/* NetInfraCanvas migration 010: allow encrypted password asset properties. */
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.PropertyDefinitions')
      AND name = N'CK_PropertyDefinitions_Type'
      AND definition NOT LIKE N'%Password%'
)
BEGIN
    EXEC sys.sp_executesql N'ALTER TABLE dbo.PropertyDefinitions DROP CONSTRAINT CK_PropertyDefinitions_Type;';
END;

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.PropertyDefinitions')
      AND name = N'CK_PropertyDefinitions_Type'
      AND definition LIKE N'%Password%'
)
BEGIN
    EXEC sys.sp_executesql N'
        ALTER TABLE dbo.PropertyDefinitions
        ADD CONSTRAINT CK_PropertyDefinitions_Type
        CHECK (DataType IN (''Text'',''Number'',''Boolean'',''Date'',''IP'',''Url'',''Password''));';
END;

COMMIT TRANSACTION;
