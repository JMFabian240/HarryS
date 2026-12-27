using Harrys.Api.Common.Security;
using Xunit;

namespace Harrys.Tests.Unit;

public sealed class Argon2idPasswordHasherTests
{
    [Fact]
    public void HashUsesPs05ParametersAndVerifiesRoundTrip()
    {
        var hasher = new Argon2idPasswordHasher();
        const string secret = "ClaveSeguraHarryS2026!";

        var hash = hasher.Hash(secret);

        Assert.StartsWith("$argon2id$v=19$m=19456,t=2,p=1$", hash, StringComparison.Ordinal);
        Assert.True(hasher.Verify(secret, hash));
        Assert.False(hasher.Verify("OtraClaveDistinta!", hash));
        Assert.False(hasher.Verify("", hash));
        Assert.False(hasher.Verify(secret, ""));
        Assert.False(hasher.Verify(secret, "not-a-valid-phc-hash"));
    }

    [Fact]
    public void HashGeneratesUniqueSaltsForIdenticalInput()
    {
        var hasher = new Argon2idPasswordHasher();
        const string secret = "MismaClaveParaSalUnica1234";

        var hash1 = hasher.Hash(secret);
        var hash2 = hasher.Hash(secret);

        Assert.NotEqual(hash1, hash2);
        Assert.True(hasher.Verify(secret, hash1));
        Assert.True(hasher.Verify(secret, hash2));
    }

    [Fact]
    public void SecretCodeGeneratorCreates12CharUnambiguousBootstrapCodes()
    {
        const string allowedAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

        var codes = Enumerable.Range(0, 50)
            .Select(_ => SecretCodeGenerator.GenerateBootstrapCode())
            .ToList();

        foreach (var code in codes)
        {
            Assert.Equal(12, code.Length);
            Assert.All(code, ch => Assert.Contains(ch, allowedAlphabet));
            Assert.DoesNotContain('0', code);
            Assert.DoesNotContain('O', code);
            Assert.DoesNotContain('1', code);
            Assert.DoesNotContain('I', code);
            Assert.DoesNotContain('L', code);
        }

        Assert.Equal(50, codes.Distinct(StringComparer.Ordinal).Count());
    }
}
