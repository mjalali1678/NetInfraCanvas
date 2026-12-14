using System.Security.Claims;
using System.Data;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NetInfraCanvas.Api.Repositories;
using NetInfraCanvas.Api.Services;

namespace NetInfraCanvas.Api.Controllers;

[ApiController, Route("api/nodes"), Authorize]
public sealed class NodesController(IInfrastructureRepository repository,IDbConnection db,IAesEncryptionService encryption) : ControllerBase
{
    private sealed record DetailPropertyRow(Guid Id,string PropertyKey,string NameEn,string NameFa,string DataType,bool IsRequired,int SortOrder);
    public sealed record AssetDetailPropertyDto(string PropertyKey,string NameEn,string NameFa,string DataType,bool IsRequired,object? Value,string? Description,bool HasValue,bool IsRedacted);
    public sealed record AssetDetailsWrite(Dictionary<string,JsonElement> Values,Dictionary<string,string?> Descriptions,string[]? ClearPasswords=null);
    [HttpGet] public Task<IReadOnlyList<InfrastructureNode>> ByBranch([FromQuery] Guid branchId, CancellationToken ct) => repository.GetByBranch(branchId,ct);
    [HttpGet("{id:guid}")] public async Task<ActionResult<InfrastructureNode>> Get(Guid id,CancellationToken ct) => await repository.Get(id,ct) is { } node ? Ok(node) : NotFound();

    [HttpGet("{id:guid}/details")]
    public async Task<IActionResult> Details(Guid id,CancellationToken ct)
    {
        var node=await repository.Get(id,ct);if(node is null)return NotFound();
        var definitions=await GetDetailProperties(node.NodeType,ct);
        using var document=JsonDocument.Parse(node.CustomPropertiesJson);var root=document.RootElement;
        var descriptions=root.TryGetProperty("_propertyDescriptions",out var descriptionElement)&&descriptionElement.ValueKind==JsonValueKind.Object?descriptionElement:(JsonElement?)null;
        var mayReveal=User.HasClaim("can_view_passwords","true");
        var properties=new List<AssetDetailPropertyDto>(definitions.Count);
        foreach(var definition in definitions)
        {
            var found=root.TryGetProperty(definition.PropertyKey,out var stored)&&stored.ValueKind!=JsonValueKind.Null;
            object? value=found?stored.Clone():null;var hasValue=found;var redacted=false;
            if(definition.DataType=="Password")
            {
                var secret=found&&stored.ValueKind==JsonValueKind.String?stored.GetString():null;hasValue=!string.IsNullOrEmpty(secret);redacted=hasValue&&!mayReveal;
                if(hasValue&&mayReveal)
                {
                    try{value=JsonSerializer.SerializeToElement(DecryptIfEncrypted(secret!));}
                    catch(Exception ex) when(ex is System.Security.Cryptography.CryptographicException or FormatException){value=null;redacted=true;}
                }
                else value=null;
            }
            var note=descriptions.HasValue&&descriptions.Value.TryGetProperty(definition.PropertyKey,out var desc)&&desc.ValueKind==JsonValueKind.String?desc.GetString():null;
            properties.Add(new(definition.PropertyKey,definition.NameEn,definition.NameFa,definition.DataType,definition.IsRequired,value,note,hasValue,redacted));
        }
        return Ok(new{id=node.Id,node.BranchId,node.NodeType,node.NameEn,node.NameFa,node.Model,node.Manufacturer,node.IpAddress,node.IconKey,properties});
    }

    [HttpPut("{id:guid}/details"),Authorize(Policy="Admin")]
    public async Task<IActionResult> UpdateDetails(Guid id,AssetDetailsWrite request,CancellationToken ct)
    {
        var node=await repository.Get(id,ct);if(node is null)return NotFound();
        if(request.Values is null||request.Descriptions is null)return BadRequest(new{message="Property values and descriptions are required."});
        var definitions=await GetDetailProperties(node.NodeType,ct);var byKey=definitions.ToDictionary(x=>x.PropertyKey,StringComparer.OrdinalIgnoreCase);
        if(request.Values.Keys.Any(key=>!byKey.ContainsKey(key))||request.Descriptions.Keys.Any(key=>!byKey.ContainsKey(key)))return BadRequest(new{message="Details can only be changed for active properties assigned to this asset type."});
        JsonObject root;try{root=JsonNode.Parse(node.CustomPropertiesJson) as JsonObject??new JsonObject();}catch(JsonException){return Conflict(new{message="This asset has invalid custom-property data."});}
        var notes=root["_propertyDescriptions"] as JsonObject??new JsonObject();
        foreach(var entry in request.Values)
        {
            var property=byKey[entry.Key];var element=entry.Value;
            if(property.DataType=="Password")
            {
                if(element.ValueKind!=JsonValueKind.String)return BadRequest(new{message=$"{property.PropertyKey} must be a password string."});
                var clear=element.GetString();if(string.IsNullOrEmpty(clear))continue;
                if(clear.StartsWith("v1.",StringComparison.Ordinal)){if(!IsValidEncryptedPassword(clear))return BadRequest(new{message=$"{property.PropertyKey} is not a valid encrypted password."});root[property.PropertyKey]=clear;}
                else root[property.PropertyKey]=encryption.Encrypt(clear);
                continue;
            }
            if(!ValidDetailValue(property.DataType,element))return BadRequest(new{message=$"{property.PropertyKey} has an invalid value; expected {property.DataType}."});
            root[property.PropertyKey]=JsonNode.Parse(element.GetRawText());
        }
        foreach(var propertyKey in request.ClearPasswords??Array.Empty<string>())
        {
            if(!byKey.TryGetValue(propertyKey,out var definition)||definition.DataType!="Password")return BadRequest(new{message="Only assigned password properties can be cleared."});
            root.Remove(definition.PropertyKey);
        }
        foreach(var property in definitions.Where(x=>x.IsRequired))
        {
            var value=root[property.PropertyKey];if(value is null||value.ToJsonString()=="\"\"")return BadRequest(new{message=$"{property.PropertyKey} is required."});
        }
        foreach(var entry in request.Descriptions)
        {
            if(entry.Value?.Length>1000)return BadRequest(new{message=$"The description for {entry.Key} may contain up to 1000 characters."});
            if(string.IsNullOrWhiteSpace(entry.Value))notes.Remove(byKey[entry.Key].PropertyKey);else notes[byKey[entry.Key].PropertyKey]=entry.Value;
        }
        if(notes.Count==0)root.Remove("_propertyDescriptions");else root["_propertyDescriptions"]=notes.DeepClone();
        var customPropertiesJson=root.ToJsonString();if(customPropertiesJson.Length>1_000_000)return BadRequest(new{message="Asset details exceed the supported size limit."});
        await db.ExecuteAsync(new CommandDefinition("UPDATE dbo.InfrastructureNodes SET CustomPropertiesJson=@CustomPropertiesJson,UpdatedAtUtc=SYSUTCDATETIME() WHERE Id=@id",new{id,CustomPropertiesJson=customPropertiesJson},cancellationToken:ct));
        return Ok(new{customPropertiesJson});
    }

    private async Task<List<DetailPropertyRow>> GetDetailProperties(string nodeType,CancellationToken ct)=>(await db.QueryAsync<DetailPropertyRow>(new CommandDefinition("SELECT p.Id,p.PropertyKey,p.NameEn,p.NameFa,p.DataType,atp.IsRequired,atp.SortOrder FROM dbo.AssetTypeProperties atp JOIN dbo.PropertyDefinitions p ON p.Id=atp.PropertyDefinitionId WHERE atp.AssetTypeId=(SELECT Id FROM dbo.AssetTypes WHERE TypeKey=@nodeType) AND p.IsActive=1 ORDER BY atp.SortOrder,p.NameEn",new{nodeType},cancellationToken:ct))).AsList();

    private string DecryptIfEncrypted(string value)=>value.StartsWith("v1.",StringComparison.Ordinal)?encryption.Decrypt(value):value;
    private bool IsValidEncryptedPassword(string? value){if(string.IsNullOrEmpty(value)||!value.StartsWith("v1.",StringComparison.Ordinal))return false;try{_ = encryption.Decrypt(value);return true;}catch(Exception ex) when(ex is System.Security.Cryptography.CryptographicException or FormatException){return false;}}
    private static bool ValidDetailValue(string dataType,JsonElement value)
    {
        if(value.ValueKind==JsonValueKind.Null)return true;
        return dataType switch
        {
            "Text"=>value.ValueKind==JsonValueKind.Null||value.ValueKind==JsonValueKind.String&&(value.GetString()?.Length??0)<=4000,
            "Number"=>value.ValueKind==JsonValueKind.Number,
            "Boolean"=>value.ValueKind is JsonValueKind.True or JsonValueKind.False,
            "Date"=>value.ValueKind==JsonValueKind.String&&DateTimeOffset.TryParse(value.GetString(),out _),
            "IP"=>value.ValueKind==JsonValueKind.String&&System.Net.IPAddress.TryParse(value.GetString(),out _),
            "Url"=>value.ValueKind==JsonValueKind.String&&Uri.TryCreate(value.GetString(),UriKind.Absolute,out _),
            _=>false
        };
    }
    [HttpPost, Authorize(Policy="Admin")] public async Task<ActionResult<Guid>> Create(InfrastructureNode node,CancellationToken ct) { var validation=await ValidateNode(node,null,ct);if(validation is not null)return BadRequest(new{message=validation}); var id=await repository.Create(node,ct); return CreatedAtAction(nameof(Get),new {id},new {id}); }
    [HttpPut("{id:guid}"), Authorize(Policy="Admin")] public async Task<IActionResult> Update(Guid id,InfrastructureNode node,CancellationToken ct) { if(id!=node.Id)return BadRequest(new {message="Route and payload IDs must match."});var validation=await ValidateNode(node,id,ct);if(validation is not null)return BadRequest(new{message=validation});return await repository.Update(node,ct)?NoContent():NotFound(); }
    [HttpDelete("{id:guid}"), Authorize(Policy="Admin")] public async Task<IActionResult> Delete(Guid id,CancellationToken ct) { try{return await repository.Delete(id,ct)?NoContent():NotFound();}catch(InvalidOperationException ex){return Conflict(new {message=ex.Message});} }
    [HttpPut("{id:guid}/position"), Authorize(Policy="Admin")] public async Task<IActionResult> UpdatePosition(Guid id,PositionRequest request,CancellationToken ct) => await repository.UpdatePosition(id,request.X,request.Y,ct)?NoContent():NotFound();
    private async Task<string?> ValidateNode(InfrastructureNode node,Guid? existingId,CancellationToken ct)
    {
        if(!IconKeys.Contains(node.IconKey,StringComparer.Ordinal))return "Select an icon from the supported icon list.";
        var type=await db.QuerySingleOrDefaultAsync<string>(new CommandDefinition("SELECT TypeKey FROM dbo.AssetTypes WHERE TypeKey=@key AND IsActive=1",new{key=node.NodeType},cancellationToken:ct));
        if(type is null)return "Select an active asset type.";
        try{using var json=System.Text.Json.JsonDocument.Parse(node.CustomPropertiesJson);if(json.RootElement.ValueKind!=System.Text.Json.JsonValueKind.Object)return "Custom properties must be a JSON object.";}catch(System.Text.Json.JsonException){return "Custom properties must be valid JSON.";}
        if(node.ParentId.HasValue)
        {
            if(existingId==node.ParentId)return "An asset cannot be its own parent.";
            var parent=await db.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.InfrastructureNodes WHERE Id=@parentId AND BranchId=@branchId",new{parentId=node.ParentId,branchId=node.BranchId},cancellationToken:ct));
            if(parent==0)return "Parent asset must exist in the same branch.";
            if(existingId.HasValue){var cycle=await db.ExecuteScalarAsync<int>(new CommandDefinition("WITH descendants AS (SELECT Id FROM dbo.InfrastructureNodes WHERE ParentId=@id UNION ALL SELECT n.Id FROM dbo.InfrastructureNodes n JOIN descendants d ON n.ParentId=d.Id) SELECT COUNT(1) FROM descendants WHERE Id=@parentId OPTION(MAXRECURSION 32767)",new{id=existingId.Value,parentId=node.ParentId},cancellationToken:ct));if(cycle>0)return "An asset cannot be moved under one of its descendants.";}
        }
        var definitions=(await db.QueryAsync<(string PropertyKey,string DataType,bool IsRequired)>(new CommandDefinition("SELECT p.PropertyKey,p.DataType,atp.IsRequired FROM dbo.AssetTypeProperties atp JOIN dbo.PropertyDefinitions p ON p.Id=atp.PropertyDefinitionId WHERE atp.AssetTypeId=(SELECT Id FROM dbo.AssetTypes WHERE TypeKey=@key) AND p.IsActive=1",new{key=node.NodeType},cancellationToken:ct))).AsList();
        using var values=System.Text.Json.JsonDocument.Parse(node.CustomPropertiesJson);var supplied=values.RootElement.EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value,StringComparer.OrdinalIgnoreCase);
        foreach(var definition in definitions){if(!supplied.TryGetValue(definition.PropertyKey,out var value)){if(definition.IsRequired&&definition.DataType!="Password")return $"{definition.PropertyKey} is required for this asset type.";continue;}var valid=definition.DataType switch{"Text"=>value.ValueKind is System.Text.Json.JsonValueKind.String or System.Text.Json.JsonValueKind.Null,"Number"=>value.ValueKind==System.Text.Json.JsonValueKind.Number,"Boolean"=>value.ValueKind is System.Text.Json.JsonValueKind.True or System.Text.Json.JsonValueKind.False,"Date"=>value.ValueKind==System.Text.Json.JsonValueKind.String&&DateTimeOffset.TryParse(value.GetString(),out _),"IP"=>value.ValueKind==System.Text.Json.JsonValueKind.String&&System.Net.IPAddress.TryParse(value.GetString(),out _),"Url"=>value.ValueKind==System.Text.Json.JsonValueKind.String&&Uri.TryCreate(value.GetString(),UriKind.Absolute,out _),"Password"=>value.ValueKind==System.Text.Json.JsonValueKind.String&&IsValidEncryptedPassword(value.GetString()),_=>false};if(!valid)return $"{definition.PropertyKey} has an invalid value; expected {definition.DataType}.";}
        return null;
    }
    private static readonly string[] IconKeys=["server","network","switch","router","shield","camera","database","building","door","rack","cloud","monitor","printer","phone","wifi","box","cpu","globe","antenna","cable","storage","thermometer","lightbulb","factory","map-pin","circle","square","triangle","hexagon","shape"];
}
public sealed record PositionRequest(decimal X,decimal Y);

[ApiController, Route("api/racks"), Authorize]
public sealed class RacksController(IDbConnection db) : ControllerBase
{
    [HttpGet] public async Task<IActionResult> List(CancellationToken ct) { const string sql="SELECT r.RackId AS Id,n.NameFa,n.NameEn,r.TotalUnits,r.RackType FROM dbo.Racks r JOIN dbo.InfrastructureNodes n ON n.Id=r.RackId ORDER BY n.NameEn,n.NameFa"; return Ok((await db.QueryAsync(new CommandDefinition(sql,cancellationToken:ct))).AsList()); }
    [HttpGet("{rackId:guid}")] public async Task<IActionResult> Get(Guid rackId,CancellationToken ct) { var rack=await db.QuerySingleOrDefaultAsync("SELECT r.RackId AS Id,n.NameFa,n.NameEn,r.TotalUnits,r.RackType FROM dbo.Racks r JOIN dbo.InfrastructureNodes n ON n.Id=r.RackId WHERE r.RackId=@rackId",new {rackId}); if(rack is null) return NotFound(); const string sql="SELECT a.DeviceId AS Id,a.StartUnit,a.UnitSpan,a.Face,n.NodeType,n.NameFa,n.NameEn,n.IpAddress FROM dbo.RackAllocations a JOIN dbo.InfrastructureNodes n ON n.Id=a.DeviceId WHERE a.RackId=@rackId ORDER BY a.Face,a.StartUnit"; var allocations=await db.QueryAsync(new CommandDefinition(sql,new {rackId},cancellationToken:ct)); return Ok(new {Rack=rack,Allocations=allocations}); }
    [HttpPost("{rackId:guid}/allocations"), Authorize(Policy="Admin")]
    public async Task<IActionResult> Allocate(Guid rackId,RackAllocationRequest request,CancellationToken ct)
    {
        if(request.StartUnit<1||request.UnitSpan<1||request.Face is not ("Front" or "Rear")) return BadRequest(new {message="Unit, span, or rack face is invalid."});
        if(db.State!=ConnectionState.Open) await ((System.Data.Common.DbConnection)db).OpenAsync(ct);
        using var tx=db.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var total=await db.QuerySingleOrDefaultAsync<short?>(new CommandDefinition("SELECT TotalUnits FROM dbo.Racks WITH (UPDLOCK,HOLDLOCK) WHERE RackId=@rackId",new {rackId},tx,cancellationToken:ct));
            if(!total.HasValue){tx.Rollback();return NotFound(new {message="Rack was not found."});}
            if(request.StartUnit+request.UnitSpan-1>total.Value){tx.Rollback();return BadRequest(new {message="The allocation exceeds the rack height."});}
            var deviceExists=await db.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.InfrastructureNodes WHERE Id=@DeviceId AND NodeType<>'Rack'",new {request.DeviceId},tx,cancellationToken:ct));
            if(deviceExists==0){tx.Rollback();return NotFound(new {message="Device was not found."});}
            var overlap=await db.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.RackAllocations WITH (UPDLOCK,HOLDLOCK) WHERE RackId=@rackId AND Face=@Face AND DeviceId<>@DeviceId AND StartUnit<@EndUnit AND @StartUnit<StartUnit+UnitSpan",new {rackId,request.Face,request.DeviceId,request.StartUnit,EndUnit=request.StartUnit+request.UnitSpan},tx,cancellationToken:ct));
            if(overlap>0){tx.Rollback();return Conflict(new {message="Those rack units are already occupied on this face."});}
            await db.ExecuteAsync(new CommandDefinition("IF EXISTS(SELECT 1 FROM dbo.RackAllocations WHERE DeviceId=@DeviceId) UPDATE dbo.RackAllocations SET RackId=@rackId,StartUnit=@StartUnit,UnitSpan=@UnitSpan,Face=@Face WHERE DeviceId=@DeviceId ELSE INSERT dbo.RackAllocations(DeviceId,RackId,StartUnit,UnitSpan,Face) VALUES(@DeviceId,@rackId,@StartUnit,@UnitSpan,@Face)",new {rackId,request.DeviceId,request.StartUnit,request.UnitSpan,request.Face},tx,cancellationToken:ct));
            tx.Commit();return Ok(new {message="Rack allocation saved."});
        }
        catch{tx.Rollback();throw;}
    }
    [HttpDelete("{rackId:guid}/allocations/{deviceId:guid}"), Authorize(Policy="Admin")]
    public async Task<IActionResult> Unallocate(Guid rackId,Guid deviceId,CancellationToken ct){var count=await db.ExecuteAsync(new CommandDefinition("DELETE dbo.RackAllocations WHERE RackId=@rackId AND DeviceId=@deviceId",new {rackId,deviceId},cancellationToken:ct));return count==0?NotFound():NoContent();}
}
public sealed record RackAllocationRequest(Guid DeviceId,short StartUnit,short UnitSpan,string Face="Front");

[ApiController, Route("api/dynamic-lists"), Authorize]
public sealed class DynamicListsController(IDynamicListRepository repository, IDbConnection db) : ControllerBase
{
    [HttpGet] public Task<IReadOnlyList<DynamicList>> Get(CancellationToken ct) => repository.GetLists(ct);
    [HttpGet("{id:guid}/rows")] public Task<IReadOnlyList<DynamicListRow>> Rows(Guid id,CancellationToken ct) => repository.GetRows(id,ct);
    [HttpPost, Authorize(Policy="Admin")]
    public async Task<IActionResult> Create(ListWriteRequest request,CancellationToken ct) { if(!ValidColumns(request.ColumnsDefinitionJson)) return BadRequest(new {message="Columns must be a JSON array with unique keys and localized headers."}); if(string.IsNullOrWhiteSpace(request.Title)||request.Title.Length>200)return BadRequest(new {message="Title is required and must be at most 200 characters."}); var id=Guid.NewGuid(); await db.ExecuteAsync(new CommandDefinition("INSERT dbo.DynamicCustomLists(Id,Title,Description,ColumnsDefinitionJson) VALUES(@Id,@Title,@Description,@ColumnsDefinitionJson)",new {Id=id,request.Title,request.Description,request.ColumnsDefinitionJson},cancellationToken:ct)); return Created($"/api/dynamic-lists/{id}",new {id}); }
    [HttpPut("{id:guid}"), Authorize(Policy="Admin")]
    public async Task<IActionResult> Update(Guid id,ListWriteRequest request,CancellationToken ct) { if(!ValidColumns(request.ColumnsDefinitionJson))return BadRequest(new {message="Columns must be a JSON array with unique keys and localized headers."}); if(string.IsNullOrWhiteSpace(request.Title)||request.Title.Length>200)return BadRequest(new {message="Title is required and must be at most 200 characters."}); return await db.ExecuteAsync(new CommandDefinition("UPDATE dbo.DynamicCustomLists SET Title=@Title,Description=@Description,ColumnsDefinitionJson=@ColumnsDefinitionJson WHERE Id=@Id",new {Id=id,request.Title,request.Description,request.ColumnsDefinitionJson},cancellationToken:ct))>0?NoContent():NotFound(); }
    [HttpDelete("{id:guid}"), Authorize(Policy="Admin")]
    public async Task<IActionResult> Delete(Guid id,CancellationToken ct) => await db.ExecuteAsync(new CommandDefinition("DELETE dbo.DynamicCustomLists WHERE Id=@id",new {id},cancellationToken:ct))>0?NoContent():NotFound();
    [HttpPost("{id:guid}/rows"), Authorize(Policy="Admin")]
    public async Task<IActionResult> CreateRow(Guid id,ListRowWriteRequest request,CancellationToken ct) { if(!ValidJsonObject(request.RowDataJson))return BadRequest(new {message="RowDataJson must be a valid JSON object."}); if(await db.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.DynamicCustomLists WHERE Id=@id",new {id},cancellationToken:ct))==0)return NotFound(); var rowId=Guid.NewGuid(); await db.ExecuteAsync(new CommandDefinition("INSERT dbo.DynamicListRows(Id,ListId,ParentNodeId,RowDataJson,SortOrder) VALUES(@Id,@id,@ParentNodeId,@RowDataJson,@SortOrder)",new {Id=rowId,id,request.ParentNodeId,request.RowDataJson,request.SortOrder},cancellationToken:ct)); return Created($"/api/dynamic-lists/{id}/rows/{rowId}",new {id=rowId}); }
    [HttpPut("{id:guid}/rows/{rowId:guid}"), Authorize(Policy="Admin")]
    public async Task<IActionResult> UpdateRow(Guid id,Guid rowId,ListRowWriteRequest request,CancellationToken ct) { if(!ValidJsonObject(request.RowDataJson))return BadRequest(new {message="RowDataJson must be a valid JSON object."}); return await db.ExecuteAsync(new CommandDefinition("UPDATE dbo.DynamicListRows SET ParentNodeId=@ParentNodeId,RowDataJson=@RowDataJson,SortOrder=@SortOrder,UpdatedAtUtc=SYSUTCDATETIME() WHERE Id=@rowId AND ListId=@id",new {id,rowId,request.ParentNodeId,request.RowDataJson,request.SortOrder},cancellationToken:ct))>0?NoContent():NotFound(); }
    [HttpDelete("{id:guid}/rows/{rowId:guid}"), Authorize(Policy="Admin")]
    public async Task<IActionResult> DeleteRow(Guid id,Guid rowId,CancellationToken ct) => await db.ExecuteAsync(new CommandDefinition("DELETE dbo.DynamicListRows WHERE Id=@rowId AND ListId=@id",new {id,rowId},cancellationToken:ct))>0?NoContent():NotFound();
    private static bool ValidJsonObject(string json) { try { using var doc=System.Text.Json.JsonDocument.Parse(json); return doc.RootElement.ValueKind==System.Text.Json.JsonValueKind.Object; } catch(System.Text.Json.JsonException) { return false; } }
    private static bool ValidColumns(string json) { try { using var doc=System.Text.Json.JsonDocument.Parse(json); if(doc.RootElement.ValueKind!=System.Text.Json.JsonValueKind.Array||doc.RootElement.GetArrayLength()==0)return false; var keys=new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach(var c in doc.RootElement.EnumerateArray()) if(!c.TryGetProperty("key",out var k)||string.IsNullOrWhiteSpace(k.GetString())||!keys.Add(k.GetString()!)||!c.TryGetProperty("headerNameEn",out var en)||string.IsNullOrWhiteSpace(en.GetString())||!c.TryGetProperty("headerNameFa",out var fa)||string.IsNullOrWhiteSpace(fa.GetString()))return false; return true; } catch(System.Text.Json.JsonException) { return false; } }
}
public sealed record ListWriteRequest(string Title,string? Description,string ColumnsDefinitionJson);
public sealed record ListRowWriteRequest(Guid? ParentNodeId,string RowDataJson,int SortOrder=0);

[ApiController, Route("api/export"), Authorize]
public sealed class ExportController(IInfrastructureRepository nodes, IDynamicListRepository lists, IExcelExportService excel) : ControllerBase
{
    [HttpGet("inventory")] public async Task<IActionResult> Inventory(Guid branchId,CancellationToken ct) => File(excel.Create(await nodes.GetByBranch(branchId,ct),"Infrastructure"),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","infrastructure.xlsx");
    [HttpGet("lists/{id:guid}")] public async Task<IActionResult> List(Guid id,CancellationToken ct) { var list=(await lists.GetLists(ct)).FirstOrDefault(x=>x.Id==id); if(list is null) return NotFound(); return File(excel.Create(await lists.GetRows(id,ct),"List"),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",$"list-{id:N}.xlsx"); }
}
