using System.Data;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Hosting;

namespace NetInfraCanvas.Api.Controllers;

public sealed record TopologyWrite(Guid BranchId, string Name, string? Description, string? BackgroundImageUrl = null);
public sealed record TopologyDuplicateWrite(string Name, string? Description);
public sealed record TopologyResponse(Guid Id, Guid BranchId, string Name, string? Description, string? BackgroundImageUrl, bool IsOverview, DateTime CreatedAtUtc, DateTime UpdatedAtUtc);
public sealed record TopologyNodeResponse(Guid Id, Guid? ParentId, Guid BranchId, string NodeType, string NameFa, string? NameEn, string? Model, string? Manufacturer, string? IpAddress, decimal PosX, decimal PosY, decimal Width, decimal Height, int ZIndex, Guid? LinkedTopologyId, string NodeStyleJson, string? LayerTag, string CustomPropertiesJson, string IconKey);
public sealed record TopologyNodesWrite(IReadOnlyList<Guid> AssetIds);
public sealed record TopologyNodeLinkWrite(Guid? LinkedTopologyId);
public sealed record TopologyPositionWrite(decimal X, decimal Y);
public sealed record DiagramNodeWrite(Guid NodeId, decimal X, decimal Y, decimal Width, decimal Height, string? Label = null, string? TextPosition = null, bool TextOutside = false, bool IsShape = false, int ZIndex = 0, string? FillColor = null, string? StrokeColor = null, int FillTransparency = 0);
public sealed record DiagramConnectionWrite(Guid? Id, Guid SourceNodeId, Guid TargetNodeId, string CableType, string Status, string FlowDirection, string? StartLabel, string? MiddleLabel, string? EndLabel, string? LineColor, string? SourceHandle = null, string? TargetHandle = null);
public sealed record SaveDiagramRequest(IReadOnlyList<DiagramNodeWrite> Nodes, IReadOnlyList<DiagramConnectionWrite> Connections);

[ApiController, Route("api/topologies"), Authorize]
public sealed class TopologiesController(IDbConnection db, IWebHostEnvironment environment) : ControllerBase
{
    // Topology coordinate and size columns are decimal(12,3), whose practical
    // range is approximately +/- 1 billion. Leave headroom for SQL rounding.
    private const decimal MaxCanvasValue = 999_999_999m;
    private sealed record TopologyBranch(Guid BranchId);
    private sealed record TopologyUsage(bool Exists, bool IsOverview);
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] Guid branchId, CancellationToken ct) => Ok((await db.QueryAsync<TopologyResponse>(new CommandDefinition("SELECT Id,BranchId,Name,Description,BackgroundImageUrl,IsOverview,CreatedAtUtc,UpdatedAtUtc FROM dbo.Topologies WHERE BranchId=@branchId ORDER BY IsOverview DESC,Name", new { branchId }, cancellationToken: ct))).AsList());

    [HttpPost, Authorize(Policy = "Admin")]
    public async Task<IActionResult> Create(TopologyWrite request, CancellationToken ct)
    {
        if (request.BranchId == Guid.Empty || string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 160 || request.Description?.Length > 1000) return BadRequest(new { message = "A name up to 160 characters and a valid branch are required." });
        var id = Guid.NewGuid();
        await db.ExecuteAsync(new CommandDefinition("INSERT dbo.Topologies(Id,BranchId,Name,Description,BackgroundImageUrl) VALUES(@id,@BranchId,@Name,@Description,@BackgroundImageUrl)", new { id, request.BranchId, Name = request.Name.Trim(), request.Description, request.BackgroundImageUrl }, cancellationToken: ct));
        return Created($"/api/topologies/{id}", new { id });
    }

    [HttpPut("{id:guid}"), Authorize(Policy = "Admin")]
    public async Task<IActionResult> Update(Guid id, TopologyWrite request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 160 || request.Description?.Length > 1000) return BadRequest(new { message = "A name up to 160 characters is required." });
        return await db.ExecuteAsync(new CommandDefinition("UPDATE dbo.Topologies SET Name=@Name,Description=@Description,BackgroundImageUrl=@BackgroundImageUrl,UpdatedAtUtc=SYSUTCDATETIME() WHERE Id=@id AND BranchId=@BranchId", new { id, request.BranchId, Name = request.Name.Trim(), request.Description, request.BackgroundImageUrl }, cancellationToken: ct)) > 0 ? NoContent() : NotFound();
    }

    [HttpPost("{id:guid}/duplicate"), Authorize(Policy = "Admin")]
    public async Task<IActionResult> Duplicate(Guid id, TopologyDuplicateWrite request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 160 || request.Description?.Length > 1000)
            return BadRequest(new { message = "A name up to 160 characters is required." });

        if (db.State != ConnectionState.Open) await ((System.Data.Common.DbConnection)db).OpenAsync(ct);
        using var tx = db.BeginTransaction(IsolationLevel.Serializable);
        var duplicateId = Guid.NewGuid();
        try
        {
            var source = await db.QuerySingleOrDefaultAsync<TopologyResponse>(new CommandDefinition(
                "SELECT Id,BranchId,Name,Description,BackgroundImageUrl,IsOverview,CreatedAtUtc,UpdatedAtUtc FROM dbo.Topologies WITH(UPDLOCK,HOLDLOCK) WHERE Id=@id",
                new { id }, tx, cancellationToken: ct));
            if (source is null) { tx.Rollback(); return NotFound(); }

            await db.ExecuteAsync(new CommandDefinition(
                "INSERT dbo.Topologies(Id,BranchId,Name,Description,BackgroundImageUrl,IsOverview) VALUES(@duplicateId,@branchId,@name,@description,@backgroundImageUrl,0)",
                new { duplicateId, branchId = source.BranchId, name = request.Name.Trim(), description = request.Description?.Trim(), backgroundImageUrl = source.BackgroundImageUrl }, tx, cancellationToken: ct));

            await db.ExecuteAsync(new CommandDefinition(
                "INSERT dbo.TopologyNodes(TopologyId,NodeId,PosX,PosY,Width,Height,ZIndex,LinkedTopologyId,NodeStyleJson) SELECT @duplicateId,NodeId,PosX,PosY,Width,Height,ZIndex,LinkedTopologyId,NodeStyleJson FROM dbo.TopologyNodes WHERE TopologyId=@id",
                new { duplicateId, id }, tx, cancellationToken: ct));

            await db.ExecuteAsync(new CommandDefinition(
                "INSERT dbo.CableConnections(TopologyId,SourcePortId,TargetPortId,CableType,Status,LineColor,RoutingWaypointsJson,StartLabel,MiddleLabel,EndLabel,FlowDirection,SourceHandle,TargetHandle) SELECT @duplicateId,SourcePortId,TargetPortId,CableType,Status,LineColor,RoutingWaypointsJson,StartLabel,MiddleLabel,EndLabel,FlowDirection,SourceHandle,TargetHandle FROM dbo.CableConnections WHERE TopologyId=@id",
                new { duplicateId, id }, tx, cancellationToken: ct));

            tx.Commit();
            return Created($"/api/topologies/{duplicateId}", new { id = duplicateId });
        }
        catch { tx.Rollback(); throw; }
    }

    [HttpPost("{id:guid}/background"), Authorize(Policy = "Admin")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> UploadBackground(Guid id, IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length is < 1 or > 10 * 1024 * 1024) return BadRequest(new { message = "Choose an image smaller than 10 MB." });
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var allowed = new Dictionary<string, string> { [".png"] = "image/png", [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".webp"] = "image/webp" };
        if (!allowed.TryGetValue(extension, out var mediaType) || !string.Equals(file.ContentType, mediaType, StringComparison.OrdinalIgnoreCase)) return BadRequest(new { message = "Only PNG, JPG, and WebP images are supported." });
        await using var memory = new MemoryStream();
        await file.CopyToAsync(memory, ct);
        var imageBytes = memory.ToArray();
        var validImage = extension == ".png"
            ? imageBytes.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })
            : extension is ".jpg" or ".jpeg"
                ? imageBytes.AsSpan().StartsWith(new byte[] { 255, 216, 255 })
                : imageBytes.Length >= 12 && imageBytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) && imageBytes.AsSpan(8, 4).SequenceEqual("WEBP"u8);
        if (!validImage) return BadRequest(new { message = "The selected file is not a valid PNG, JPG, or WebP image." });
        if (await db.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.Topologies WHERE Id=@id", new { id }, cancellationToken: ct)) == 0) return NotFound();
        var folder = Path.Combine(environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot"), "topology-backgrounds");
        Directory.CreateDirectory(folder);
        var fileName = $"{id:N}-{Guid.NewGuid():N}{extension}";
        var fullPath = Path.Combine(folder, fileName);
        await System.IO.File.WriteAllBytesAsync(fullPath, imageBytes, ct);
        var oldPath = await db.QuerySingleOrDefaultAsync<string>(new CommandDefinition("SELECT BackgroundImageUrl FROM dbo.Topologies WHERE Id=@id", new { id }, cancellationToken: ct));
        var url = $"/topology-backgrounds/{fileName}";
        try { await db.ExecuteAsync(new CommandDefinition("UPDATE dbo.Topologies SET BackgroundImageUrl=@url,UpdatedAtUtc=SYSUTCDATETIME() WHERE Id=@id", new { id, url }, cancellationToken: ct)); }
        catch { System.IO.File.Delete(fullPath); throw; }
        await DeleteStoredImageIfUnreferenced(folder, oldPath, ct);
        return Ok(new { backgroundImageUrl = url });
    }

    [HttpDelete("{id:guid}/background"), Authorize(Policy = "Admin")]
    public async Task<IActionResult> DeleteBackground(Guid id, CancellationToken ct)
    {
        var oldPath = await db.QuerySingleOrDefaultAsync<string>(new CommandDefinition("SELECT BackgroundImageUrl FROM dbo.Topologies WHERE Id=@id", new { id }, cancellationToken: ct));
        if (oldPath is null && await db.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.Topologies WHERE Id=@id", new { id }, cancellationToken: ct)) == 0) return NotFound();
        await db.ExecuteAsync(new CommandDefinition("UPDATE dbo.Topologies SET BackgroundImageUrl=NULL,UpdatedAtUtc=SYSUTCDATETIME() WHERE Id=@id", new { id }, cancellationToken: ct));
        await DeleteStoredImageIfUnreferenced(Path.Combine(environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot"), "topology-backgrounds"), oldPath, ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}"), Authorize(Policy = "Admin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        if (db.State != ConnectionState.Open) await ((System.Data.Common.DbConnection)db).OpenAsync(ct);
        using var tx = db.BeginTransaction(IsolationLevel.Serializable);
        string? image;
        try
        {
            var used = await db.QuerySingleOrDefaultAsync<TopologyUsage>(new CommandDefinition("SELECT CAST(CASE WHEN EXISTS(SELECT 1 FROM dbo.CableConnections WHERE TopologyId=@id) THEN 1 ELSE 0 END AS bit) AS [Exists],IsOverview FROM dbo.Topologies WITH(UPDLOCK,HOLDLOCK) WHERE Id=@id", new { id }, tx, cancellationToken: ct));
            if (used is null) { tx.Rollback(); return NotFound(); }
            if (used.IsOverview) { tx.Rollback(); return Conflict(new { message = "Choose another overview topology before deleting this one." }); }
            if (used.Exists) { tx.Rollback(); return Conflict(new { message = "Remove the connections from this topology before deleting it." }); }
            image = await db.QuerySingleOrDefaultAsync<string>(new CommandDefinition("SELECT BackgroundImageUrl FROM dbo.Topologies WHERE Id=@id", new { id }, tx, cancellationToken: ct));
            await db.ExecuteAsync(new CommandDefinition("UPDATE dbo.TopologyNodes SET LinkedTopologyId=NULL WHERE LinkedTopologyId=@id", new { id }, tx, cancellationToken: ct));
            if (await db.ExecuteAsync(new CommandDefinition("DELETE dbo.Topologies WHERE Id=@id", new { id }, tx, cancellationToken: ct)) == 0) { tx.Rollback(); return NotFound(); }
            tx.Commit();
        }
        catch { tx.Rollback(); throw; }
        await DeleteStoredImageIfUnreferenced(Path.Combine(environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot"), "topology-backgrounds"), image, ct);
        return NoContent();
    }

    [HttpPut("{id:guid}/overview"), Authorize(Policy = "Admin")]
    public async Task<IActionResult> SetOverview(Guid id, CancellationToken ct)
    {
        if (db.State != ConnectionState.Open) await ((System.Data.Common.DbConnection)db).OpenAsync(ct);
        using var tx = db.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var branchId = await db.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("SELECT BranchId FROM dbo.Topologies WHERE Id=@id", new { id }, tx, cancellationToken: ct));
            if (!branchId.HasValue) { tx.Rollback(); return NotFound(); }
            await db.ExecuteAsync(new CommandDefinition("UPDATE dbo.Topologies SET IsOverview=0 WHERE BranchId=@branchId", new { branchId }, tx, cancellationToken: ct));
            await db.ExecuteAsync(new CommandDefinition("UPDATE dbo.Topologies SET IsOverview=1,UpdatedAtUtc=SYSUTCDATETIME() WHERE Id=@id", new { id }, tx, cancellationToken: ct));
            tx.Commit(); return NoContent();
        }
        catch { tx.Rollback(); throw; }
    }

    [HttpGet("{id:guid}/nodes")]
    public async Task<IActionResult> Nodes(Guid id, CancellationToken ct) => Ok((await db.QueryAsync<TopologyNodeResponse>(new CommandDefinition("SELECT n.Id,n.ParentId,n.BranchId,n.NodeType,n.NameFa,n.NameEn,n.Model,n.Manufacturer,n.IpAddress,tn.PosX,tn.PosY,tn.Width,tn.Height,tn.ZIndex,tn.LinkedTopologyId,tn.NodeStyleJson,n.LayerTag,n.CustomPropertiesJson,n.IconKey FROM dbo.TopologyNodes tn JOIN dbo.InfrastructureNodes n ON n.Id=tn.NodeId WHERE tn.TopologyId=@id ORDER BY n.NameEn,n.NameFa", new { id }, cancellationToken: ct))).AsList());

    [HttpPut("{id:guid}/nodes/{nodeId:guid}/link"), Authorize(Policy = "Admin")]
    public async Task<IActionResult> SetNodeLink(Guid id, Guid nodeId, TopologyNodeLinkWrite request, CancellationToken ct)
    {
        var sourceBranchId = await db.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("SELECT BranchId FROM dbo.Topologies WHERE Id=@id", new { id }, cancellationToken: ct));
        if (!sourceBranchId.HasValue) return NotFound();
        if (request.LinkedTopologyId == id) return BadRequest(new { message = "A topology item cannot link to its own topology." });
        if (request.LinkedTopologyId.HasValue && await db.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.Topologies WHERE Id=@LinkedTopologyId AND BranchId=@sourceBranchId", new { request.LinkedTopologyId, sourceBranchId }, cancellationToken: ct)) == 0)
            return BadRequest(new { message = "The linked topology must exist in the same branch." });
        var changed = await db.ExecuteAsync(new CommandDefinition("UPDATE dbo.TopologyNodes SET LinkedTopologyId=@LinkedTopologyId WHERE TopologyId=@id AND NodeId=@nodeId", new { id, nodeId, request.LinkedTopologyId }, cancellationToken: ct));
        return changed == 0 ? NotFound(new { message = "The selected item is not part of this topology." }) : NoContent();
    }

    [HttpPut("{id:guid}/nodes"), Authorize(Policy = "Admin")]
    public async Task<IActionResult> SetNodes(Guid id, TopologyNodesWrite request, CancellationToken ct)
    {
        var topology = await db.QuerySingleOrDefaultAsync<TopologyBranch>(new CommandDefinition("SELECT BranchId FROM dbo.Topologies WHERE Id=@id", new { id }, cancellationToken: ct));
        if (topology is null) return NotFound();
        var ids = request.AssetIds.Distinct().ToArray();
        if (ids.Length != request.AssetIds.Count) return BadRequest(new { message = "An asset can only be added once to a topology." });
        if (ids.Length > 0 && await db.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(*) FROM dbo.InfrastructureNodes WHERE BranchId=@branchId AND Id IN @ids", new { branchId = topology.BranchId, ids }, cancellationToken: ct)) != ids.Length) return BadRequest(new { message = "All selected assets must belong to this branch." });
        if (db.State != ConnectionState.Open) await ((System.Data.Common.DbConnection)db).OpenAsync(ct);
        using var tx = db.BeginTransaction();
        try
        {
            var removedIds = await db.QueryAsync<Guid>(new CommandDefinition("SELECT NodeId FROM dbo.TopologyNodes WHERE TopologyId=@id AND NodeId NOT IN @ids", new { id, ids = ids.Length == 0 ? [Guid.Empty] : ids }, tx, cancellationToken: ct));
            if (removedIds.Any()) await db.ExecuteAsync(new CommandDefinition("DELETE c FROM dbo.CableConnections c JOIN dbo.DevicePorts s ON s.Id=c.SourcePortId JOIN dbo.DevicePorts t ON t.Id=c.TargetPortId WHERE c.TopologyId=@id AND (s.DeviceId IN @removedIds OR t.DeviceId IN @removedIds)", new { id, removedIds }, tx, cancellationToken: ct));
            await db.ExecuteAsync(new CommandDefinition("DELETE dbo.TopologyNodes WHERE TopologyId=@id AND NodeId IN @removedIds", new { id, removedIds }, tx, cancellationToken: ct));
            if (ids.Length > 0) await db.ExecuteAsync(new CommandDefinition("INSERT dbo.TopologyNodes(TopologyId,NodeId,PosX,PosY,Width,Height,ZIndex) SELECT @id,n.Id,n.PosX,n.PosY,n.Width,n.Height,CASE WHEN n.NodeType='Shape' THEN 0 ELSE 10 END FROM dbo.InfrastructureNodes n WHERE n.Id IN @ids AND NOT EXISTS(SELECT 1 FROM dbo.TopologyNodes old WHERE old.TopologyId=@id AND old.NodeId=n.Id)", new { id, ids }, tx, cancellationToken: ct));
            await db.ExecuteAsync(new CommandDefinition("UPDATE dbo.Topologies SET UpdatedAtUtc=SYSUTCDATETIME() WHERE Id=@id", new { id }, tx, cancellationToken: ct));
            tx.Commit(); return NoContent();
        }
        catch { tx.Rollback(); throw; }
    }

    [HttpPut("{id:guid}/nodes/{nodeId:guid}/position"), Authorize(Policy = "Admin")]
    public async Task<IActionResult> Position(Guid id, Guid nodeId, TopologyPositionWrite request, CancellationToken ct)
    {
        if (!IsCanvasCoordinate(request.X) || !IsCanvasCoordinate(request.Y)) return BadRequest(new { message = "Canvas coordinates exceed the database-supported range." });
        return await db.ExecuteAsync(new CommandDefinition("UPDATE dbo.TopologyNodes SET PosX=@X,PosY=@Y WHERE TopologyId=@id AND NodeId=@nodeId", new { id, nodeId, request.X, request.Y }, cancellationToken: ct)) > 0 ? NoContent() : NotFound();
    }

    [HttpPut("{id:guid}/nodes/{nodeId:guid}/size"), Authorize(Policy = "Admin")]
    public async Task<IActionResult> Size(Guid id, Guid nodeId, TopologySizeWrite request, CancellationToken ct)
    {
        if (!IsCanvasSize(request.Width) || !IsCanvasSize(request.Height)) return BadRequest(new { message = "Node size must be greater than zero and within the database-supported range." });
        return await db.ExecuteAsync(new CommandDefinition("UPDATE dbo.TopologyNodes SET Width=@Width,Height=@Height WHERE TopologyId=@id AND NodeId=@nodeId", new { id, nodeId, request.Width, request.Height }, cancellationToken: ct)) > 0 ? NoContent() : NotFound();
    }

    [HttpPut("{id:guid}/diagram"), Authorize(Policy = "Admin")]
    public async Task<IActionResult> SaveDiagram(Guid id, SaveDiagramRequest request, CancellationToken ct)
    {
        if (request.Nodes.Select(n => n.NodeId).Distinct().Count() != request.Nodes.Count) return BadRequest(new { message = "Duplicate diagram nodes are not allowed." });
        if (request.Nodes.Any(n => !IsCanvasCoordinate(n.X) || !IsCanvasCoordinate(n.Y) || !IsCanvasSize(n.Width) || !IsCanvasSize(n.Height))) return BadRequest(new { message = "A node position or size exceeds the database-supported canvas range." });
        if (request.Connections.Any(c => c.SourceNodeId == c.TargetNodeId || c.Status is not ("Active" or "Inactive") || c.FlowDirection is not ("Forward" or "Reverse") || c.CableType is not ("Cat5e" or "Cat6" or "Cat6A" or "SingleModeFiber" or "MultiModeFiber" or "WirelessRadio" or "Other") || !IsValidColor(c.LineColor))) return BadRequest(new { message = "A connection contains invalid endpoints, cable type, status, flow direction, or line color." });
        if (request.Connections.Any(c => c.StartLabel?.Length > 200 || c.MiddleLabel?.Length > 200 || c.EndLabel?.Length > 200)) return BadRequest(new { message = "Connection labels may contain up to 200 characters." });
        if (db.State != ConnectionState.Open) await ((System.Data.Common.DbConnection)db).OpenAsync(ct);
        using var tx = db.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            if (await db.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.Topologies WITH(UPDLOCK,HOLDLOCK) WHERE Id=@id", new { id }, tx, cancellationToken: ct)) == 0) { tx.Rollback(); return NotFound(); }
            // A canvas can still submit stale node IDs if membership was changed in
            // another UI action just before Save. Only nodes currently attached to
            // this topology are eligible for updates; stale IDs are ignored.
            var currentNodeIds = (await db.QueryAsync<Guid>(new CommandDefinition("SELECT NodeId FROM dbo.TopologyNodes WHERE TopologyId=@id", new { id }, tx, cancellationToken: ct))).ToHashSet();
            var validNodes = request.Nodes.Where(n => currentNodeIds.Contains(n.NodeId)).ToArray();
            var keptNodeIds = validNodes.Select(n => n.NodeId).ToHashSet();
            var removedNodeIds = currentNodeIds.Where(nodeId => !keptNodeIds.Contains(nodeId)).ToArray();
            if (removedNodeIds.Length > 0)
            {
                await db.ExecuteAsync(new CommandDefinition("DELETE c FROM dbo.CableConnections c JOIN dbo.DevicePorts s ON s.Id=c.SourcePortId JOIN dbo.DevicePorts t ON t.Id=c.TargetPortId WHERE c.TopologyId=@id AND (s.DeviceId IN @removed OR t.DeviceId IN @removed)", new { id, removed = removedNodeIds }, tx, cancellationToken: ct));
                await db.ExecuteAsync(new CommandDefinition("DELETE dbo.TopologyNodes WHERE TopologyId=@id AND NodeId IN @removed", new { id, removed = removedNodeIds }, tx, cancellationToken: ct));
            }
            foreach (var n in validNodes)
            {
                if (!IsValidColor(n.FillColor) || !IsValidColor(n.StrokeColor) || n.FillTransparency is < 0 or > 100) { tx.Rollback(); return BadRequest(new { message = "Shape colors must be six-digit hexadecimal colors and transparency must be between 0 and 100." }); }
                var styleJson = System.Text.Json.JsonSerializer.Serialize(new { fillColor = n.FillColor, strokeColor = n.StrokeColor, fillTransparency = n.FillTransparency });
                await db.ExecuteAsync(new CommandDefinition("UPDATE dbo.TopologyNodes SET PosX=@X,PosY=@Y,Width=@Width,Height=@Height,ZIndex=@ZIndex,NodeStyleJson=@StyleJson WHERE TopologyId=@id AND NodeId=@NodeId", new { id, n.NodeId, n.X, n.Y, n.Width, n.Height, n.ZIndex, StyleJson = styleJson }, tx, cancellationToken: ct));
                if (n.IsShape)
                {
                    if (n.Label?.Length > 120 || n.TextPosition is not ("top" or "bottom" or "left" or "right" or "center")) { tx.Rollback(); return BadRequest(new { message = "Shape text or alignment is invalid." }); }
                    await db.ExecuteAsync(new CommandDefinition("UPDATE dbo.InfrastructureNodes SET CustomPropertiesJson=JSON_MODIFY(JSON_MODIFY(JSON_MODIFY(CustomPropertiesJson,'$.label',@Label),'$.textPosition',@TextPosition),'$.textOutside',@TextOutside),NameEn=@Label,NameFa=@Label,UpdatedAtUtc=SYSUTCDATETIME() WHERE Id=@NodeId AND NodeType='Shape'", new { n.NodeId, n.Label, n.TextPosition, n.TextOutside }, tx, cancellationToken: ct));
                }
            }
            var validConnections = request.Connections.Where(c => keptNodeIds.Contains(c.SourceNodeId) && keptNodeIds.Contains(c.TargetNodeId)).ToArray();
            var keep = validConnections.Where(c => c.Id.HasValue).Select(c => c.Id!.Value).Distinct().ToArray();
            if (request.Connections.Count(c => c.Id.HasValue) != keep.Length) { tx.Rollback(); return BadRequest(new { message = "Duplicate connection IDs are not allowed." }); }
            if (keep.Length > 0 && await db.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.CableConnections WHERE TopologyId=@id AND Id IN @keep", new { id, keep }, tx, cancellationToken: ct)) != keep.Length) { tx.Rollback(); return BadRequest(new { message = "A saved connection does not belong to this topology." }); }
            await db.ExecuteAsync(new CommandDefinition("DELETE dbo.CableConnections WHERE TopologyId=@id AND Id NOT IN @keep", new { id, keep = keep.Length == 0 ? [Guid.Empty] : keep }, tx, cancellationToken: ct));
            var response = new List<object>();
            foreach (var c in validConnections)
            {
                if (await db.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.TopologyNodes WHERE TopologyId=@id AND NodeId IN (@SourceNodeId,@TargetNodeId)", new { id, c.SourceNodeId, c.TargetNodeId }, tx, cancellationToken: ct)) != 2) { tx.Rollback(); return BadRequest(new { message = "Both connection endpoints must belong to this topology." }); }
                var source = await GetOrCreatePort(c.SourceNodeId, tx, ct); var target = await GetOrCreatePort(c.TargetNodeId, tx, ct); Guid connId;
                if (c.Id.HasValue) { connId = c.Id.Value; await db.ExecuteAsync(new CommandDefinition("UPDATE dbo.CableConnections SET SourcePortId=@source,TargetPortId=@target,SourceHandle=@sourceHandle,TargetHandle=@targetHandle,CableType=@cableType,Status=@status,FlowDirection=@flowDirection,StartLabel=@startLabel,MiddleLabel=@middleLabel,EndLabel=@endLabel,LineColor=@lineColor WHERE Id=@connId AND TopologyId=@id", new { source, target, sourceHandle=c.SourceHandle,targetHandle=c.TargetHandle,cableType=c.CableType,status=c.Status,flowDirection=c.FlowDirection,startLabel=c.StartLabel,middleLabel=c.MiddleLabel,endLabel=c.EndLabel,lineColor=c.LineColor,connId,id }, tx, cancellationToken: ct)); }
                else connId = await db.ExecuteScalarAsync<Guid>(new CommandDefinition("INSERT dbo.CableConnections(TopologyId,SourcePortId,TargetPortId,SourceHandle,TargetHandle,CableType,Status,FlowDirection,StartLabel,MiddleLabel,EndLabel,LineColor,RoutingWaypointsJson) OUTPUT inserted.Id VALUES(@id,@source,@target,@sourceHandle,@targetHandle,@cableType,@status,@flowDirection,@startLabel,@middleLabel,@endLabel,@lineColor,N'[]')", new { id, source, target, sourceHandle=c.SourceHandle,targetHandle=c.TargetHandle,cableType=c.CableType,status=c.Status,flowDirection=c.FlowDirection,startLabel=c.StartLabel,middleLabel=c.MiddleLabel,endLabel=c.EndLabel,lineColor=c.LineColor }, tx, cancellationToken: ct));
                response.Add(new { id=connId, sourceNodeId=c.SourceNodeId,targetNodeId=c.TargetNodeId,sourceHandle=c.SourceHandle,targetHandle=c.TargetHandle,cableType=c.CableType,status=c.Status,flowDirection=c.FlowDirection,startLabel=c.StartLabel,middleLabel=c.MiddleLabel,endLabel=c.EndLabel,lineColor=c.LineColor });
            }
            await db.ExecuteAsync(new CommandDefinition("UPDATE dbo.Topologies SET UpdatedAtUtc=SYSUTCDATETIME() WHERE Id=@id", new { id }, tx, cancellationToken: ct));
            tx.Commit(); return Ok(response);
        }
        catch { tx.Rollback(); throw; }
    }

    private async Task<Guid> GetOrCreatePort(Guid deviceId, IDbTransaction tx, CancellationToken ct)
    {
        var existing = await db.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition("SELECT TOP(1) Id FROM dbo.DevicePorts WHERE DeviceId=@deviceId ORDER BY PortNumber", new { deviceId }, tx, cancellationToken: ct));
        if (existing.HasValue) return existing.Value;
        return await db.ExecuteScalarAsync<Guid>(new CommandDefinition("INSERT dbo.DevicePorts(DeviceId,PortNumber,PortName,PortType,IsActive) OUTPUT inserted.Id SELECT @deviceId,ISNULL(MAX(PortNumber),0)+1,N'Topology',N'RJ45',1 FROM dbo.DevicePorts WHERE DeviceId=@deviceId", new { deviceId }, tx, cancellationToken: ct));
    }

    private static bool IsValidColor(string? color) =>
        color is null ||
        (color.Length == 7 && color[0] == '#' && color.AsSpan(1).ToString().All(Uri.IsHexDigit));

    private static bool IsCanvasCoordinate(decimal value) => value >= -MaxCanvasValue && value <= MaxCanvasValue;
    private static bool IsCanvasSize(decimal value) => value > 0 && value <= MaxCanvasValue;

    private static void DeleteStoredImage(string folder, string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !url.StartsWith("/topology-backgrounds/", StringComparison.Ordinal)) return;
        var fileName = Path.GetFileName(url);
        var path = Path.Combine(folder, fileName);
        if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
    }

    private async Task DeleteStoredImageIfUnreferenced(string folder, string? url, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(url) || !url.StartsWith("/topology-backgrounds/", StringComparison.Ordinal)) return;
        var referenceCount = await db.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.Topologies WHERE BackgroundImageUrl=@url", new { url }, cancellationToken: ct));
        if (referenceCount == 0) DeleteStoredImage(folder, url);
    }
}
public sealed record TopologySizeWrite(decimal Width, decimal Height);
