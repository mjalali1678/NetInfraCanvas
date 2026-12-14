/* Optional, idempotent demo data for a fresh NetInfraCanvas installation.
   This script only INSERTs missing rows. It never updates or deletes existing data.
   Apply after migrations 001-011. All addresses and credentials are synthetic;
   no user account or password is created. */
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.TopologyNodes', N'U') IS NULL OR OBJECT_ID(N'dbo.DeviceVlans', N'U') IS NULL
    THROW 51000, 'Apply database migrations 001-011 before installing demo data.', 1;

DECLARE @Org uniqueidentifier = '11111111-1111-4111-8111-111111111111';
DECLARE @Branch uniqueidentifier = '22222222-2222-4222-8222-222222222222';
DECLARE @Room uniqueidentifier = '33333333-3333-4333-8333-333333333333';
DECLARE @Rack uniqueidentifier = '44444444-4444-4444-8444-444444444444';
DECLARE @Core uniqueidentifier = '55555555-5555-4555-8555-555555555555';
DECLARE @List uniqueidentifier = '66666666-6666-4666-8666-666666666666';
DECLARE @Access uniqueidentifier = '77777777-7777-4777-8777-777777777777';
DECLARE @Firewall uniqueidentifier = '88888888-8888-4888-8888-888888888888';
DECLARE @Nvr uniqueidentifier = '99999999-9999-4999-8999-999999999999';
DECLARE @Camera1 uniqueidentifier = 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa';
DECLARE @Camera2 uniqueidentifier = 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb';
DECLARE @Topology uniqueidentifier = 'cccccccc-cccc-4ccc-8ccc-cccccccccccc';
DECLARE @CoreVlan10 uniqueidentifier = 'c1000000-0000-4000-8000-000000000010';
DECLARE @CoreVlan20 uniqueidentifier = 'c1000000-0000-4000-8000-000000000020';
DECLARE @AccessVlan10 uniqueidentifier = 'a1000000-0000-4000-8000-000000000010';
DECLARE @AccessVlan20 uniqueidentifier = 'a1000000-0000-4000-8000-000000000020';

IF NOT EXISTS (SELECT 1 FROM dbo.Organizations WHERE Id=@Org)
    INSERT dbo.Organizations(Id,Name) VALUES(@Org,N'Northstar Systems (Demo)');
IF NOT EXISTS (SELECT 1 FROM dbo.Branches WHERE Id=@Branch)
    INSERT dbo.Branches(Id,OrganizationId,Name) VALUES(@Branch,@Org,N'Demo Data Center');
IF NOT EXISTS (SELECT 1 FROM dbo.InfrastructureNodes WHERE Id=@Room)
    INSERT dbo.InfrastructureNodes(Id,BranchId,NodeType,NameFa,NameEn,PosX,PosY,Width,Height,CustomPropertiesJson)
    VALUES(@Room,@Branch,'Room',N'اتاق نمونه',N'Demo Server Room',0,0,500,340,N'{"floor":"Demo"}');
IF NOT EXISTS (SELECT 1 FROM dbo.InfrastructureNodes WHERE Id=@Rack)
    INSERT dbo.InfrastructureNodes(Id,ParentId,BranchId,NodeType,NameFa,NameEn,Model,PosX,PosY,Width,Height,CustomPropertiesJson)
    VALUES(@Rack,@Room,@Branch,'Rack',N'رک نمونه',N'Demo Rack',N'42U Floor Standing',0,0,150,500,N'{}');
IF NOT EXISTS (SELECT 1 FROM dbo.Racks WHERE RackId=@Rack)
    INSERT dbo.Racks(RackId,TotalUnits,RackType) VALUES(@Rack,42,'FloorStanding');
IF NOT EXISTS (SELECT 1 FROM dbo.InfrastructureNodes WHERE Id=@Core)
    INSERT dbo.InfrastructureNodes(Id,ParentId,BranchId,NodeType,NameFa,NameEn,Model,Manufacturer,IpAddress,PosX,PosY,Width,Height,LayerTag,CustomPropertiesJson)
    VALUES(@Core,@Rack,@Branch,'CoreSwitch',N'سوئیچ مرکزی نمونه',N'Demo Core Switch',N'Core Switch (Demo)',N'Generic','192.0.2.10',0,0,190,76,N'Network',N'{"serialNumber":"DEMO-CORE-001","notes":"Synthetic demo record"}');
IF NOT EXISTS (SELECT 1 FROM dbo.InfrastructureNodes WHERE Id=@Firewall)
    INSERT dbo.InfrastructureNodes(Id,ParentId,BranchId,NodeType,NameFa,NameEn,Model,Manufacturer,IpAddress,PosX,PosY,Width,Height,LayerTag,CustomPropertiesJson)
    VALUES(@Firewall,@Rack,@Branch,'Firewall',N'فایروال نمونه',N'Demo Firewall',N'Virtual Appliance (Demo)',N'Generic','192.0.2.11',0,0,180,76,N'Network',N'{"serialNumber":"DEMO-FW-001","notes":"Synthetic demo record"}');
IF NOT EXISTS (SELECT 1 FROM dbo.InfrastructureNodes WHERE Id=@Access)
    INSERT dbo.InfrastructureNodes(Id,ParentId,BranchId,NodeType,NameFa,NameEn,Model,Manufacturer,IpAddress,PosX,PosY,Width,Height,LayerTag,CustomPropertiesJson)
    VALUES(@Access,@Rack,@Branch,'AccessSwitch',N'سوئیچ دسترسی نمونه',N'Demo Access Switch',N'24-Port Switch (Demo)',N'Generic','192.0.2.12',0,0,190,76,N'Network',N'{"serialNumber":"DEMO-ACCESS-001","portCount":24,"notes":"Synthetic demo record"}');
IF NOT EXISTS (SELECT 1 FROM dbo.InfrastructureNodes WHERE Id=@Nvr)
    INSERT dbo.InfrastructureNodes(Id,ParentId,BranchId,NodeType,NameFa,NameEn,Model,Manufacturer,IpAddress,PosX,PosY,Width,Height,LayerTag,CustomPropertiesJson)
    VALUES(@Nvr,@Rack,@Branch,'NVR',N'دستگاه ضبط نمونه',N'Demo NVR',N'Network Video Recorder (Demo)',N'Generic','192.0.2.20',0,0,180,76,N'CCTV',N'{"serialNumber":"DEMO-NVR-001","channelCount":2,"notes":"Synthetic demo record"}');
IF NOT EXISTS (SELECT 1 FROM dbo.InfrastructureNodes WHERE Id=@Camera1)
    INSERT dbo.InfrastructureNodes(Id,ParentId,BranchId,NodeType,NameFa,NameEn,Model,Manufacturer,IpAddress,PosX,PosY,Width,Height,LayerTag,CustomPropertiesJson)
    VALUES(@Camera1,@Nvr,@Branch,'Camera',N'دوربین ورودی',N'Demo Entry Camera',N'IP Camera (Demo)',N'Generic','192.0.2.31',0,0,170,70,N'CCTV',N'{"serialNumber":"DEMO-CAM-001","notes":"Synthetic demo record"}');
IF NOT EXISTS (SELECT 1 FROM dbo.InfrastructureNodes WHERE Id=@Camera2)
    INSERT dbo.InfrastructureNodes(Id,ParentId,BranchId,NodeType,NameFa,NameEn,Model,Manufacturer,IpAddress,PosX,PosY,Width,Height,LayerTag,CustomPropertiesJson)
    VALUES(@Camera2,@Nvr,@Branch,'Camera',N'دوربین پارکینگ',N'Demo Parking Camera',N'IP Camera (Demo)',N'Generic','192.0.2.32',0,0,170,70,N'CCTV',N'{"serialNumber":"DEMO-CAM-002","notes":"Synthetic demo record"}');

IF NOT EXISTS (SELECT 1 FROM dbo.Topologies WHERE Id=@Topology)
    INSERT dbo.Topologies(Id,BranchId,Name,Description,IsOverview)
    VALUES(@Topology,@Branch,N'Demo Network Lab',N'Synthetic example: firewall, core/access switching, NVR and two cameras.',0);

DECLARE @DemoNodes TABLE(NodeId uniqueidentifier PRIMARY KEY, PosX decimal(12,3), PosY decimal(12,3), Width decimal(12,3), Height decimal(12,3), ZIndex int);
INSERT @DemoNodes VALUES
(@Firewall,80,80,180,76,10),(@Core,350,80,190,76,10),(@Access,620,80,190,76,10),
(@Nvr,900,80,180,76,10),(@Camera1,900,250,170,70,10),(@Camera2,900,390,170,70,10);
INSERT dbo.TopologyNodes(TopologyId,NodeId,PosX,PosY,Width,Height,ZIndex,LinkedTopologyId,NodeStyleJson)
SELECT @Topology,n.NodeId,n.PosX,n.PosY,n.Width,n.Height,n.ZIndex,NULL,N'{}'
FROM @DemoNodes n
WHERE NOT EXISTS (SELECT 1 FROM dbo.TopologyNodes existing WHERE existing.TopologyId=@Topology AND existing.NodeId=n.NodeId);

DECLARE @PortSpec TABLE(DeviceId uniqueidentifier, PortName nvarchar(80), PortType varchar(20));
INSERT @PortSpec VALUES
(@Firewall,N'Demo to Core','RJ45'),(@Core,N'Demo from Firewall','RJ45'),(@Core,N'Demo to Access','RJ45'),
(@Access,N'Demo uplink','RJ45'),(@Access,N'Demo to NVR','RJ45'),(@Access,N'Demo to Camera 01','RJ45'),
(@Access,N'Demo to Camera 02','RJ45'),(@Nvr,N'Demo LAN','RJ45'),(@Camera1,N'Demo LAN','RJ45'),(@Camera2,N'Demo LAN','RJ45');

DECLARE @Device uniqueidentifier,@PortName nvarchar(80),@PortType varchar(20),@NextPort smallint;
DECLARE DemoPortCursor CURSOR LOCAL FAST_FORWARD FOR SELECT DeviceId,PortName,PortType FROM @PortSpec ORDER BY DeviceId,PortName;
OPEN DemoPortCursor;
FETCH NEXT FROM DemoPortCursor INTO @Device,@PortName,@PortType;
WHILE @@FETCH_STATUS=0
BEGIN
    IF NOT EXISTS (SELECT 1 FROM dbo.DevicePorts WHERE DeviceId=@Device AND PortName=@PortName)
    BEGIN
        SELECT @NextPort=CONVERT(smallint,ISNULL(MAX(PortNumber),0)+1) FROM dbo.DevicePorts WHERE DeviceId=@Device;
        INSERT dbo.DevicePorts(DeviceId,PortNumber,PortName,PortType,IsActive)
        VALUES(@Device,@NextPort,@PortName,@PortType,1);
    END;
    FETCH NEXT FROM DemoPortCursor INTO @Device,@PortName,@PortType;
END;
CLOSE DemoPortCursor;
DEALLOCATE DemoPortCursor;

IF NOT EXISTS (SELECT 1 FROM dbo.DeviceVlans WHERE DeviceId=@Core AND VlanNumber=10)
    INSERT dbo.DeviceVlans(Id,DeviceId,VlanNumber,Name,Description) VALUES(@CoreVlan10,@Core,10,N'CCTV (Demo)',N'Synthetic demo VLAN');
IF NOT EXISTS (SELECT 1 FROM dbo.DeviceVlans WHERE DeviceId=@Core AND VlanNumber=20)
    INSERT dbo.DeviceVlans(Id,DeviceId,VlanNumber,Name,Description) VALUES(@CoreVlan20,@Core,20,N'Management (Demo)',N'Synthetic demo VLAN');
IF NOT EXISTS (SELECT 1 FROM dbo.DeviceVlans WHERE DeviceId=@Access AND VlanNumber=10)
    INSERT dbo.DeviceVlans(Id,DeviceId,VlanNumber,Name,Description) VALUES(@AccessVlan10,@Access,10,N'CCTV (Demo)',N'Synthetic demo VLAN');
IF NOT EXISTS (SELECT 1 FROM dbo.DeviceVlans WHERE DeviceId=@Access AND VlanNumber=20)
    INSERT dbo.DeviceVlans(Id,DeviceId,VlanNumber,Name,Description) VALUES(@AccessVlan20,@Access,20,N'Management (Demo)',N'Synthetic demo VLAN');

INSERT dbo.DevicePortVlans(DevicePortId,DeviceId,VlanId,VlanMode)
SELECT p.Id,s.DeviceId,v.VlanId,'Tagged'
FROM (VALUES
    (@Core,N'Demo to Access',@CoreVlan10),(@Core,N'Demo to Access',@CoreVlan20),
    (@Access,N'Demo uplink',@AccessVlan10),(@Access,N'Demo uplink',@AccessVlan20)
) AS s(DeviceId,PortName,VlanId)
JOIN dbo.DevicePorts p ON p.DeviceId=s.DeviceId AND p.PortName=s.PortName
JOIN dbo.DeviceVlans v ON v.Id=s.VlanId AND v.DeviceId=s.DeviceId
WHERE NOT EXISTS (SELECT 1 FROM dbo.DevicePortVlans pv WHERE pv.DevicePortId=p.Id AND pv.VlanId=v.Id);

DECLARE @CableSpec TABLE(Id uniqueidentifier PRIMARY KEY,SourceDeviceId uniqueidentifier,SourceName nvarchar(80),TargetDeviceId uniqueidentifier,TargetName nvarchar(80),StartLabel nvarchar(200),MiddleLabel nvarchar(200),EndLabel nvarchar(200),LineColor varchar(16));
INSERT @CableSpec VALUES
('d1111111-1111-4111-8111-111111111111',@Firewall,N'Demo to Core',@Core,N'Demo from Firewall',N'Firewall',N'WAN / LAN',N'Core',N'#f59e0b'),
('d2222222-2222-4222-8222-222222222222',@Core,N'Demo to Access',@Access,N'Demo uplink',N'Core',N'Trunk · VLAN 10/20',N'Access',N'#3b82f6'),
('d3333333-3333-4333-8333-333333333333',@Access,N'Demo to NVR',@Nvr,N'Demo LAN',N'Access',N'Cat6',N'NVR',N'#8b5cf6'),
('d4444444-4444-4444-8444-444444444444',@Access,N'Demo to Camera 01',@Camera1,N'Demo LAN',N'Access',N'PoE · CCTV',N'Entry camera',N'#22c55e'),
('d5555555-5555-4555-8555-555555555555',@Access,N'Demo to Camera 02',@Camera2,N'Demo LAN',N'Access',N'PoE · CCTV',N'Parking camera',N'#22c55e');

INSERT dbo.CableConnections(Id,TopologyId,SourcePortId,TargetPortId,CableType,Status,LineColor,RoutingWaypointsJson,StartLabel,MiddleLabel,EndLabel,FlowDirection)
SELECT c.Id,@Topology,sourcePort.Id,targetPort.Id,'Cat6','Active',c.LineColor,N'[]',c.StartLabel,c.MiddleLabel,c.EndLabel,'Forward'
FROM @CableSpec c
JOIN dbo.DevicePorts sourcePort ON sourcePort.DeviceId=c.SourceDeviceId AND sourcePort.PortName=c.SourceName
JOIN dbo.DevicePorts targetPort ON targetPort.DeviceId=c.TargetDeviceId AND targetPort.PortName=c.TargetName
WHERE NOT EXISTS (SELECT 1 FROM dbo.CableConnections existing WHERE existing.Id=c.Id);

IF EXISTS (SELECT 1 FROM dbo.DynamicCustomLists WHERE Id=@List)
BEGIN
    IF NOT EXISTS (SELECT 1 FROM dbo.DynamicListRows WHERE Id='e1111111-1111-4111-8111-111111111111')
        INSERT dbo.DynamicListRows(Id,ListId,ParentNodeId,RowDataJson,SortOrder) VALUES('e1111111-1111-4111-8111-111111111111',@List,@Nvr,N'{"channel":1,"camera":"Demo Entry Camera","ip":"192.0.2.31","status":"Online"}',10);
    IF NOT EXISTS (SELECT 1 FROM dbo.DynamicListRows WHERE Id='e2222222-2222-4222-8222-222222222222')
        INSERT dbo.DynamicListRows(Id,ListId,ParentNodeId,RowDataJson,SortOrder) VALUES('e2222222-2222-4222-8222-222222222222',@List,@Nvr,N'{"channel":2,"camera":"Demo Parking Camera","ip":"192.0.2.32","status":"Online"}',20);
END;

COMMIT TRANSACTION;
