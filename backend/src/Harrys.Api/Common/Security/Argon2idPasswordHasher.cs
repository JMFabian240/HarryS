using System.Security.Cryptography;
using System.Text;
using Isopoh.Cryptography.Argon2;

namespace Harrys.Api.Common.Security;

/// <summary>
/// Argon2id hasher complying with PS-05 (m=19456 KiB, t=2, p=1) and constant-time dummy verification (PS-08).
/// </summary>
public sealed class Argon2idPasswordHasher : IPasswordHasher
{
    public const int MemoryCostKiB = 19456;
    public const int TimeCost = 2;
    public const int Parallelism = 1;
    public const string CurrentPhcPrefix = "$argon2id$v=19$m=19456,t=2,p=1$";
    private const int SaltLengthBytes = 16;
    private const int HashLengthBytes = 32;

    private readonly string _dummyHash;

    public Argon2idPasswordHasher()
    {
        _dummyHash = ComputeHash(Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24)));
    }

    public string Hash(string secret)
    {
        ArgumentException.ThrowIfNullOrEmpty(secret);
        return ComputeHash(secret);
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

    public bool NeedsRehash(string? encodedHash)
    {
        if (string.IsNullOrWhiteSpace(encodedHash))
        {
            return true;
        }

        return !encodedHash.StartsWith(CurrentPhcPrefix, StringComparison.Ordinal);
    }

    public bool VerifyConstantTime(string secret, string? encodedHash)
    {
        var candidate = secret ?? string.Empty;

        if (string.IsNullOrEmpty(encodedHash))
        {
            _ = Argon2.Verify(_dummyHash, candidate);
            return false;
        }

        try
        {
            return Argon2.Verify(encodedHash, candidate);
        }
        catch (ArgumentException)
        {
            _ = Argon2.Verify(_dummyHash, candidate);
            return false;
        }
        catch (FormatException)
        {
            _ = Argon2.Verify(_dummyHash, candidate);
            return false;
        }
    }

    private static string ComputeHash(string secret)
    {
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
}
