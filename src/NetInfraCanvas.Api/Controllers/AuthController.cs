using System.Data;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

namespace NetInfraCanvas.Api.Controllers;

public sealed record BootstrapRequest(string SetupKey, string Username, string Password);
public sealed record LoginRequest(string Username, string Password);
public sealed record LoginResponse(string AccessToken, DateTime ExpiresAtUtc, string Username, string Role, bool CanViewPasswords);

[ApiController, Route("api/auth")]
public sealed class AuthController(IDbConnection db, IConfiguration configuration) : ControllerBase
{
    private const int Iterations = 310_000;

    [AllowAnonymous, HttpPost("bootstrap")]
    public async Task<IActionResult> Bootstrap(BootstrapRequest request, CancellationToken ct)
    {
        var setupKey = configuration["Bootstrap:SetupKey"];
        if (string.IsNullOrWhiteSpace(setupKey)) return NotFound();
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(setupKey), Encoding.UTF8.GetBytes(request.SetupKey ?? string.Empty))) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request.Username) || request.Username.Length > 100 || string.IsNullOrEmpty(request.Password) || request.Password.Length < 12 || request.Password.Length > 256)
            return BadRequest(new { message = "Username is required (up to 100 characters); password must be 12–256 characters." });

        if (db.State != ConnectionState.Open) await ((System.Data.Common.DbConnection)db).OpenAsync(ct);
        using var tx = db.BeginTransaction(IsolationLevel.Serializable);
        var users = await db.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.Users WITH (UPDLOCK,HOLDLOCK)", transaction: tx, cancellationToken: ct));
        if (users != 0) { tx.Rollback(); return Conflict(new { message = "Initial setup has already been completed." }); }
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(request.Password, salt, Iterations, HashAlgorithmName.SHA256, 32);
        var id = Guid.NewGuid();
        await db.ExecuteAsync(new CommandDefinition("INSERT dbo.Users(Id,Username,PasswordHash,Salt,Role,CanViewPasswords,IsActive) VALUES(@Id,@Username,@Hash,@Salt,'Admin',1,1)", new { Id=id, Username=request.Username.Trim(), Hash=Convert.ToBase64String(hash), Salt=Convert.ToBase64String(salt) }, tx, cancellationToken:ct));
        tx.Commit();
        return Created("/api/auth/login", new { id, username=request.Username.Trim(), role="Admin" });
    }

    [AllowAnonymous, HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var user = await db.QuerySingleOrDefaultAsync<UserRow>(new CommandDefinition("SELECT Id,Username,PasswordHash,Salt,Role,CanViewPasswords,IsActive FROM dbo.Users WHERE Username=@Username", new { Username=request.Username.Trim() }, cancellationToken:ct));
        if (user is null || !user.IsActive || !Verify(request.Password, user.PasswordHash, user.Salt)) return Unauthorized(new { message="Invalid username or password." });
        var issuer=configuration["Jwt:Issuer"]!; var audience=configuration["Jwt:Audience"]!;
        var key=new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:SigningKey"]!));
        var expires=DateTime.UtcNow.AddHours(8);
        var claims=new List<Claim>{new(ClaimTypes.NameIdentifier,user.Id.ToString()),new(ClaimTypes.Name,user.Username),new(ClaimTypes.Role,user.Role),new("can_view_passwords",user.CanViewPasswords?"true":"false")};
        var token=new JwtSecurityToken(issuer,audience,claims,DateTime.UtcNow,expires,new SigningCredentials(key,SecurityAlgorithms.HmacSha256));
        return Ok(new LoginResponse(new JwtSecurityTokenHandler().WriteToken(token),expires,user.Username,user.Role,user.CanViewPasswords));
    }

    private static bool Verify(string password, string hashText, string saltText)
    {
        try { var salt=Convert.FromBase64String(saltText); var expected=Convert.FromBase64String(hashText); var actual=Rfc2898DeriveBytes.Pbkdf2(password,salt,Iterations,HashAlgorithmName.SHA256,expected.Length); return CryptographicOperations.FixedTimeEquals(actual,expected); }
        catch (FormatException) { return false; }
    }
    private sealed record UserRow(Guid Id,string Username,string PasswordHash,string Salt,string Role,bool CanViewPasswords,bool IsActive);
}
