using System.Globalization;
using System.Security.Claims;
using Harrys.Api.Common.Errors;

namespace Harrys.Api.Common.Security;

public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// Evaluates PS-39 (<c>TOTP_REQUERIDO</c>) and PS-14 (<c>CAMBIO_PASSWORD_REQUERIDO</c>) restrictions
    /// for an authenticated principal (precedence: PS-39 &gt; PS-14). Returns <c>null</c> when unrestricted
    /// or unauthenticated.
    /// </summary>
    public static string? GetSessionRestrictionErrorCode(this ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        if (user.IsInRole("ADMIN"))
        {
            var totpClaim = user.FindFirstValue(HarrysClaimTypes.TotpActivo);
            if (!string.Equals(totpClaim, "true", StringComparison.OrdinalIgnoreCase))
            {
                return ErrorCodes.TotpRequerido;
            }
        }

        var mustChangeClaim = user.FindFirstValue(HarrysClaimTypes.DebeCambiarPassword);
        if (!string.Equals(mustChangeClaim, "false", StringComparison.OrdinalIgnoreCase))
        {
            return ErrorCodes.CambioPasswordRequerido;
        }

        return null;
    }

    public static bool TryGetUsuarioId(this ClaimsPrincipal? user, out long usuarioId)
    {
        usuarioId = 0;
        if (user?.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        var rawId = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
        return !string.IsNullOrEmpty(rawId)
            && long.TryParse(rawId, NumberStyles.None, CultureInfo.InvariantCulture, out usuarioId)
            && usuarioId > 0;
    }

    public static bool TryGetCuentaAccesoId(this ClaimsPrincipal? user, out long cuentaAccesoId)
    {
        cuentaAccesoId = 0;
        if (user?.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        var rawId = user.FindFirstValue(HarrysClaimTypes.CuentaAccesoId);
        return !string.IsNullOrEmpty(rawId)
            && long.TryParse(rawId, NumberStyles.None, CultureInfo.InvariantCulture, out cuentaAccesoId)
            && cuentaAccesoId > 0;
    }
}
