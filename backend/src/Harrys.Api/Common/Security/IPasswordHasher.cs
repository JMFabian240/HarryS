namespace Harrys.Api.Common.Security;

public interface IPasswordHasher
{
    string Hash(string secret);

    bool Verify(string secret, string encodedHash);
}
