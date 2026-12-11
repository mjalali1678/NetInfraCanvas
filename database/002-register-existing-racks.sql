/* Run once after 001-initial.sql. Registers Rack assets created before the
   API began creating dbo.Racks records automatically. Safe to re-run. */
SET XACT_ABORT ON;
BEGIN TRANSACTION;

INSERT dbo.Racks(RackId, TotalUnits, RackType)
SELECT n.Id, 42, 'FloorStanding'
FROM dbo.InfrastructureNodes AS n
WHERE n.NodeType = 'Rack'
  AND NOT EXISTS (SELECT 1 FROM dbo.Racks AS r WHERE r.RackId = n.Id);

COMMIT TRANSACTION;
