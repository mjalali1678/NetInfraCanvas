/* NetInfraCanvas migration 003: database-driven asset types and properties.
   Run once after 001 and 002 against an existing installation. */
SET XACT_ABORT ON;
BEGIN TRANSACTION;

CREATE TABLE dbo.AssetTypes (
    Id uniqueidentifier NOT NULL CONSTRAINT PK_AssetTypes PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    TypeKey varchar(32) NOT NULL,
    NameEn nvarchar(100) NOT NULL,
    NameFa nvarchar(100) NOT NULL,
    IsActive bit NOT NULL CONSTRAINT DF_AssetTypes_IsActive DEFAULT 1,
    SortOrder int NOT NULL CONSTRAINT DF_AssetTypes_SortOrder DEFAULT 0,
    CreatedAtUtc datetime2(3) NOT NULL CONSTRAINT DF_AssetTypes_Created DEFAULT SYSUTCDATETIME(),
    CONSTRAINT UQ_AssetTypes_TypeKey UNIQUE(TypeKey),
    CONSTRAINT CK_AssetTypes_Key CHECK (LEN(TypeKey) BETWEEN 1 AND 32 AND TypeKey NOT LIKE '%[^A-Za-z0-9_]%' ),
    CONSTRAINT CK_AssetTypes_Name CHECK (LEN(NameEn)>0 AND LEN(NameFa)>0)
);

CREATE TABLE dbo.PropertyDefinitions (
    Id uniqueidentifier NOT NULL CONSTRAINT PK_PropertyDefinitions PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    PropertyKey varchar(64) NOT NULL,
    NameEn nvarchar(100) NOT NULL,
    NameFa nvarchar(100) NOT NULL,
    DataType varchar(16) NOT NULL,
    IsActive bit NOT NULL CONSTRAINT DF_PropertyDefinitions_IsActive DEFAULT 1,
    CreatedAtUtc datetime2(3) NOT NULL CONSTRAINT DF_PropertyDefinitions_Created DEFAULT SYSUTCDATETIME(),
    CONSTRAINT UQ_PropertyDefinitions_Key UNIQUE(PropertyKey),
    CONSTRAINT CK_PropertyDefinitions_Key CHECK (LEN(PropertyKey) BETWEEN 1 AND 64 AND PropertyKey NOT LIKE '%[^A-Za-z0-9_]%' ),
    CONSTRAINT CK_PropertyDefinitions_Type CHECK (DataType IN ('Text','Number','Boolean','Date','IP','Url')),
    CONSTRAINT CK_PropertyDefinitions_Name CHECK (LEN(NameEn)>0 AND LEN(NameFa)>0)
);

CREATE TABLE dbo.AssetTypeProperties (
    AssetTypeId uniqueidentifier NOT NULL,
    PropertyDefinitionId uniqueidentifier NOT NULL,
    IsRequired bit NOT NULL CONSTRAINT DF_AssetTypeProperties_Required DEFAULT 0,
    SortOrder int NOT NULL CONSTRAINT DF_AssetTypeProperties_Sort DEFAULT 0,
    CONSTRAINT PK_AssetTypeProperties PRIMARY KEY(AssetTypeId,PropertyDefinitionId),
    CONSTRAINT FK_AssetTypeProperties_Type FOREIGN KEY(AssetTypeId) REFERENCES dbo.AssetTypes(Id) ON DELETE CASCADE,
    CONSTRAINT FK_AssetTypeProperties_Property FOREIGN KEY(PropertyDefinitionId) REFERENCES dbo.PropertyDefinitions(Id)
);
CREATE INDEX IX_AssetTypeProperties_Property ON dbo.AssetTypeProperties(PropertyDefinitionId);

INSERT dbo.AssetTypes(TypeKey,NameEn,NameFa,SortOrder) VALUES
('Organization',N'Organization',N'سازمان',1),('Branch',N'Branch',N'شعبه',2),('Building',N'Building',N'ساختمان',3),
('Room',N'Room',N'اتاق',10),('Rack',N'Rack',N'رک',20),('CoreSwitch',N'Core switch',N'سوئیچ مرکزی',30),
('AccessSwitch',N'Access switch',N'سوئیچ دسترسی',40),('Router',N'Router',N'مسیریاب',50),('Firewall',N'Firewall',N'فایروال',60),
('PhysicalServer',N'Physical server',N'سرور فیزیکی',70),('NVR',N'NVR',N'دستگاه ضبط تصویر',80),('Camera',N'Camera',N'دوربین',90),
('Shape',N'Shape',N'شکل',100),('Other',N'Other',N'سایر',110);

ALTER TABLE dbo.InfrastructureNodes DROP CONSTRAINT CK_Nodes_Type;
ALTER TABLE dbo.InfrastructureNodes ADD CONSTRAINT FK_Nodes_AssetType FOREIGN KEY(NodeType) REFERENCES dbo.AssetTypes(TypeKey);

COMMIT TRANSACTION;
