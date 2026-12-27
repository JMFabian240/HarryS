namespace Harrys.Api.Modules.Auditoria.Services;

public sealed record AuditoriaEntrada(
    long? UsuarioId,
    string? ActorSistema,
    string Accion,
    string Entidad,
    long? EntidadId,
    string Motivo,
    string? SnapshotJson = null);

public interface IAuditoriaService
{
    void Agregar(AuditoriaEntrada entrada);

    Task RegistrarAsync(AuditoriaEntrada entrada, CancellationToken ct = default);
}
