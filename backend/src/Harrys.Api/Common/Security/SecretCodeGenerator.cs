using System.Security.Cryptography;

namespace Harrys.Api.Common.Security;

public static class SecretCodeGenerator
{
    // Alphabet excludes ambiguous characters: 0, O, 1, I, L (PS-39).
    private const string UnambiguousAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public static string GenerateBootstrapCode(int length = 12)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(length, 1);

        Span<char> buffer = length <= 64 ? stackalloc char[length] : new char[length];
        for (var i = 0; i < length; i++)
        {
            buffer[i] = UnambiguousAlphabet[RandomNumberGenerator.GetInt32(UnambiguousAlphabet.Length)];
        }

        return new string(buffer);
    }
}
