using System.Data;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace NetInfraCanvas.Api.Controllers;

public sealed record CreateConnectionRequest(Guid SourceNodeId, Guid TargetNodeId, string CableType = "Cat6");

[ApiController, Route("api/connections"), Authorize]
public sealed class ConnectionsController(IDbConnection db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] Guid branchId, CancellationToken ct)
    {
        const string sql = "SELECT c.Id,sp.DeviceId AS SourceNodeId,tp.DeviceId AS TargetNodeId,c.CableType,c.Status,c.LineColor,c.RoutingWaypointsJson FROM dbo.CableConnections c JOIN dbo.DevicePorts sp ON sp.Id=c.SourcePortId JOIN dbo.DevicePorts tp ON tp.Id=c.TargetPortId JOIN dbo.InfrastructureNodes sn ON sn.Id=sp.DeviceId JOIN dbo.InfrastructureNodes tn ON tn.Id=tp.DeviceId WHERE sn.BranchId=@branchId AND tn.BranchId=@branchId ORDER BY c.Id";
        return Ok((await db.QueryAsync(new CommandDefinition(sql, new { branchId }, cancellationToken: ct))).AsList());
    }

    [HttpPost, Authorize(Policy = "Admin")]
    public async Task<IActionResult> Create(CreateConnectionRequest request, CancellationToken ct)
    {
        if (request.SourceNodeId == request.TargetNodeId) return BadRequest(new { message = "A connection must link two different devices." });
        var supported = new[] { "Cat5e", "Cat6", "Cat6A", "SingleModeFiber", "MultiModeFiber", "WirelessRadio", "Other" };
        if (!supported.Contains(request.CableType, StringComparer.Ordinal)) return BadRequest(new { message = "Unsupported cable type." });
        if (db.State != ConnectionState.Open) await ((System.Data.Common.DbConnection)db).OpenAsync(ct);
        using var tx = db.BeginTransaction();
        try
        {
            var endpoints = await db.QueryAsync<Guid>(new CommandDefinition("SELECT Id FROM dbo.InfrastructureNodes WHERE Id IN (@SourceNodeId,@TargetNodeId)", request, tx, cancellationToken: ct));
            if (endpoints.Count() != 2) { tx.Rollback(); return NotFound(new { message = "One or both devices were not found." }); }
            var sourcePort = await GetOrCreatePort(request.SourceNodeId, db, tx, ct);
            var targetPort = await GetOrCreatePort(request.TargetNodeId, db, tx, ct);
            var id = await db.ExecuteScalarAsync<Guid>(new CommandDefinition("INSERT dbo.CableConnections(SourcePortId,TargetPortId,CableType,Status,RoutingWaypointsJson) OUTPUT inserted.Id VALUES(@sourcePort,@targetPort,@CableType,'Active',N'[]')", new { sourcePort, targetPort, request.CableType }, tx, cancellationToken: ct));
            tx.Commit();
            return Ok(new { id, request.SourceNodeId, request.TargetNodeId, request.CableType, Status = "Active" });
        }
        catch { tx.Rollback(); throw; }
    }

    [HttpDelete("{id:guid}"), Authorize(Policy = "Admin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var count = await db.ExecuteAsync(new CommandDefinition("DELETE dbo.CableConnections WHERE Id=@id", new { id }, cancellationToken: ct));
        return count == 0 ? NotFound() : NoContent();
    }

    private static async Task<Guid> GetOrCreatePort(Guid deviceId, IDbConnection db, IDbTransaction tx, CancellationToken ct)
    {
        var existing = await db.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("SELECT TOP (1) Id FROM dbo.DevicePorts WHERE DeviceId=@deviceId ORDER BY PortNumber", new { deviceId }, tx, cancellationToken: ct));
        if (existing.HasValue) return existing.Value;
        return await db.ExecuteScalarAsync<Guid>(new CommandDefinition("INSERT dbo.DevicePorts(DeviceId,PortNumber,PortName,PortType,IsActive) OUTPUT inserted.Id SELECT @deviceId,ISNULL(MAX(PortNumber),0)+1,N'Topology',N'RJ45',1 FROM dbo.DevicePorts WHERE DeviceId=@deviceId", new { deviceId }, tx, cancellationToken: ct));
    }
}
