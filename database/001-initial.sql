SET XACT_ABORT ON;
BEGIN TRANSACTION;

CREATE TABLE dbo.Organizations (
 Id uniqueidentifier NOT NULL CONSTRAINT PK_Organizations PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
 ParentId uniqueidentifier NULL,
 Name nvarchar(200) NOT NULL,
 BackgroundMapUrl nvarchar(2048) NULL,
 CreatedAtUtc datetime2(3) NOT NULL CONSTRAINT DF_Organizations_Created DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_Organizations_Parent FOREIGN KEY (ParentId) REFERENCES dbo.Organizations(Id),
 CONSTRAINT CK_Organizations_NoSelfParent CHECK (ParentId IS NULL OR ParentId <> Id)
);
CREATE INDEX IX_Organizations_ParentId ON dbo.Organizations(ParentId);

CREATE TABLE dbo.Branches (
 Id uniqueidentifier NOT NULL CONSTRAINT PK_Branches PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
 OrganizationId uniqueidentifier NOT NULL,
 ParentId uniqueidentifier NULL,
 Name nvarchar(200) NOT NULL,
 BackgroundMapUrl nvarchar(2048) NULL,
 CreatedAtUtc datetime2(3) NOT NULL CONSTRAINT DF_Branches_Created DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_Branches_Organization FOREIGN KEY (OrganizationId) REFERENCES dbo.Organizations(Id),
 CONSTRAINT FK_Branches_Parent FOREIGN KEY (ParentId) REFERENCES dbo.Branches(Id),
 CONSTRAINT CK_Branches_NoSelfParent CHECK (ParentId IS NULL OR ParentId <> Id)
);
CREATE INDEX IX_Branches_OrganizationId ON dbo.Branches(OrganizationId);
CREATE INDEX IX_Branches_ParentId ON dbo.Branches(ParentId);

CREATE TABLE dbo.Users (
 Id uniqueidentifier NOT NULL CONSTRAINT PK_Users PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
 Username nvarchar(100) NOT NULL,
 PasswordHash nvarchar(512) NOT NULL,
 Salt nvarchar(256) NOT NULL,
 Role varchar(16) NOT NULL,
 CanViewPasswords bit NOT NULL CONSTRAINT DF_Users_CanViewPasswords DEFAULT 0,
 CreatedAtUtc datetime2(3) NOT NULL CONSTRAINT DF_Users_Created DEFAULT SYSUTCDATETIME(),
 IsActive bit NOT NULL CONSTRAINT DF_Users_Active DEFAULT 1,
 CONSTRAINT UQ_Users_Username UNIQUE (Username),
 CONSTRAINT CK_Users_Role CHECK (Role IN ('Admin','Viewer'))
);
CREATE TABLE dbo.RefreshTokens (
 Id uniqueidentifier NOT NULL CONSTRAINT PK_RefreshTokens PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
 UserId uniqueidentifier NOT NULL,
 TokenHash varbinary(32) NOT NULL,
 ExpiresAtUtc datetime2(3) NOT NULL,
 RevokedAtUtc datetime2(3) NULL,
 CreatedAtUtc datetime2(3) NOT NULL CONSTRAINT DF_RefreshTokens_Created DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_RefreshTokens_User FOREIGN KEY (UserId) REFERENCES dbo.Users(Id) ON DELETE CASCADE,
 CONSTRAINT UQ_RefreshTokens_TokenHash UNIQUE(TokenHash)
);
CREATE INDEX IX_RefreshTokens_User_Expiry ON dbo.RefreshTokens(UserId, ExpiresAtUtc);

CREATE TABLE dbo.InfrastructureNodes (
 Id uniqueidentifier NOT NULL CONSTRAINT PK_InfrastructureNodes PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
 ParentId uniqueidentifier NULL,
 BranchId uniqueidentifier NOT NULL,
 NodeType varchar(32) NOT NULL,
 NameFa nvarchar(200) NOT NULL,
 NameEn nvarchar(200) NULL,
 Model nvarchar(200) NULL,
 Manufacturer nvarchar(200) NULL,
 IpAddress varchar(45) NULL,
 PosX decimal(12,3) NOT NULL DEFAULT 0,
 PosY decimal(12,3) NOT NULL DEFAULT 0,
 Width decimal(12,3) NOT NULL DEFAULT 160,
 Height decimal(12,3) NOT NULL DEFAULT 80,
 LayerTag nvarchar(64) NULL,
 CustomPropertiesJson nvarchar(max) NOT NULL DEFAULT N'{}',
 CreatedAtUtc datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 UpdatedAtUtc datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_Nodes_Parent FOREIGN KEY (ParentId) REFERENCES dbo.InfrastructureNodes(Id),
 CONSTRAINT FK_Nodes_Branch FOREIGN KEY (BranchId) REFERENCES dbo.Branches(Id),
 CONSTRAINT CK_Nodes_Type CHECK (NodeType IN ('Room','Rack','CoreSwitch','AccessSwitch','Router','Firewall','PhysicalServer','NVR','Camera','Shape','Other')),
 CONSTRAINT CK_Nodes_Json CHECK (ISJSON(CustomPropertiesJson)=1),
 CONSTRAINT CK_Nodes_Size CHECK (Width > 0 AND Height > 0)
);
CREATE INDEX IX_Nodes_Branch_Type ON dbo.InfrastructureNodes(BranchId, NodeType);
CREATE INDEX IX_Nodes_Parent ON dbo.InfrastructureNodes(ParentId);
CREATE INDEX IX_Nodes_Layer ON dbo.InfrastructureNodes(BranchId, LayerTag);
ALTER TABLE dbo.InfrastructureNodes ADD AssetSerial AS TRY_CONVERT(nvarchar(100), JSON_VALUE(CustomPropertiesJson,'$.serialNumber')) PERSISTED;
-- SQL Server does not allow a computed column in a filtered-index predicate.
CREATE INDEX IX_Nodes_AssetSerial ON dbo.InfrastructureNodes(AssetSerial);

CREATE TABLE dbo.DynamicCustomLists (
 Id uniqueidentifier NOT NULL CONSTRAINT PK_DynamicCustomLists PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
 Title nvarchar(200) NOT NULL,
 Description nvarchar(1000) NULL,
 ColumnsDefinitionJson nvarchar(max) NOT NULL,
 CreatedAtUtc datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CONSTRAINT CK_Lists_ColumnsJson CHECK (ISJSON(ColumnsDefinitionJson)=1)
);
CREATE TABLE dbo.DynamicListRows (
 Id uniqueidentifier NOT NULL CONSTRAINT PK_DynamicListRows PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
 ListId uniqueidentifier NOT NULL,
 ParentNodeId uniqueidentifier NULL,
 RowDataJson nvarchar(max) NOT NULL,
 SortOrder int NOT NULL DEFAULT 0,
 UpdatedAtUtc datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_ListRows_List FOREIGN KEY (ListId) REFERENCES dbo.DynamicCustomLists(Id) ON DELETE CASCADE,
 CONSTRAINT FK_ListRows_Node FOREIGN KEY (ParentNodeId) REFERENCES dbo.InfrastructureNodes(Id),
 CONSTRAINT CK_ListRows_Json CHECK (ISJSON(RowDataJson)=1)
);
CREATE INDEX IX_ListRows_List_Sort ON dbo.DynamicListRows(ListId, SortOrder);
CREATE INDEX IX_ListRows_ParentNode ON dbo.DynamicListRows(ParentNodeId) WHERE ParentNodeId IS NOT NULL;

CREATE TABLE dbo.Racks (
 RackId uniqueidentifier NOT NULL CONSTRAINT PK_Racks PRIMARY KEY,
 TotalUnits smallint NOT NULL,
 RackType varchar(20) NOT NULL,
 CONSTRAINT FK_Racks_Node FOREIGN KEY (RackId) REFERENCES dbo.InfrastructureNodes(Id) ON DELETE CASCADE,
 CONSTRAINT CK_Racks_Units CHECK (TotalUnits BETWEEN 12 AND 48),
 CONSTRAINT CK_Racks_Type CHECK (RackType IN ('FloorStanding','WallMount'))
);
CREATE TABLE dbo.RackAllocations (
 DeviceId uniqueidentifier NOT NULL CONSTRAINT PK_RackAllocations PRIMARY KEY,
 RackId uniqueidentifier NOT NULL,
 StartUnit smallint NOT NULL,
 UnitSpan smallint NOT NULL,
 Face varchar(8) NOT NULL,
 CONSTRAINT FK_RackAllocations_Device FOREIGN KEY (DeviceId) REFERENCES dbo.InfrastructureNodes(Id) ON DELETE CASCADE,
 CONSTRAINT FK_RackAllocations_Rack FOREIGN KEY (RackId) REFERENCES dbo.Racks(RackId),
 CONSTRAINT CK_RackAllocations_Units CHECK (StartUnit > 0 AND UnitSpan BETWEEN 1 AND 48),
 CONSTRAINT CK_RackAllocations_Face CHECK (Face IN ('Front','Rear'))
);
CREATE INDEX IX_RackAllocations_Rack_Unit ON dbo.RackAllocations(RackId, Face, StartUnit);

CREATE TABLE dbo.DevicePorts (
 Id uniqueidentifier NOT NULL CONSTRAINT PK_DevicePorts PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
 DeviceId uniqueidentifier NOT NULL,
 PortNumber smallint NOT NULL,
 PortName nvarchar(80) NULL,
 PortType varchar(20) NOT NULL,
 IsActive bit NOT NULL DEFAULT 1,
 CONSTRAINT FK_DevicePorts_Device FOREIGN KEY(DeviceId) REFERENCES dbo.InfrastructureNodes(Id) ON DELETE CASCADE,
 CONSTRAINT UQ_DevicePorts_Device_Number UNIQUE(DeviceId,PortNumber),
 CONSTRAINT CK_DevicePorts_Type CHECK(PortType IN ('RJ45','SFP','SFP+','FiberOptic','Other'))
);
CREATE TABLE dbo.CableConnections (
 Id uniqueidentifier NOT NULL CONSTRAINT PK_CableConnections PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
 SourcePortId uniqueidentifier NOT NULL,
 TargetPortId uniqueidentifier NOT NULL,
 CableType varchar(32) NOT NULL,
 Status varchar(16) NOT NULL DEFAULT 'Active',
 LineColor varchar(16) NULL,
 RoutingWaypointsJson nvarchar(max) NOT NULL DEFAULT N'[]',
 CONSTRAINT FK_Cables_Source FOREIGN KEY(SourcePortId) REFERENCES dbo.DevicePorts(Id),
 CONSTRAINT FK_Cables_Target FOREIGN KEY(TargetPortId) REFERENCES dbo.DevicePorts(Id),
 CONSTRAINT CK_Cables_Distinct CHECK(SourcePortId <> TargetPortId),
 CONSTRAINT CK_Cables_Type CHECK(CableType IN ('Cat5e','Cat6','Cat6A','SingleModeFiber','MultiModeFiber','WirelessRadio','Other')),
 CONSTRAINT CK_Cables_Status CHECK(Status IN ('Active','Inactive')),
 CONSTRAINT CK_Cables_Waypoints CHECK(ISJSON(RoutingWaypointsJson)=1)
);
CREATE INDEX IX_Cables_Source ON dbo.CableConnections(SourcePortId);
CREATE INDEX IX_Cables_Target ON dbo.CableConnections(TargetPortId);

CREATE TABLE dbo.VirtualMachines (
 Id uniqueidentifier NOT NULL CONSTRAINT PK_VirtualMachines PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
 HostServerId uniqueidentifier NOT NULL,
 VmName nvarchar(200) NOT NULL,
 CpuCores smallint NOT NULL,
 RamMb int NOT NULL,
 OperatingSystem nvarchar(200) NULL,
 Status varchar(20) NOT NULL,
 CredentialsJson nvarchar(max) NULL,
 CreatedAtUtc datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
 CONSTRAINT FK_VMs_Host FOREIGN KEY(HostServerId) REFERENCES dbo.InfrastructureNodes(Id) ON DELETE CASCADE,
 CONSTRAINT CK_VMs_Resources CHECK(CpuCores > 0 AND RamMb > 0),
 CONSTRAINT CK_VMs_Status CHECK(Status IN ('Running','Stopped','Paused','Unknown')),
 CONSTRAINT CK_VMs_Credentials CHECK(CredentialsJson IS NULL OR ISJSON(CredentialsJson)=1)
);
CREATE INDEX IX_VMs_Host ON dbo.VirtualMachines(HostServerId);

-- Non-sensitive starter topology for first-run UI exploration; no account or credential is seeded.
DECLARE @Org uniqueidentifier='11111111-1111-4111-8111-111111111111';
DECLARE @Branch uniqueidentifier='22222222-2222-4222-8222-222222222222';
DECLARE @Room uniqueidentifier='33333333-3333-4333-8333-333333333333';
DECLARE @Rack uniqueidentifier='44444444-4444-4444-8444-444444444444';
DECLARE @Switch uniqueidentifier='55555555-5555-4555-8555-555555555555';
IF NOT EXISTS(SELECT 1 FROM dbo.Organizations WHERE Id=@Org)
 INSERT dbo.Organizations(Id,Name) VALUES(@Org,N'Northstar Systems');
IF NOT EXISTS(SELECT 1 FROM dbo.Branches WHERE Id=@Branch)
 INSERT dbo.Branches(Id,OrganizationId,Name,BackgroundMapUrl) VALUES(@Branch,@Org,N'Data Center',NULL);
IF NOT EXISTS(SELECT 1 FROM dbo.InfrastructureNodes WHERE Id=@Room)
 INSERT dbo.InfrastructureNodes(Id,BranchId,NodeType,NameFa,NameEn,PosX,PosY,Width,Height,CustomPropertiesJson)
 VALUES(@Room,@Branch,'Room',N'اتاق سرور',N'Server Room',120,90,900,620,N'{"floor":"1"}');
IF NOT EXISTS(SELECT 1 FROM dbo.InfrastructureNodes WHERE Id=@Rack)
 INSERT dbo.InfrastructureNodes(Id,ParentId,BranchId,NodeType,NameFa,NameEn,Model,PosX,PosY,Width,Height,CustomPropertiesJson)
 VALUES(@Rack,@Room,@Branch,'Rack',N'رک A01',N'Rack A01',N'42U Floor Standing',100,110,210,760,N'{}');
IF NOT EXISTS(SELECT 1 FROM dbo.Racks WHERE RackId=@Rack)
 INSERT dbo.Racks(RackId,TotalUnits,RackType) VALUES(@Rack,42,'FloorStanding');
IF NOT EXISTS(SELECT 1 FROM dbo.InfrastructureNodes WHERE Id=@Switch)
 INSERT dbo.InfrastructureNodes(Id,ParentId,BranchId,NodeType,NameFa,NameEn,Model,Manufacturer,IpAddress,PosX,PosY,Width,Height,LayerTag,CustomPropertiesJson)
 VALUES(@Switch,@Rack,@Branch,'CoreSwitch',N'سوئیچ مرکزی',N'Core Switch · DC-01',N'Catalyst 9500',N'Cisco','10.0.0.1',0,0,180,80,N'Core',N'{"serialNumber":"DEMO-CORE-001"}');
IF NOT EXISTS(SELECT 1 FROM dbo.RackAllocations WHERE DeviceId=@Switch)
 INSERT dbo.RackAllocations(DeviceId,RackId,StartUnit,UnitSpan,Face) VALUES(@Switch,@Rack,40,2,'Front');
IF NOT EXISTS(SELECT 1 FROM dbo.DynamicCustomLists WHERE Id='66666666-6666-4666-8666-666666666666')
 INSERT dbo.DynamicCustomLists(Id,Title,Description,ColumnsDefinitionJson) VALUES('66666666-6666-4666-8666-666666666666',N'NVR Connected Cameras',N'Sample camera inventory list',N'[{"key":"channel","headerNameEn":"Channel","headerNameFa":"کانال","dataType":"Number"},{"key":"camera","headerNameEn":"Camera","headerNameFa":"دوربین","dataType":"Text"},{"key":"ip","headerNameEn":"IP Address","headerNameFa":"نشانی IP","dataType":"IP"},{"key":"status","headerNameEn":"Status","headerNameFa":"وضعیت","dataType":"Text"}]');

COMMIT TRANSACTION;
