using System.Text.Json;
using Harrys.Api.Modules.Configuracion.Models;

namespace Harrys.Api.Modules.Configuracion.Services;

public interface IConfiguracionService
{
    Task<ConfiguracionSistemaDto> ObtenerAsync(CancellationToken ct = default);

    Task<ConfiguracionSistemaDto> ActualizarAsync(JsonElement patchDocument, long usuarioId, CancellationToken ct = default);

    Task<ConfiguracionSistemaDto> RestablecerFabricaAsync(long usuarioId, CancellationToken ct = default);
}
