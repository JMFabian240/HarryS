namespace Harrys.Api.Modules.Auth.Services;

public interface IDnsMxValidator
{
    Task<bool> HasValidMailDomainAsync(string? email, CancellationToken ct = default);
}
