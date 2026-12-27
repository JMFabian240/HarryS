using System.Security.Cryptography;
using System.Text;
using Isopoh.Cryptography.Argon2;

namespace Harrys.Api.Common.Security;

/// <summary>
/// Argon2id hasher complying with PS-05 (m=19456 KiB, t=2, p=1).
/// </summary>
public sealed class Argon2idPasswordHasher : IPasswordHasher
{
    public const int MemoryCostKiB = 19456;
    public const int TimeCost = 2;
    public const int Parallelism = 1;
    private const int SaltLengthBytes = 16;
    private const int HashLengthBytes = 32;

    public string Hash(string secret)
    {
        ArgumentException.ThrowIfNullOrEmpty(secret);

        var config = new Argon2Config
        {
            Type = Argon2Type.HybridAddressing,
            Version = Argon2Version.Nineteen,
            MemoryCost = MemoryCostKiB,
            TimeCost = TimeCost,
            Lanes = Parallelism,
            Threads = Parallelism,
            HashLength = HashLengthBytes,
            Salt = RandomNumberGenerator.GetBytes(SaltLengthBytes),
            Password = Encoding.UTF8.GetBytes(secret),
            ClearPassword = true,
        };

        return Argon2.Hash(config);
    }

    public bool Verify(string secret, string encodedHash)
    {
        if (string.IsNullOrEmpty(secret) || string.IsNullOrEmpty(encodedHash))
        {
            return false;
        }

        try
        {
            return Argon2.Verify(encodedHash, secret);
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
