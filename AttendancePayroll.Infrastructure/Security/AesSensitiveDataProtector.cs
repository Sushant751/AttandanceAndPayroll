using System.Security.Cryptography;
using System.Text;
using AttendancePayroll.Application.Interfaces;

namespace AttendancePayroll.Infrastructure.Security;

/// <summary>
/// Authenticated AES-256-GCM encryption for sensitive employee identity, bank account, and device credentials.
/// Uses a persistent 256-bit key stored in LocalApplicationData (outside source control and database).
/// </summary>
public sealed class AesSensitiveDataProtector : ISensitiveDataProtector
{
    private const string Prefix = "ENC:V1:";
    private readonly byte[] _key;

    public AesSensitiveDataProtector()
    {
        _key = LoadOrCreateKey();
    }

    public string? Protect(string? plaintext)
    {
        if (string.IsNullOrWhiteSpace(plaintext))
            return null;

        var trimmed = plaintext.Trim();
        if (trimmed.StartsWith(Prefix, StringComparison.Ordinal))
            return trimmed;

        var plainBytes = Encoding.UTF8.GetBytes(trimmed);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var cipherBytes = new byte[plainBytes.Length];
        var tag = new byte[16];

        using var aes = new AesGcm(_key, 16);
        aes.Encrypt(nonce, plainBytes, cipherBytes, tag);

        var payload = new byte[nonce.Length + tag.Length + cipherBytes.Length];
        Buffer.BlockCopy(nonce, 0, payload, 0, nonce.Length);
        Buffer.BlockCopy(tag, 0, payload, nonce.Length, tag.Length);
        Buffer.BlockCopy(cipherBytes, 0, payload, nonce.Length + tag.Length, cipherBytes.Length);

        return Prefix + Convert.ToBase64String(payload);
    }

    public string? Unprotect(string? ciphertext)
    {
        if (string.IsNullOrWhiteSpace(ciphertext))
            return null;

        if (!ciphertext.StartsWith(Prefix, StringComparison.Ordinal))
            return ciphertext;

        try
        {
            var payload = Convert.FromBase64String(ciphertext[Prefix.Length..]);
            if (payload.Length < 28) return null;

            var nonce = payload[..12];
            var tag = payload[12..28];
            var cipherBytes = payload[28..];
            var plainBytes = new byte[cipherBytes.Length];

            using var aes = new AesGcm(_key, 16);
            aes.Decrypt(nonce, cipherBytes, tag, plainBytes);
            return Encoding.UTF8.GetString(plainBytes);
        }
        catch
        {
            return null;
        }
    }

    public string Mask(string? value, int visibleTail = 4)
    {
        if (string.IsNullOrWhiteSpace(value)) return "—";
        var plain = value.StartsWith(Prefix, StringComparison.Ordinal) ? Unprotect(value) : value;
        if (string.IsNullOrWhiteSpace(plain)) return "****";
        if (plain.Length <= visibleTail) return new string('*', plain.Length);
        return new string('*', plain.Length - visibleTail) + plain[^visibleTail..];
    }

    private static byte[] LoadOrCreateKey()
    {
        var keyDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AttendancePayroll",
            "Keys");
        Directory.CreateDirectory(keyDir);

        var keyFile = Path.Combine(keyDir, "dataprotection.key");
        if (File.Exists(keyFile))
        {
            var existing = File.ReadAllBytes(keyFile);
            if (existing.Length == 32) return existing;
        }

        var key = RandomNumberGenerator.GetBytes(32);
        File.WriteAllBytes(keyFile, key);
        return key;
    }
}
