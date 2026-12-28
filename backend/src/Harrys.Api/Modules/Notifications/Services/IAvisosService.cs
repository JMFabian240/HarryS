using Harrys.Api.Modules.Notifications.Models;

namespace Harrys.Api.Modules.Notifications.Services;

public interface IAvisosService
{
    Task<IReadOnlyList<AvisoItemDto>> ListarAvisosAsync(long? currentUserId, CancellationToken ct = default);

    Task<AvisoItemDto?> MarcarAvisoLeidoAsync(long avisoId, long currentUserId, CancellationToken ct = default);

    Task<AvisoItemDto> CrearAvisoManualAsync(CrearAvisoManualRequest request, long adminUsuarioId, CancellationToken ct = default);

    Task<OutboxAdminResponseDto> ListarOutboxAdminAsync(
        int page,
        int pageSize,
        string? estado,
        string? prioridad,
        CancellationToken ct = default);
}
