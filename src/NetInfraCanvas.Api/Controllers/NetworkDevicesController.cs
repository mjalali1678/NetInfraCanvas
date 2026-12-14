using System.Data;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace NetInfraCanvas.Api.Controllers;

public sealed record DeviceVlanDto(Guid Id, short VlanNumber, string Name, string? Description);
public sealed record DevicePortVlanDto(Guid Id, short VlanNumber, string Name, string VlanMode);
public sealed record DevicePortConnectionDto(Guid Id, string CableType, string Status, string RemoteDeviceName, short RemotePortNumber, string? RemotePortName);
public sealed record DevicePortDto(Guid Id, short PortNumber, string? PortName, string PortType, bool IsActive, string? Description, IReadOnlyList<DevicePortVlanDto> Vlans, IReadOnlyList<DevicePortConnectionDto> Connections);
public sealed record DeviceVlanWrite(Guid Id, short VlanNumber, string Name, string? Description);
public sealed record DevicePortWrite(Guid Id, short PortNumber, string? PortName, string PortType, bool IsActive, string? Description, IReadOnlyList<Guid> VlanIds, IReadOnlyList<Guid> TaggedVlanIds);
public sealed record NetworkDeviceWrite(IReadOnlyList<DeviceVlanWrite> Vlans, IReadOnlyList<DevicePortWrite> Ports);

[ApiController, Route("api/network-devices"), Authorize]
public sealed class NetworkDevicesController(IDbConnection db) : ControllerBase
{
    private sealed record PortRow(Guid Id, short PortNumber, string? PortName, string PortType, bool IsActive, string? Description);
    private sealed record PortVlanRow(Guid DevicePortId, Guid Id, short VlanNumber, string Name, string VlanMode);
    private sealed record PortMembershipRow(Guid DevicePortId, Guid VlanId, short VlanNumber, string Name, string? Description, string VlanMode);
    private sealed record PortConnectionRow(Guid DevicePortId, Guid Id, string CableType, string Status, string RemoteDeviceName, short RemotePortNumber, string? RemotePortName);

    [HttpGet("{deviceId:guid}")]
    public async Task<IActionResult> Get(Guid deviceId, CancellationToken ct)
    {
        if (await db.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.InfrastructureNodes WHERE Id=@deviceId AND NodeType<>'Shape'", new { deviceId }, cancellationToken: ct)) == 0) return NotFound();
        var vlans = (await db.QueryAsync<DeviceVlanDto>(new CommandDefinition("SELECT Id,VlanNumber,Name,Description FROM dbo.DeviceVlans WHERE DeviceId=@deviceId ORDER BY VlanNumber", new { deviceId }, cancellationToken: ct))).AsList();
        var ports = (await db.QueryAsync<PortRow>(new CommandDefinition("SELECT Id,PortNumber,PortName,PortType,IsActive,Description FROM dbo.DevicePorts WHERE DeviceId=@deviceId ORDER BY PortNumber", new { deviceId }, cancellationToken: ct))).AsList();
        var portIds = ports.Select(p => p.Id).ToArray();
        var assignments = portIds.Length == 0 ? [] : (await db.QueryAsync<PortVlanRow>(new CommandDefinition("SELECT pv.DevicePortId,v.Id,v.VlanNumber,v.Name,pv.VlanMode FROM dbo.DevicePortVlans pv JOIN dbo.DeviceVlans v ON v.Id=pv.VlanId WHERE pv.DevicePortId IN @portIds ORDER BY v.VlanNumber", new { portIds }, cancellationToken: ct))).AsList();
        var connections = portIds.Length == 0 ? [] : (await db.QueryAsync<PortConnectionRow>(new CommandDefinition("SELECT own.Id AS DevicePortId,c.Id,c.CableType,c.Status,COALESCE(remoteNode.NameEn,remoteNode.NameFa) AS RemoteDeviceName,remotePort.PortNumber AS RemotePortNumber,remotePort.PortName AS RemotePortName FROM dbo.CableConnections c JOIN dbo.DevicePorts own ON own.Id=c.SourcePortId OR own.Id=c.TargetPortId JOIN dbo.DevicePorts remotePort ON remotePort.Id=CASE WHEN own.Id=c.SourcePortId THEN c.TargetPortId ELSE c.SourcePortId END JOIN dbo.InfrastructureNodes remoteNode ON remoteNode.Id=remotePort.DeviceId WHERE own.DeviceId=@deviceId ORDER BY own.PortNumber,c.Id", new { deviceId }, cancellationToken: ct))).AsList();
        var result = ports.Select(p => new DevicePortDto(p.Id,p.PortNumber,p.PortName,p.PortType,p.IsActive,p.Description,assignments.Where(v=>v.DevicePortId==p.Id).Select(v=>new DevicePortVlanDto(v.Id,v.VlanNumber,v.Name,v.VlanMode)).ToArray(),connections.Where(c=>c.DevicePortId==p.Id).Select(c=>new DevicePortConnectionDto(c.Id,c.CableType,c.Status,c.RemoteDeviceName,c.RemotePortNumber,c.RemotePortName)).ToArray())).ToArray();
        return Ok(new { deviceId, vlans, ports=result });
    }

    [HttpPut("{deviceId:guid}"), Authorize(Policy="Admin")]
    public async Task<IActionResult> Save(Guid deviceId, NetworkDeviceWrite request, CancellationToken ct)
    {
        if (request?.Vlans is null || request.Ports is null) return BadRequest(new { message="VLAN and port collections are required." });
        if (request.Vlans.Count > 4094 || request.Ports.Count > 1024) return BadRequest(new { message="A device may have up to 4094 VLANs and 1024 ports." });
        if (request.Vlans.Any(v=>v is null||v.Id==Guid.Empty||v.VlanNumber is <1 or >4094||string.IsNullOrWhiteSpace(v.Name)||v.Name.Trim().Length>100||v.Description?.Length>500) || request.Vlans.Select(v=>v.Id).Distinct().Count()!=request.Vlans.Count || request.Vlans.Select(v=>v.VlanNumber).Distinct().Count()!=request.Vlans.Count) return BadRequest(new { message="VLAN IDs and numbers must be unique; use VLAN numbers 1 through 4094 and names up to 100 characters." });
        var supportedPortTypes = new[] { "RJ45", "SFP", "SFP+", "FiberOptic", "Other" };
        if (request.Ports.Any(p=>p is null||p.Id==Guid.Empty||p.PortNumber is <1 or >1024||p.PortName?.Length>80||p.Description?.Length>500||!supportedPortTypes.Contains(p.PortType,StringComparer.Ordinal)||p.VlanIds is null||p.TaggedVlanIds is null||p.VlanIds.Distinct().Count()!=p.VlanIds.Count||p.TaggedVlanIds.Any(id=>!p.VlanIds.Contains(id)))) return BadRequest(new { message="Check port number, port type, description, and VLAN memberships." });
        if (request.Ports.Select(p=>p.Id).Distinct().Count()!=request.Ports.Count || request.Ports.Select(p=>p.PortNumber).Distinct().Count()!=request.Ports.Count) return BadRequest(new { message="Port IDs and numbers must be unique." });
        var vlanIds=request.Vlans.Select(v=>v.Id).ToHashSet();
        if (request.Ports.Any(p=>p.VlanIds.Any(id=>!vlanIds.Contains(id)))) return BadRequest(new { message="Every port VLAN assignment must refer to a VLAN on this device." });
        if (request.Ports.Any(p=>p.VlanIds.Except(p.TaggedVlanIds).Count()>1)) return BadRequest(new { message="A port may have at most one untagged VLAN." });

        if(db.State!=ConnectionState.Open) await ((System.Data.Common.DbConnection)db).OpenAsync(ct);
        using var tx=db.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            if(await db.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.InfrastructureNodes WITH (UPDLOCK,HOLDLOCK) WHERE Id=@deviceId AND NodeType<>'Shape'",new{deviceId},tx,cancellationToken:ct))==0){tx.Rollback();return NotFound();}
            var oldPortIds=(await db.QueryAsync<Guid>(new CommandDefinition("SELECT Id FROM dbo.DevicePorts WITH (UPDLOCK,HOLDLOCK) WHERE DeviceId=@deviceId",new{deviceId},tx,cancellationToken:ct))).ToHashSet();
            var oldVlanIds=(await db.QueryAsync<Guid>(new CommandDefinition("SELECT Id FROM dbo.DeviceVlans WITH (UPDLOCK,HOLDLOCK) WHERE DeviceId=@deviceId",new{deviceId},tx,cancellationToken:ct))).ToHashSet();
            var effectivePorts=request.Ports.ToList();
            var requestedPortIds=effectivePorts.Select(p=>p.Id).ToArray();
            var missingConnectedPorts=requestedPortIds.Length==0
                ? (await db.QueryAsync<PortRow>(new CommandDefinition("SELECT p.Id,p.PortNumber,p.PortName,p.PortType,p.IsActive,p.Description FROM dbo.DevicePorts p WHERE p.DeviceId=@deviceId AND EXISTS(SELECT 1 FROM dbo.CableConnections c WHERE c.SourcePortId=p.Id OR c.TargetPortId=p.Id)",new{deviceId},tx,cancellationToken:ct))).AsList()
                : (await db.QueryAsync<PortRow>(new CommandDefinition("SELECT p.Id,p.PortNumber,p.PortName,p.PortType,p.IsActive,p.Description FROM dbo.DevicePorts p WHERE p.DeviceId=@deviceId AND p.Id NOT IN @requestedPortIds AND EXISTS(SELECT 1 FROM dbo.CableConnections c WHERE c.SourcePortId=p.Id OR c.TargetPortId=p.Id)",new{deviceId,requestedPortIds},tx,cancellationToken:ct))).AsList();
            var missingConnectedIds=missingConnectedPorts.Select(p=>p.Id).ToArray();
            var protectedMemberships=missingConnectedIds.Length==0?[]:(await db.QueryAsync<PortMembershipRow>(new CommandDefinition("SELECT pv.DevicePortId,v.Id AS VlanId,v.VlanNumber,v.Name,v.Description,pv.VlanMode FROM dbo.DevicePortVlans pv JOIN dbo.DeviceVlans v ON v.Id=pv.VlanId WHERE pv.DevicePortId IN @missingConnectedIds",new{missingConnectedIds},tx,cancellationToken:ct))).AsList();
            var effectiveVlans=request.Vlans.ToList();
            foreach(var membership in protectedMemberships)
            {
                if(effectiveVlans.Any(v=>v.Id==membership.VlanId))continue;
                var matchingVlan=effectiveVlans.FirstOrDefault(v=>v.VlanNumber==membership.VlanNumber);
                if(matchingVlan is not null)continue;
                effectiveVlans.Add(new DeviceVlanWrite(membership.VlanId,membership.VlanNumber,membership.Name,membership.Description));
            }
            var restoredConnectedPorts=new List<DevicePortWrite>();
            foreach(var port in missingConnectedPorts)
            {
                var assignments=protectedMemberships.Where(m=>m.DevicePortId==port.Id).ToArray();
                var portVlanIds=assignments.Select(m=>effectiveVlans.First(v=>v.Id==m.VlanId||v.VlanNumber==m.VlanNumber).Id).Distinct().ToArray();
                var taggedIds=assignments.Where(m=>m.VlanMode=="Tagged").Select(m=>effectiveVlans.First(v=>v.Id==m.VlanId||v.VlanNumber==m.VlanNumber).Id).Distinct().ToArray();
                restoredConnectedPorts.Add(new DevicePortWrite(port.Id,port.PortNumber,port.PortName,port.PortType,port.IsActive,port.Description,portVlanIds,taggedIds));
            }
            var occupiedNumbers=restoredConnectedPorts.Select(p=>p.PortNumber).ToHashSet();var nextFree=1;var adjustedPortNumberCount=0;
            foreach(var port in effectivePorts.OrderBy(p=>oldPortIds.Contains(p.Id)?0:1).ToArray())
            {
                if(!occupiedNumbers.Add(port.PortNumber))
                {
                    while(nextFree<=1024&&occupiedNumbers.Contains((short)nextFree))nextFree++;
                    if(nextFree>1024){tx.Rollback();return Conflict(new{message="No free port numbers remain while preserving ports used by cables."});}
                    var index=effectivePorts.FindIndex(p=>p.Id==port.Id);effectivePorts[index]=port with{PortNumber=(short)nextFree};occupiedNumbers.Add((short)nextFree);adjustedPortNumberCount++;nextFree++;
                }
            }
            effectivePorts.AddRange(restoredConnectedPorts);
            var retainedPortIds=effectivePorts.Select(p=>p.Id).ToArray();
            var retainedVlans=effectiveVlans.Select(v=>v.Id).ToArray();
            var unknownPortIds=effectivePorts.Where(p=>!oldPortIds.Contains(p.Id)).Select(p=>p.Id).ToArray();
            if(unknownPortIds.Length>0&&await db.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.DevicePorts WHERE Id IN @ids",new{ids=unknownPortIds},tx,cancellationToken:ct))>0){tx.Rollback();return BadRequest(new{message="A port ID belongs to another device."});}
            var unknownVlanIds=retainedVlans.Where(id=>!oldVlanIds.Contains(id)).ToArray();
            if(unknownVlanIds.Length>0&&await db.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.DeviceVlans WHERE Id IN @ids",new{ids=unknownVlanIds},tx,cancellationToken:ct))>0){tx.Rollback();return BadRequest(new{message="A VLAN ID belongs to another device."});}

            await db.ExecuteAsync(new CommandDefinition("DELETE pv FROM dbo.DevicePortVlans pv JOIN dbo.DevicePorts p ON p.Id=pv.DevicePortId WHERE p.DeviceId=@deviceId",new{deviceId},tx,cancellationToken:ct));
            await db.ExecuteAsync(new CommandDefinition("DELETE FROM dbo.DevicePorts WHERE DeviceId=@deviceId AND Id NOT IN @ids",new{deviceId,ids=retainedPortIds.Length==0?new[]{Guid.Empty}:retainedPortIds},tx,cancellationToken:ct));
            await db.ExecuteAsync(new CommandDefinition("DELETE FROM dbo.DeviceVlans WHERE DeviceId=@deviceId",new{deviceId},tx,cancellationToken:ct));
            foreach(var vlan in effectiveVlans)await db.ExecuteAsync(new CommandDefinition("INSERT dbo.DeviceVlans(Id,DeviceId,VlanNumber,Name,Description) VALUES(@Id,@deviceId,@VlanNumber,@Name,@Description)",new{vlan.Id,deviceId,vlan.VlanNumber,Name=vlan.Name.Trim(),vlan.Description},tx,cancellationToken:ct));
            await db.ExecuteAsync(new CommandDefinition("UPDATE dbo.DevicePorts SET PortNumber=-PortNumber WHERE DeviceId=@deviceId",new{deviceId},tx,cancellationToken:ct));
            foreach(var port in effectivePorts){if(oldPortIds.Contains(port.Id))await db.ExecuteAsync(new CommandDefinition("UPDATE dbo.DevicePorts SET PortNumber=@PortNumber,PortName=@PortName,PortType=@PortType,IsActive=@IsActive,Description=@Description WHERE Id=@Id AND DeviceId=@deviceId",new{port.Id,port.PortNumber,port.PortName,port.PortType,port.IsActive,port.Description,deviceId},tx,cancellationToken:ct));else await db.ExecuteAsync(new CommandDefinition("INSERT dbo.DevicePorts(Id,DeviceId,PortNumber,PortName,PortType,IsActive,Description) VALUES(@Id,@deviceId,@PortNumber,@PortName,@PortType,@IsActive,@Description)",new{port.Id,deviceId,port.PortNumber,port.PortName,port.PortType,port.IsActive,port.Description},tx,cancellationToken:ct));
                foreach(var vlanId in port.VlanIds){var mode=port.TaggedVlanIds.Contains(vlanId)?"Tagged":"Untagged";await db.ExecuteAsync(new CommandDefinition("INSERT dbo.DevicePortVlans(DevicePortId,DeviceId,VlanId,VlanMode) VALUES(@portId,@deviceId,@vlanId,@mode)",new{portId=port.Id,deviceId,vlanId,mode},tx,cancellationToken:ct));}}
            tx.Commit();return Ok(new{preservedConnectedPortCount=restoredConnectedPorts.Count,adjustedPortNumberCount});
        }
        catch(Microsoft.Data.SqlClient.SqlException ex) when(ex.Number is 2601 or 2627){try{tx.Rollback();}catch{}return Conflict(new{message="Port or VLAN number already exists on this device."});}
        catch{try{tx.Rollback();}catch{}throw;}
    }
}
