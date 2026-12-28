using Harrys.Api.Modules.Notifications.Entities;
using Harrys.Api.Modules.Notifications.Models;

namespace Harrys.Api.Modules.Notifications.Services;

public interface INotificationOutboxService
{
    EmailOutbox EncolarCorreo(EncolarCorreoEntrada entrada);

    AvisoInApp CrearAvisoInApp(CrearAvisoInAppEntrada entrada);

    Task<bool> VerificarCapacidadAnonimaAsync(CancellationToken ct = default);
}
