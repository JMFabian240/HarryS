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

    public static string ComputeHmacSha256Hex(string input, ReadOnlySpan<byte> key)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (key.IsEmpty)
        {
            throw new ArgumentException("HMAC key must not be empty.", nameof(key));
        }

        var bytes = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(input));
        return Convert.ToHexStringLower(bytes);
    }

    public static bool FixedTimeEqualsHex(string? a, string? b)
    {
        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b))
        {
            return false;
        }

        var trimmedA = a.Trim();
        var trimmedB = b.Trim();
        if (trimmedA.Length == 0 ||
            trimmedA.Length % 2 != 0 ||
            trimmedB.Length == 0 ||
            trimmedB.Length % 2 != 0 ||
            !IsHexString(trimmedA) ||
            !IsHexString(trimmedB))
        {
            return false;
        }

        var bytesA = Encoding.UTF8.GetBytes(trimmedA.ToLowerInvariant());
        var bytesB = Encoding.UTF8.GetBytes(trimmedB.ToLowerInvariant());
        return bytesA.Length == bytesB.Length && CryptographicOperations.FixedTimeEquals(bytesA, bytesB);
    }

    private static bool IsHexString(string value)
    {
        foreach (var ch in value)
        {
            if (!Uri.IsHexDigit(ch))
            {
                return false;
            }
        }

        return true;
    }
}
