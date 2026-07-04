using System.Security.Cryptography;

namespace ACBookSync.Core.Security;

/// <summary>Genera token bearer casuali crittograficamente sicuri (256 bit).</summary>
public static class TokenGenerator
{
    public static string GenerateToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes)
            .Replace("+", "-")
            .Replace("/", "_")
            .TrimEnd('=');
    }
}
