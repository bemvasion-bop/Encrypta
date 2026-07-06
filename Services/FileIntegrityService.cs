using System.Security.Cryptography;

namespace SecureFileEncryption.API.Services;

public class FileIntegrityService
{
    public async Task<string> ComputeSha256Async(string path)
    {
        await using var stream = File.OpenRead(path);
        using var sha256 = SHA256.Create();
        var hash = await sha256.ComputeHashAsync(stream);
        return Convert.ToHexString(hash);
    }
}
