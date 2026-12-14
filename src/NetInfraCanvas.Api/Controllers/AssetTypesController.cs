using System.Data;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace NetInfraCanvas.Api.Controllers;

public sealed record AssetTypeDto(Guid Id,string TypeKey,string NameEn,string NameFa,bool IsActive,int SortOrder,IReadOnlyList<AssetPropertyDto> Properties);
public sealed record AssetPropertyDto(Guid Id,string PropertyKey,string NameEn,string NameFa,string DataType,bool IsActive,bool IsRequired,int SortOrder);
public sealed record AssetTypeWrite(string NameEn,string NameFa,bool IsActive=true,int SortOrder=0);
public sealed record AssetTypeCreate(string TypeKey,string NameEn,string NameFa,int SortOrder=0);
public sealed record PropertyDefinitionWrite(string PropertyKey,string NameEn,string NameFa,string DataType,bool IsActive=true);
public sealed record TypePropertyAssignment(Guid PropertyDefinitionId,bool IsRequired,int SortOrder);

[ApiController,Route("api/asset-types"),Authorize]
public sealed class AssetTypesController(IDbConnection db):ControllerBase
{
    private sealed record PropertyTypeRow(string PropertyKey,string DataType);
    private static readonly string[] DataTypes=["Text","Number","Boolean","Date","IP","Url","Password"];

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery]bool includeInactive=false,CancellationToken ct=default)
    {
        var typeFilter=includeInactive?"":"WHERE IsActive=1";
        var types=(await db.QueryAsync<TypeRow>(new CommandDefinition($"SELECT Id,TypeKey,NameEn,NameFa,IsActive,SortOrder FROM dbo.AssetTypes {typeFilter} ORDER BY SortOrder,NameEn",cancellationToken:ct))).AsList();
        if(types.Count==0)return Ok(Array.Empty<AssetTypeDto>());
        var propFilter=includeInactive?"":"AND p.IsActive=1";
        var props=(await db.QueryAsync<AssetPropertyJoin>(new CommandDefinition($"SELECT atp.AssetTypeId,p.Id,p.PropertyKey,p.NameEn,p.NameFa,p.DataType,p.IsActive,atp.IsRequired,atp.SortOrder FROM dbo.AssetTypeProperties atp JOIN dbo.PropertyDefinitions p ON p.Id=atp.PropertyDefinitionId WHERE atp.AssetTypeId IN @Ids {propFilter} ORDER BY atp.SortOrder,p.NameEn",new{Ids=types.Select(x=>x.Id).ToArray()},cancellationToken:ct))).AsList();
        var result=types.Select(t=>new AssetTypeDto(t.Id,t.TypeKey,t.NameEn,t.NameFa,t.IsActive,t.SortOrder,props.Where(p=>p.AssetTypeId==t.Id).Select(p=>new AssetPropertyDto(p.Id,p.PropertyKey,p.NameEn,p.NameFa,p.DataType,p.IsActive,p.IsRequired,p.SortOrder)).ToArray())).ToArray();
        return Ok(result);
    }

    [HttpGet("properties")]
    public async Task<IActionResult> Properties([FromQuery]bool includeInactive=false,CancellationToken ct=default)
    {
        var sql="SELECT Id,PropertyKey,NameEn,NameFa,DataType,IsActive FROM dbo.PropertyDefinitions"+(includeInactive?"":" WHERE IsActive=1")+" ORDER BY NameEn";
        return Ok((await db.QueryAsync<PropertyDefinitionRow>(new CommandDefinition(sql,cancellationToken:ct))).AsList());
    }

    [HttpPost,Authorize(Policy="Admin")]
    public async Task<IActionResult> CreateType(AssetTypeCreate request,CancellationToken ct)
    {
        if(!ValidKey(request.TypeKey,32)||!ValidName(request.NameEn,100)||!ValidName(request.NameFa,100))return BadRequest(new{message="Provide a valid type key and both localized names."});
        var id=Guid.NewGuid();
        try{await db.ExecuteAsync(new CommandDefinition("INSERT dbo.AssetTypes(Id,TypeKey,NameEn,NameFa,SortOrder) VALUES(@Id,@TypeKey,@NameEn,@NameFa,@SortOrder)",new{Id=id,request.TypeKey,request.NameEn,request.NameFa,request.SortOrder},cancellationToken:ct));}
        catch(Microsoft.Data.SqlClient.SqlException ex) when(ex.Number is 2601 or 2627){return Conflict(new{message="That type key already exists."});}
        return Created($"/api/asset-types/{id}",new{id,request.TypeKey});
    }

    [HttpPut("{id:guid}"),Authorize(Policy="Admin")]
    public async Task<IActionResult> UpdateType(Guid id,AssetTypeWrite request,CancellationToken ct)
    {
        if(!ValidName(request.NameEn,100)||!ValidName(request.NameFa,100))return BadRequest(new{message="Provide both localized names (up to 100 characters)."});
        if(!request.IsActive&&await db.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.InfrastructureNodes WHERE NodeType=(SELECT TypeKey FROM dbo.AssetTypes WHERE Id=@id)",new{id},cancellationToken:ct))>0)return Conflict(new{message="A type used by existing assets cannot be disabled."});
        return await db.ExecuteAsync(new CommandDefinition("UPDATE dbo.AssetTypes SET NameEn=@NameEn,NameFa=@NameFa,IsActive=@IsActive,SortOrder=@SortOrder WHERE Id=@id",new{id,request.NameEn,request.NameFa,request.IsActive,request.SortOrder},cancellationToken:ct))>0?NoContent():NotFound();
    }

    [HttpDelete("{id:guid}"),Authorize(Policy="Admin")]
    public async Task<IActionResult> DeleteType(Guid id,CancellationToken ct)
    {
        var type=await db.QuerySingleOrDefaultAsync<string>(new CommandDefinition("SELECT TypeKey FROM dbo.AssetTypes WHERE Id=@id",new{id},cancellationToken:ct));
        if(type is null)return NotFound();
        var used=await db.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.InfrastructureNodes WHERE NodeType=@type",new{type},cancellationToken:ct));
        if(used>0)return Conflict(new{message="This asset type is assigned to existing assets. Deactivate it instead."});
        await db.ExecuteAsync(new CommandDefinition("DELETE dbo.AssetTypeProperties WHERE AssetTypeId=@id; DELETE dbo.AssetTypes WHERE Id=@id",new{id},cancellationToken:ct));return NoContent();
    }

    [HttpPost("properties"),Authorize(Policy="Admin")]
    public async Task<IActionResult> CreateProperty(PropertyDefinitionWrite request,CancellationToken ct)
    {
        if(!ValidKey(request.PropertyKey,64)||!ValidName(request.NameEn,100)||!ValidName(request.NameFa,100)||!DataTypes.Contains(request.DataType,StringComparer.Ordinal))return BadRequest(new{message="Property key, localized names, or data type is invalid."});
        var id=Guid.NewGuid();
        try{await db.ExecuteAsync(new CommandDefinition("INSERT dbo.PropertyDefinitions(Id,PropertyKey,NameEn,NameFa,DataType,IsActive) VALUES(@Id,@PropertyKey,@NameEn,@NameFa,@DataType,@IsActive)",new{Id=id,request.PropertyKey,request.NameEn,request.NameFa,request.DataType,request.IsActive},cancellationToken:ct));}
        catch(Microsoft.Data.SqlClient.SqlException ex) when(ex.Number is 2601 or 2627){return Conflict(new{message="That property key already exists."});}
        return Created($"/api/asset-types/properties/{id}",new{id});
    }

    [HttpPut("properties/{id:guid}"),Authorize(Policy="Admin")]
    public async Task<IActionResult> UpdateProperty(Guid id,PropertyDefinitionWrite request,CancellationToken ct)
    {
        if(!ValidName(request.NameEn,100)||!ValidName(request.NameFa,100)||!DataTypes.Contains(request.DataType,StringComparer.Ordinal))return BadRequest(new{message="Localized names or data type are invalid."});
        var current=await db.QuerySingleOrDefaultAsync<PropertyTypeRow>(new CommandDefinition("SELECT PropertyKey,DataType FROM dbo.PropertyDefinitions WHERE Id=@id",new{id},cancellationToken:ct));
        if(current is null)return NotFound();
        if(current.DataType!=request.DataType&&(current.DataType=="Password"||request.DataType=="Password")&&await db.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.InfrastructureNodes WHERE JSON_VALUE(CustomPropertiesJson,CONCAT('$.',@propertyKey)) IS NOT NULL",new{propertyKey=current.PropertyKey},cancellationToken:ct))>0)return Conflict(new{message="This property has saved values. Clear them from the affected assets before changing to or from the encrypted Password type."});
        return await db.ExecuteAsync(new CommandDefinition("UPDATE dbo.PropertyDefinitions SET NameEn=@NameEn,NameFa=@NameFa,DataType=@DataType,IsActive=@IsActive WHERE Id=@id",new{id,request.NameEn,request.NameFa,request.DataType,request.IsActive},cancellationToken:ct))>0?NoContent():NotFound();
    }

    [HttpDelete("properties/{id:guid}"),Authorize(Policy="Admin")]
    public async Task<IActionResult> DeleteProperty(Guid id,CancellationToken ct)
    {
        var used=await db.ExecuteScalarAsync<int>(new CommandDefinition("SELECT (SELECT COUNT(1) FROM dbo.AssetTypeProperties WHERE PropertyDefinitionId=@id)+(SELECT COUNT(1) FROM dbo.InfrastructureNodes WHERE JSON_VALUE(CustomPropertiesJson,CONCAT('$.',@propertyKey)) IS NOT NULL) FROM dbo.PropertyDefinitions WHERE Id=@id",new{id,propertyKey=await db.QuerySingleOrDefaultAsync<string>(new CommandDefinition("SELECT PropertyKey FROM dbo.PropertyDefinitions WHERE Id=@id",new{id},cancellationToken:ct))??""},cancellationToken:ct));
        if(used>0)return Conflict(new{message="This property is assigned to asset types. Remove those assignments first."});
        return await db.ExecuteAsync(new CommandDefinition("DELETE dbo.PropertyDefinitions WHERE Id=@id",new{id},cancellationToken:ct))>0?NoContent():NotFound();
    }

    [HttpPut("{id:guid}/properties"),Authorize(Policy="Admin")]
    public async Task<IActionResult> SetProperties(Guid id,IReadOnlyList<TypePropertyAssignment> assignments,CancellationToken ct)
    {
        if(assignments.Select(x=>x.PropertyDefinitionId).Distinct().Count()!=assignments.Count)return BadRequest(new{message="A property may only be assigned once to a type."});
        if(db.State!=ConnectionState.Open)await ((System.Data.Common.DbConnection)db).OpenAsync(ct);
        using var tx=db.BeginTransaction();
        try
        {
            if(await db.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.AssetTypes WHERE Id=@id AND IsActive=1",new{id},tx,cancellationToken:ct))==0){tx.Rollback();return NotFound();}
            var ids=assignments.Select(x=>x.PropertyDefinitionId).ToArray();
            if(ids.Length>0&&await db.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.PropertyDefinitions WHERE Id IN @ids AND IsActive=1",new{ids},tx,cancellationToken:ct))!=ids.Length){tx.Rollback();return BadRequest(new{message="One or more selected properties are inactive or missing."});}
            await db.ExecuteAsync(new CommandDefinition("DELETE dbo.AssetTypeProperties WHERE AssetTypeId=@id",new{id},tx,cancellationToken:ct));
            if(assignments.Count>0)await db.ExecuteAsync(new CommandDefinition("INSERT dbo.AssetTypeProperties(AssetTypeId,PropertyDefinitionId,IsRequired,SortOrder) VALUES(@AssetTypeId,@PropertyDefinitionId,@IsRequired,@SortOrder)",assignments.Select((a,i)=>new{AssetTypeId=id,a.PropertyDefinitionId,a.IsRequired,SortOrder=a.SortOrder==0?i:a.SortOrder}),tx,cancellationToken:ct));
            tx.Commit();return NoContent();
        }
        catch{tx.Rollback();throw;}
    }

    private static bool ValidKey(string value,int max)=>value.Length<=max&&Regex.IsMatch(value,"^[A-Za-z][A-Za-z0-9_]*$");
    private static bool ValidName(string value,int max)=>!string.IsNullOrWhiteSpace(value)&&value.Length<=max;
    private sealed record TypeRow(Guid Id,string TypeKey,string NameEn,string NameFa,bool IsActive,int SortOrder);
    private sealed record AssetPropertyJoin(Guid AssetTypeId,Guid Id,string PropertyKey,string NameEn,string NameFa,string DataType,bool IsActive,bool IsRequired,int SortOrder);
    private sealed record PropertyDefinitionRow(Guid Id,string PropertyKey,string NameEn,string NameFa,string DataType,bool IsActive);
}
