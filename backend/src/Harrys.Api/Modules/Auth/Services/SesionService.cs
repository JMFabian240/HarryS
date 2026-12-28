using Harrys.Api.Common.Security;
using Harrys.Api.Data;
using Harrys.Api.Modules.Auth.Entities;
using Microsoft.EntityFrameworkCore;

namespace Harrys.Api.Modules.Auth.Services;

/// <summary>
/// DB-backed session lifecycle adhering to PS-02, PS-03, and PS-04.
/// </summary>
public sealed class SesionService(HarrysDbContext db, TimeProvider timeProvider) : ISesionService
{
    public const int ClienteMaxActiveSessions = 5;
    public const int AdminMaxActiveSessions = 2;

    public static readonly TimeSpan ClienteSlidingTimeout = TimeSpan.FromDays(7);
    public static readonly TimeSpan ClienteAbsoluteTimeout = TimeSpan.FromDays(30);
    public static readonly TimeSpan AdminSlidingTimeout = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan AdminAbsoluteTimeout = TimeSpan.FromHours(12);

    private static readonly TimeSpan ClienteSlideThreshold = TimeSpan.FromHours(1);
    private static readonly TimeSpan AdminSlideThreshold = TimeSpan.FromMinutes(1);

    public async Task<CreatedSessionResult> CreateSessionAsync(
        long cuentaAccesoId,
        string rol,
        CancellationToken ct = default)
    {
        var ownsTransaction = db.Database.CurrentTransaction is null;
        var tx = ownsTransaction ? await db.Database.BeginTransactionAsync(ct) : null;
        var committed = false;

        try
        {
            await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);

            // Serialize session creation per account and read the authoritative role from DB (never trust caller).
            var dbRole = await db.Database.SqlQueryRaw<string>(
                    """
                    SELECT u.rol AS "Value"
                    FROM cuenta_acceso c
                    INNER JOIN usuario u ON u.id = c.usuario_id
                    WHERE c.id = {0}
                    FOR UPDATE OF c
                    """,
                    cuentaAccesoId)
                .SingleOrDefaultAsync(ct)
                ?? throw new InvalidOperationException($"CuentaAcceso {cuentaAccesoId} no encontrada al crear sesión.");

            var isAdmin = string.Equals(dbRole, "ADMIN", StringComparison.OrdinalIgnoreCase);
            var maxActive = isAdmin ? AdminMaxActiveSessions : ClienteMaxActiveSessions;
            var slidingTimeout = isAdmin ? AdminSlidingTimeout : ClienteSlidingTimeout;
            var absoluteTimeout = isAdmin ? AdminAbsoluteTimeout : ClienteAbsoluteTimeout;
            var now = timeProvider.GetUtcNow();

            var activeSessions = await db.SesionesUsuario
                .Where(s => s.CuentaAccesoId == cuentaAccesoId && s.RevocadoEn == null && s.ExpiraEn > now)
                .OrderBy(s => s.CreadoEn)
                .ThenBy(s => s.Id)
                .ToListAsync(ct);

            var excess = activeSessions.Count - (maxActive - 1);
            for (var i = 0; i < excess && i < activeSessions.Count; i++)
            {
                activeSessions[i].RevocadoEn = now;
            }

            var rawToken = TokenCryptoHelper.GenerateUrlSafeToken(32);
            var tokenHash = TokenCryptoHelper.ComputeSha256Hex(rawToken);
            var session = new SesionUsuario
            {
                CuentaAccesoId = cuentaAccesoId,
                TokenHash = tokenHash,
                ExpiraEn = now.Add(slidingTimeout),
                CreadoEn = now,
            };

            db.SesionesUsuario.Add(session);
            await db.SaveChangesAsync(ct);

            if (tx is not null)
            {
                await tx.CommitAsync(ct);
                committed = true;
            }

            return new CreatedSessionResult(rawToken, session, now.Add(absoluteTimeout));
        }
        finally
        {
            if (tx is not null)
            {
                await tx.DisposeAsync();
                if (!committed)
                {
                    db.ChangeTracker.Clear();
                }
            }
        }
    }

    public Task<ValidatedSessionResult?> ValidateAndSlideSessionAsync(
        string rawToken,
        CancellationToken ct = default) =>
        ValidateSessionAsync(rawToken, allowSlide: true, ct);

    public async Task<ValidatedSessionResult?> ValidateSessionAsync(
        string rawToken,
        bool allowSlide,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return null;
        }

        var now = timeProvider.GetUtcNow();
        var tokenHash = TokenCryptoHelper.ComputeSha256Hex(rawToken);

        var session = await db.SesionesUsuario
            .AsNoTracking()
            .Include(s => s.CuentaAcceso)
                .ThenInclude(c => c.Usuario)
            .Include(s => s.CuentaAcceso)
                .ThenInclude(c => c.CredencialTotp)
            .FirstOrDefaultAsync(s => s.TokenHash == tokenHash, ct);

        if (session is null || session.RevocadoEn is not null || session.ExpiraEn <= now)
        {
            return null;
        }

        var cuenta = session.CuentaAcceso;
        var usuario = cuenta.Usuario;
        if (!usuario.Activo || !cuenta.CorreoVerificado)
        {
            return null;
        }

        var isAdmin = string.Equals(usuario.Rol, "ADMIN", StringComparison.OrdinalIgnoreCase);
        var absoluteTimeout = isAdmin ? AdminAbsoluteTimeout : ClienteAbsoluteTimeout;

        var absoluteLimit = session.CreadoEn.Add(absoluteTimeout);
        if (absoluteLimit <= now)
        {
            await db.SesionesUsuario
                .Where(s => s.Id == session.Id && s.RevocadoEn == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.RevocadoEn, now), ct);
            return null;
        }

        var validated = new ValidatedSessionResult(
            session.Id,
            usuario.Id,
            cuenta.Id,
            usuario.Rol,
            cuenta.DebeCambiarPassword,
            cuenta.CredencialTotp?.TotpActivo ?? false,
            session.ExpiraEn,
            session.CreadoEn);

        if (!allowSlide)
        {
            return validated;
        }

        var slidingTimeout = isAdmin ? AdminSlidingTimeout : ClienteSlidingTimeout;
        var slideThreshold = isAdmin ? AdminSlideThreshold : ClienteSlideThreshold;
        var desiredExpiry = now.Add(slidingTimeout);
        if (desiredExpiry > absoluteLimit)
        {
            desiredExpiry = absoluteLimit;
        }

        if (desiredExpiry - session.ExpiraEn >= slideThreshold)
        {
            var updated = await db.SesionesUsuario
                .Where(s => s.Id == session.Id && s.RevocadoEn == null && s.ExpiraEn > now)
                .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.ExpiraEn, desiredExpiry), ct);

            if (updated == 0)
            {
                return null;
            }

            return validated with { ExpiraEn = desiredExpiry };
        }

        return validated;
    }

    public async Task<bool> TrySlideSessionAsync(
        ValidatedSessionResult session,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(session);

        var now = timeProvider.GetUtcNow();
        var isAdmin = string.Equals(session.Rol, "ADMIN", StringComparison.OrdinalIgnoreCase);
        var slidingTimeout = isAdmin ? AdminSlidingTimeout : ClienteSlidingTimeout;
        var absoluteTimeout = isAdmin ? AdminAbsoluteTimeout : ClienteAbsoluteTimeout;
        var slideThreshold = isAdmin ? AdminSlideThreshold : ClienteSlideThreshold;

        var absoluteLimit = session.CreadoEn.Add(absoluteTimeout);
        if (absoluteLimit <= now)
        {
            await db.SesionesUsuario
                .Where(s => s.Id == session.SesionId && s.RevocadoEn == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.RevocadoEn, now), ct);
            return false;
        }

        var desiredExpiry = now.Add(slidingTimeout);
        if (desiredExpiry > absoluteLimit)
        {
            desiredExpiry = absoluteLimit;
        }

        if (desiredExpiry - session.ExpiraEn < slideThreshold)
        {
            return true;
        }

        var updated = await db.SesionesUsuario
            .Where(s => s.Id == session.SesionId && s.RevocadoEn == null && s.ExpiraEn > now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.ExpiraEn, desiredExpiry), ct);

        return updated > 0;
    }

    public async Task<bool> RevokeSessionByTokenAsync(string rawToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return false;
        }

        var now = timeProvider.GetUtcNow();
        var tokenHash = TokenCryptoHelper.ComputeSha256Hex(rawToken);
        var updated = await db.SesionesUsuario
            .Where(s => s.TokenHash == tokenHash && s.RevocadoEn == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.RevocadoEn, now), ct);

        return updated > 0;
    }

    public Task<int> RevokeAllForAccountAsync(long cuentaAccesoId, CancellationToken ct = default)
    {
        var now = timeProvider.GetUtcNow();
        return db.SesionesUsuario
            .Where(s => s.CuentaAccesoId == cuentaAccesoId && s.RevocadoEn == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.RevocadoEn, now), ct);
    }
}
