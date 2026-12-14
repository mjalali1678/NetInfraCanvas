/* NetInfraCanvas migration 011: normalize per-device VLANs and port memberships. */
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF COL_LENGTH(N'dbo.DevicePorts', N'Description') IS NULL
    ALTER TABLE dbo.DevicePorts ADD Description nvarchar(500) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.key_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.DevicePorts') AND name=N'UQ_DevicePorts_Id_Device')
    ALTER TABLE dbo.DevicePorts ADD CONSTRAINT UQ_DevicePorts_Id_Device UNIQUE(Id,DeviceId);

IF OBJECT_ID(N'dbo.DeviceVlans', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DeviceVlans (
        Id uniqueidentifier NOT NULL CONSTRAINT PK_DeviceVlans PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
        DeviceId uniqueidentifier NOT NULL,
        VlanNumber smallint NOT NULL,
        Name nvarchar(100) NOT NULL,
        Description nvarchar(500) NULL,
        CreatedAtUtc datetime2(3) NOT NULL CONSTRAINT DF_DeviceVlans_Created DEFAULT SYSUTCDATETIME(),
        UpdatedAtUtc datetime2(3) NOT NULL CONSTRAINT DF_DeviceVlans_Updated DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_DeviceVlans_Device FOREIGN KEY(DeviceId) REFERENCES dbo.InfrastructureNodes(Id) ON DELETE CASCADE,
        CONSTRAINT UQ_DeviceVlans_Id_Device UNIQUE(Id,DeviceId),
        CONSTRAINT UQ_DeviceVlans_Device_Number UNIQUE(DeviceId,VlanNumber),
        CONSTRAINT CK_DeviceVlans_Number CHECK(VlanNumber BETWEEN 1 AND 4094),
        CONSTRAINT CK_DeviceVlans_Name CHECK(LEN(LTRIM(RTRIM(Name))) BETWEEN 1 AND 100)
    );
    CREATE INDEX IX_DeviceVlans_Device ON dbo.DeviceVlans(DeviceId,VlanNumber);
END;

IF OBJECT_ID(N'dbo.DevicePortVlans', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DevicePortVlans (
        DevicePortId uniqueidentifier NOT NULL,
        DeviceId uniqueidentifier NOT NULL,
        VlanId uniqueidentifier NOT NULL,
        VlanMode varchar(10) NOT NULL CONSTRAINT DF_DevicePortVlans_Mode DEFAULT 'Untagged',
        CONSTRAINT PK_DevicePortVlans PRIMARY KEY(DevicePortId,VlanId),
        CONSTRAINT FK_DevicePortVlans_Port FOREIGN KEY(DevicePortId,DeviceId) REFERENCES dbo.DevicePorts(Id,DeviceId) ON DELETE CASCADE,
        CONSTRAINT FK_DevicePortVlans_Vlan FOREIGN KEY(VlanId,DeviceId) REFERENCES dbo.DeviceVlans(Id,DeviceId),
        CONSTRAINT CK_DevicePortVlans_Mode CHECK(VlanMode IN ('Untagged','Tagged'))
    );
    CREATE UNIQUE INDEX UX_DevicePortVlans_OneUntagged ON dbo.DevicePortVlans(DevicePortId) WHERE VlanMode='Untagged';
    CREATE INDEX IX_DevicePortVlans_Vlan ON dbo.DevicePortVlans(VlanId,DevicePortId);
END;

COMMIT TRANSACTION;
