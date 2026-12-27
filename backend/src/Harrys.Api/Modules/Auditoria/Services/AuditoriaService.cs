using System.Text.Json;
using Harrys.Api.Data;
using Harrys.Api.Modules.Auditoria.Entities;

namespace Harrys.Api.Modules.Auditoria.Services;

/// <summary>
/// Append-only audit writer for registro_auditoria (DATA-02).
/// Never exposes Update or Delete operations.
/// </summary>
public sealed class AuditoriaService(HarrysDbContext db, TimeProvider timeProvider) : IAuditoriaService
{
    public void Agregar(AuditoriaEntrada entrada)
    {
        ArgumentNullException.ThrowIfNull(entrada);

        var accion = RequireNonEmpty(entrada.Accion, 60, nameof(entrada.Accion));
        var entidad = RequireNonEmpty(entrada.Entidad, 60, nameof(entrada.Entidad));
        var motivo = RequireNonEmpty(entrada.Motivo, null, nameof(entrada.Motivo));

        if (entrada.UsuarioId is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(entrada), "usuario_id debe ser un entero positivo cuando se especifica.");
        }

        var hasUsuario = entrada.UsuarioId.HasValue;
        var actor = string.IsNullOrWhiteSpace(entrada.ActorSistema) ? null : entrada.ActorSistema.Trim();
        if (!hasUsuario && actor is null)
        {
            throw new ArgumentException("Se requiere usuario_id o actor_sistema para registrar auditoría.", nameof(entrada));
        }

        if (actor is { Length: > 80 })
        {
            throw new ArgumentException("actor_sistema excede el máximo de 80 caracteres.", nameof(entrada));
        }

        if (entrada.SnapshotJson is not null)
        {
            using var _ = JsonDocument.Parse(entrada.SnapshotJson);
        }

        db.RegistrosAuditoria.Add(new RegistroAuditoria
        {
            UsuarioId = hasUsuario ? entrada.UsuarioId : null,
            ActorSistema = actor,
            Accion = accion,
            Entidad = entidad,
            EntidadId = entrada.EntidadId,
            Motivo = motivo,
            SnapshotJson = entrada.SnapshotJson,
            CreadoEn = timeProvider.GetUtcNow(),
        });
    }

    public async Task RegistrarAsync(AuditoriaEntrada entrada, CancellationToken ct = default)
    {
        Agregar(entrada);
        await db.SaveChangesAsync(ct);
    }

    private static string RequireNonEmpty(string value, int? maxLength, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException($"{paramName} es obligatorio.", paramName);
        }

        var trimmed = value.Trim();
        if (maxLength.HasValue && trimmed.Length > maxLength.Value)
        {
            throw new ArgumentException($"{paramName} excede el máximo de {maxLength.Value} caracteres.", paramName);
        }

        return trimmed;
    }
}
