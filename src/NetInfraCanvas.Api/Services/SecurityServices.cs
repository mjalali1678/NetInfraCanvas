using System.Security.Cryptography;

namespace NetInfraCanvas.Api.Services;

public interface IAesEncryptionService { string Encrypt(string plaintext); string Decrypt(string envelope); }
public sealed class AesEncryptionService : IAesEncryptionService
{
    private readonly byte[] _key;
    public AesEncryptionService(string base64Key) { _key = Convert.FromBase64String(base64Key); if (_key.Length != 32) throw new ArgumentException("AES-256 requires exactly 32 key bytes.", nameof(base64Key)); }
    public string Encrypt(string plaintext) { ArgumentNullException.ThrowIfNull(plaintext); var nonce = RandomNumberGenerator.GetBytes(12); var data = System.Text.Encoding.UTF8.GetBytes(plaintext); var cipher = new byte[data.Length]; var tag = new byte[16]; using var aes = new AesGcm(_key, 16); aes.Encrypt(nonce, data, cipher, tag); return $"v1.{Convert.ToBase64String(nonce)}.{Convert.ToBase64String(tag)}.{Convert.ToBase64String(cipher)}"; }
    public string Decrypt(string envelope) { var parts = envelope.Split('.'); if (parts.Length != 4 || parts[0] != "v1") throw new CryptographicException("Unsupported credential envelope."); var nonce=Convert.FromBase64String(parts[1]); var tag=Convert.FromBase64String(parts[2]); var cipher=Convert.FromBase64String(parts[3]); var clear=new byte[cipher.Length]; using var aes=new AesGcm(_key,16); aes.Decrypt(nonce,cipher,tag,clear); return System.Text.Encoding.UTF8.GetString(clear); }
}
