using System.Data;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace NetInfraCanvas.Api.Controllers;

public sealed record CreateConnectionRequest(Guid TopologyId, Guid SourceNodeId, Guid TargetNodeId, string CableType = "Cat6");
public sealed record ConnectionUpdateRequest(string Status, string FlowDirection, string? StartLabel, string? MiddleLabel, string? EndLabel, string? LineColor, string RoutingWaypointsJson = "[]");
public sealed record ConnectionResponse(Guid Id, Guid TopologyId, Guid SourceNodeId, Guid TargetNodeId, string CableType, string Status, string FlowDirection, string? LineColor, string RoutingWaypointsJson, string? StartLabel, string? MiddleLabel, string? EndLabel, string? SourceHandle, string? TargetHandle);

[ApiController, Route("api/connections"), Authorize]
public sealed class ConnectionsController(IDbConnection db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] Guid topologyId, CancellationToken ct)
    {
        const string sql = "SELECT c.Id,c.TopologyId,sp.DeviceId AS SourceNodeId,tp.DeviceId AS TargetNodeId,c.CableType,c.Status,c.FlowDirection,c.LineColor,c.RoutingWaypointsJson,c.StartLabel,c.MiddleLabel,c.EndLabel,c.SourceHandle,c.TargetHandle FROM dbo.CableConnections c JOIN dbo.DevicePorts sp ON sp.Id=c.SourcePortId JOIN dbo.DevicePorts tp ON tp.Id=c.TargetPortId WHERE c.TopologyId=@topologyId ORDER BY c.Id";
        return Ok((await db.QueryAsync<ConnectionResponse>(new CommandDefinition(sql, new { topologyId }, cancellationToken: ct))).AsList());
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
            var endpoints = await db.QueryAsync<Guid>(new CommandDefinition("SELECT n.Id FROM dbo.InfrastructureNodes n JOIN dbo.TopologyNodes tn ON tn.NodeId=n.Id AND tn.TopologyId=@TopologyId WHERE n.Id IN (@SourceNodeId,@TargetNodeId)", request, tx, cancellationToken: ct));
            if (endpoints.Count() != 2) { tx.Rollback(); return NotFound(new { message = "One or both devices were not found." }); }
            var sourcePort = await GetOrCreatePort(request.SourceNodeId, db, tx, ct);
            var targetPort = await GetOrCreatePort(request.TargetNodeId, db, tx, ct);
            var id = await db.ExecuteScalarAsync<Guid>(new CommandDefinition("INSERT dbo.CableConnections(TopologyId,SourcePortId,TargetPortId,CableType,Status,RoutingWaypointsJson) OUTPUT inserted.Id VALUES(@TopologyId,@sourcePort,@targetPort,@CableType,'Active',N'[]')", new { request.TopologyId, sourcePort, targetPort, request.CableType }, tx, cancellationToken: ct));
            tx.Commit();
            return Ok(new { id, request.SourceNodeId, request.TargetNodeId, request.CableType, Status = "Active" });
        }
        catch { tx.Rollback(); throw; }
    }

    [HttpPut("{id:guid}"), Authorize(Policy = "Admin")]
    public async Task<IActionResult> Update(Guid id, ConnectionUpdateRequest request, CancellationToken ct)
    {
        if (request.Status is not ("Active" or "Inactive") || request.FlowDirection is not ("Forward" or "Reverse")) return BadRequest(new { message = "Connection status or flow direction is invalid." });
        try { using var json = System.Text.Json.JsonDocument.Parse(request.RoutingWaypointsJson); if (json.RootElement.ValueKind != System.Text.Json.JsonValueKind.Array) return BadRequest(new { message = "Routing waypoints must be a JSON array." }); }
        catch (System.Text.Json.JsonException) { return BadRequest(new { message = "Routing waypoints must be valid JSON." }); }
        var changed = await db.ExecuteAsync(new CommandDefinition("UPDATE dbo.CableConnections SET Status=@Status,FlowDirection=@FlowDirection,StartLabel=@StartLabel,MiddleLabel=@MiddleLabel,EndLabel=@EndLabel,LineColor=@LineColor,RoutingWaypointsJson=@RoutingWaypointsJson WHERE Id=@id", new { id, request.Status, request.FlowDirection, request.StartLabel, request.MiddleLabel, request.EndLabel, request.LineColor, request.RoutingWaypointsJson }, cancellationToken: ct));
        return changed == 0 ? NotFound() : NoContent();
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
