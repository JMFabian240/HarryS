using System.Globalization;
using System.Security.Claims;

namespace Harrys.Api.Common.Security;

public static class ClaimsPrincipalExtensions
{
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
