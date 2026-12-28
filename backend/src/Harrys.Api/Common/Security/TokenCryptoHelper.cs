using System.Security.Cryptography;
using System.Text;

namespace Harrys.Api.Common.Security;

/// <summary>
/// Cryptographic helpers for CSPRNG tokens and constant-time SHA-256 hash comparison (PS-02, PS-12, PS-42).
/// </summary>
public static class TokenCryptoHelper
{
    public static string GenerateUrlSafeToken(int numBytes = 32)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(numBytes, 16);

        var bytes = RandomNumberGenerator.GetBytes(numBytes);
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public static string ComputeSha256Hex(string input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexStringLower(bytes);
    }

    public static bool FixedTimeEqualsHex(string? a, string? b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
        {
            return false;
        }

        var bytesA = Encoding.ASCII.GetBytes(a.Trim().ToLowerInvariant());
        var bytesB = Encoding.ASCII.GetBytes(b.Trim().ToLowerInvariant());
        return bytesA.Length == bytesB.Length && CryptographicOperations.FixedTimeEquals(bytesA, bytesB);
    }
}
