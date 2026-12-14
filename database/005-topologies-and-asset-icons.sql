/* NetInfraCanvas migration 005: saved, user-defined topologies and asset icons.
   Run once after migrations 001-004. Existing cables are assigned to a default topology. */
SET XACT_ABORT ON;
BEGIN TRANSACTION;

ALTER TABLE dbo.InfrastructureNodes ADD IconKey varchar(40) NOT NULL
    CONSTRAINT DF_Nodes_IconKey DEFAULT 'server';

CREATE TABLE dbo.Topologies (
    Id uniqueidentifier NOT NULL CONSTRAINT PK_Topologies PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    BranchId uniqueidentifier NOT NULL,
    Name nvarchar(160) NOT NULL,
    Description nvarchar(1000) NULL,
    BackgroundImageUrl nvarchar(2048) NULL,
    IsOverview bit NOT NULL CONSTRAINT DF_Topologies_IsOverview DEFAULT 0,
    CreatedAtUtc datetime2(3) NOT NULL CONSTRAINT DF_Topologies_Created DEFAULT SYSUTCDATETIME(),
    UpdatedAtUtc datetime2(3) NOT NULL CONSTRAINT DF_Topologies_Updated DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_Topologies_Branch FOREIGN KEY(BranchId) REFERENCES dbo.Branches(Id) ON DELETE CASCADE,
    CONSTRAINT CK_Topologies_Name CHECK(LEN(LTRIM(RTRIM(Name))) BETWEEN 1 AND 160)
);
CREATE INDEX IX_Topologies_Branch_Name ON dbo.Topologies(BranchId,Name);
CREATE UNIQUE INDEX UX_Topologies_Overview ON dbo.Topologies(BranchId) WHERE IsOverview=1;

CREATE TABLE dbo.TopologyNodes (
    TopologyId uniqueidentifier NOT NULL,
    NodeId uniqueidentifier NOT NULL,
    PosX decimal(12,3) NOT NULL,
    PosY decimal(12,3) NOT NULL,
    Width decimal(12,3) NOT NULL,
    Height decimal(12,3) NOT NULL,
    CONSTRAINT PK_TopologyNodes PRIMARY KEY(TopologyId,NodeId),
    CONSTRAINT FK_TopologyNodes_Topology FOREIGN KEY(TopologyId) REFERENCES dbo.Topologies(Id) ON DELETE CASCADE,
    CONSTRAINT FK_TopologyNodes_Node FOREIGN KEY(NodeId) REFERENCES dbo.InfrastructureNodes(Id) ON DELETE CASCADE
);
CREATE INDEX IX_TopologyNodes_Node ON dbo.TopologyNodes(NodeId);

ALTER TABLE dbo.CableConnections ADD TopologyId uniqueidentifier NULL,
    StartLabel nvarchar(200) NULL,
    MiddleLabel nvarchar(200) NULL,
    EndLabel nvarchar(200) NULL;
ALTER TABLE dbo.CableConnections ADD FlowDirection varchar(8) NOT NULL CONSTRAINT DF_Cables_FlowDirection DEFAULT 'Forward';
EXEC(N'ALTER TABLE dbo.CableConnections ADD CONSTRAINT CK_Cables_FlowDirection CHECK(FlowDirection IN (''Forward'',''Reverse''))');

DECLARE @branch uniqueidentifier='22222222-2222-4222-8222-222222222222';
DECLARE @topology uniqueidentifier=NEWID();
INSERT dbo.Topologies(Id,BranchId,Name,Description,IsOverview)
VALUES(@topology,@branch,N'Default topology',N'Existing network connections',1);

INSERT dbo.TopologyNodes(TopologyId,NodeId,PosX,PosY,Width,Height)
SELECT @topology,Id,PosX,PosY,Width,Height FROM dbo.InfrastructureNodes WHERE BranchId=@branch;

EXEC sys.sp_executesql N'UPDATE dbo.CableConnections SET TopologyId=@topology WHERE TopologyId IS NULL', N'@topology uniqueidentifier', @topology=@topology;
EXEC(N'ALTER TABLE dbo.CableConnections ALTER COLUMN TopologyId uniqueidentifier NOT NULL');
ALTER TABLE dbo.CableConnections ADD CONSTRAINT FK_Cables_Topology FOREIGN KEY(TopologyId) REFERENCES dbo.Topologies(Id) ON DELETE CASCADE;
CREATE INDEX IX_Cables_Topology ON dbo.CableConnections(TopologyId);
COMMIT TRANSACTION;
