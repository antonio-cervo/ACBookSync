using System.Security.Cryptography;
using System.Text;

namespace ACBookSync.Core.Security;

/// <summary>
/// Calcola e verifica l'hash SHA-256 dei token bearer. Il token in chiaro non viene
/// mai persistito: solo questo hash finisce sul DB.
/// </summary>
public static class TokenHasher
{
    public static string Hash(string plainTextToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(plainTextToken));
        return Convert.ToBase64String(bytes);
    }

    /// <summary>Confronto in tempo costante per evitare timing attack sull'hash.</summary>
    public static bool Matches(string plainTextToken, string storedHash)
    {
        var computed = Hash(plainTextToken);
        var computedBytes = Encoding.UTF8.GetBytes(computed);
        var storedBytes = Encoding.UTF8.GetBytes(storedHash);

        if (computedBytes.Length != storedBytes.Length)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(computedBytes, storedBytes);
    }
}
