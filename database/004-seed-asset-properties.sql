/* NetInfraCanvas migration 004: starter reusable properties and type mappings.
   Idempotent: safe to run again after users start adding their own definitions. */
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF NOT EXISTS (SELECT 1 FROM dbo.PropertyDefinitions WHERE PropertyKey='serialNumber')
    INSERT dbo.PropertyDefinitions(PropertyKey,NameEn,NameFa,DataType)
    VALUES('serialNumber',N'Serial number',N'شماره سریال','Text');
IF NOT EXISTS (SELECT 1 FROM dbo.PropertyDefinitions WHERE PropertyKey='assetTag')
    INSERT dbo.PropertyDefinitions(PropertyKey,NameEn,NameFa,DataType)
    VALUES('assetTag',N'Asset tag',N'شناسه دارایی','Text');
IF NOT EXISTS (SELECT 1 FROM dbo.PropertyDefinitions WHERE PropertyKey='warrantyExpiry')
    INSERT dbo.PropertyDefinitions(PropertyKey,NameEn,NameFa,DataType)
    VALUES('warrantyExpiry',N'Warranty expiry',N'پایان گارانتی','Date');
IF NOT EXISTS (SELECT 1 FROM dbo.PropertyDefinitions WHERE PropertyKey='notes')
    INSERT dbo.PropertyDefinitions(PropertyKey,NameEn,NameFa,DataType)
    VALUES('notes',N'Notes',N'توضیحات','Text');
IF NOT EXISTS (SELECT 1 FROM dbo.PropertyDefinitions WHERE PropertyKey='floor')
    INSERT dbo.PropertyDefinitions(PropertyKey,NameEn,NameFa,DataType)
    VALUES('floor',N'Floor',N'طبقه','Text');
IF NOT EXISTS (SELECT 1 FROM dbo.PropertyDefinitions WHERE PropertyKey='portCount')
    INSERT dbo.PropertyDefinitions(PropertyKey,NameEn,NameFa,DataType)
    VALUES('portCount',N'Port count',N'تعداد پورت','Number');
IF NOT EXISTS (SELECT 1 FROM dbo.PropertyDefinitions WHERE PropertyKey='vlanList')
    INSERT dbo.PropertyDefinitions(PropertyKey,NameEn,NameFa,DataType)
    VALUES('vlanList',N'VLAN list',N'فهرست VLAN','Text');
IF NOT EXISTS (SELECT 1 FROM dbo.PropertyDefinitions WHERE PropertyKey='cpuCores')
    INSERT dbo.PropertyDefinitions(PropertyKey,NameEn,NameFa,DataType)
    VALUES('cpuCores',N'CPU cores',N'هستهٔ پردازنده','Number');
IF NOT EXISTS (SELECT 1 FROM dbo.PropertyDefinitions WHERE PropertyKey='ramGb')
    INSERT dbo.PropertyDefinitions(PropertyKey,NameEn,NameFa,DataType)
    VALUES('ramGb',N'RAM (GB)',N'حافظهٔ RAM (گیگابایت)','Number');
IF NOT EXISTS (SELECT 1 FROM dbo.PropertyDefinitions WHERE PropertyKey='channelCount')
    INSERT dbo.PropertyDefinitions(PropertyKey,NameEn,NameFa,DataType)
    VALUES('channelCount',N'Channel count',N'تعداد کانال','Number');

INSERT dbo.AssetTypeProperties(AssetTypeId,PropertyDefinitionId,IsRequired,SortOrder)
SELECT t.Id,p.Id,0,ROW_NUMBER() OVER(PARTITION BY t.Id ORDER BY p.PropertyKey)
FROM dbo.AssetTypes t
JOIN dbo.PropertyDefinitions p ON
    (p.PropertyKey IN ('serialNumber','assetTag','warrantyExpiry','notes') AND t.TypeKey IN ('Rack','CoreSwitch','AccessSwitch','Router','Firewall','PhysicalServer','NVR','Camera')) OR
    (p.PropertyKey='floor' AND t.TypeKey IN ('Building','Room')) OR
    (p.PropertyKey IN ('portCount','vlanList') AND t.TypeKey IN ('CoreSwitch','AccessSwitch')) OR
    (p.PropertyKey IN ('cpuCores','ramGb') AND t.TypeKey='PhysicalServer') OR
    (p.PropertyKey='channelCount' AND t.TypeKey='NVR')
WHERE t.IsActive=1 AND p.IsActive=1
  AND NOT EXISTS (SELECT 1 FROM dbo.AssetTypeProperties x WHERE x.AssetTypeId=t.Id AND x.PropertyDefinitionId=p.Id);

COMMIT TRANSACTION;
