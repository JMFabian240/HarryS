using Harrys.Api.Modules.Notifications.Entities;
using Harrys.Api.Modules.Notifications.Models;

namespace Harrys.Api.Modules.Notifications.Services;

public interface INotificationOutboxService
{
    EmailOutbox EncolarCorreo(EncolarCorreoEntrada entrada);

    AvisoInApp CrearAvisoInApp(CrearAvisoInAppEntrada entrada);

    /// <summary>
    /// Verifies that anonymous registration OTP flows have not reached the 40% daily cap (PS-34).
    /// Callers MUST invoke this inside the same database transaction as <see cref="EncolarCorreo"/>
    /// and <c>SaveChangesAsync</c> so the advisory lock serializes check-then-enqueue atomically.
    /// </summary>
    Task<bool> VerificarCapacidadAnonimaAsync(CancellationToken ct = default);
}
