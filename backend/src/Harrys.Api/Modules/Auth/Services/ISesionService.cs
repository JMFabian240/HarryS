using Harrys.Api.Modules.Auth.Entities;

namespace Harrys.Api.Modules.Auth.Services;

public sealed record CreatedSessionResult(string RawToken, SesionUsuario Session, DateTimeOffset AbsoluteExpiresAt);

public sealed record ValidatedSessionResult(
    long SesionId,
    long UsuarioId,
    long CuentaAccesoId,
    string Rol,
    bool DebeCambiarPassword,
    bool TotpActivo,
    DateTimeOffset ExpiraEn,
    DateTimeOffset CreadoEn);

public interface ISesionService
{
    Task<CreatedSessionResult> CreateSessionAsync(long cuentaAccesoId, string rol, CancellationToken ct = default);

    Task<ValidatedSessionResult?> ValidateAndSlideSessionAsync(string rawToken, CancellationToken ct = default);

    Task<ValidatedSessionResult?> ValidateSessionAsync(string rawToken, bool allowSlide, CancellationToken ct = default);

    Task<bool> TrySlideSessionAsync(ValidatedSessionResult session, CancellationToken ct = default);

    Task<bool> RevokeSessionByTokenAsync(string rawToken, CancellationToken ct = default);

    Task<int> RevokeAllForAccountAsync(long cuentaAccesoId, CancellationToken ct = default);
}
