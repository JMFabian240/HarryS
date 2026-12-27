using System.Text.Json;
using Harrys.Api.Common.Errors;
using Harrys.Api.Data;
using Harrys.Api.Modules.Auditoria.Services;
using Harrys.Api.Modules.Configuracion.Models;
using Microsoft.EntityFrameworkCore;

namespace Harrys.Api.Modules.Configuracion.Services;

public sealed class ConfiguracionService(
    HarrysDbContext db,
    IAuditoriaService auditoria,
    TimeProvider timeProvider) : IConfiguracionService
{
    private static readonly HashSet<string> SensitiveFields = new(StringComparer.Ordinal)
    {
        "titular",
        "clabe_o_cuenta",
        "banco",
        "referencia_instruccion",
    };

    public async Task<ConfiguracionSistemaDto> ObtenerAsync(CancellationToken ct = default)
    {
        var entity = await db.ConfiguracionesSistema
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == ConfiguracionDefaults.SingletonId, ct)
            ?? throw new ApiDomainException(
                StatusCodes.Status404NotFound,
                ErrorCodes.RecursoNoEncontrado,
                "La configuración del sistema no está inicializada.");

        return ConfiguracionSistemaDto.FromEntity(entity);
    }

    public async Task<ConfiguracionSistemaDto> ActualizarAsync(
        JsonElement patchDocument,
        long usuarioId,
        CancellationToken ct = default)
    {
        var ownsTx = db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await db.Database.BeginTransactionAsync(ct) : null;

        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);
        var entity = await db.ConfiguracionesSistema
            .FromSqlInterpolated($"SELECT * FROM configuracion_sistema WHERE id = {ConfiguracionDefaults.SingletonId} FOR UPDATE")
            .FirstOrDefaultAsync(ct)
            ?? throw new ApiDomainException(
                StatusCodes.Status404NotFound,
                ErrorCodes.RecursoNoEncontrado,
                "La configuración del sistema no está inicializada.");

        var antes = ConfiguracionSistemaDto.FromEntity(entity);
        ConfiguracionPatchParser.ApplyAndValidate(patchDocument, entity, out var cambios);
        if (cambios.Count == 0)
        {
            if (tx is not null)
            {
                await tx.RollbackAsync(ct);
            }

            return antes;
        }

        entity.ActualizadoEn = timeProvider.GetUtcNow();
        var despues = ConfiguracionSistemaDto.FromEntity(entity);

        // Do not persist PII or bank account numbers in append-only registro_auditoria (RN-01 / RF-115).
        var cambiosSanitizados = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (key, value) in cambios)
        {
            cambiosSanitizados[key] = SensitiveFields.Contains(key) ? "[REDACTADO]" : value;
        }

        var snapshot = JsonSerializer.Serialize(new
        {
            campos = cambios.Keys.ToArray(),
            valores_nuevos = cambiosSanitizados,
        });

        auditoria.Agregar(new AuditoriaEntrada(
            UsuarioId: usuarioId,
            ActorSistema: null,
            Accion: "CONFIGURACION_ACTUALIZADA",
            Entidad: "configuracion_sistema",
            EntidadId: ConfiguracionDefaults.SingletonId,
            Motivo: "Actualización de parámetros globales de configuración.",
            SnapshotJson: snapshot));

        await db.SaveChangesAsync(ct);
        if (tx is not null)
        {
            await tx.CommitAsync(ct);
        }

        return despues;
    }

    public async Task<ConfiguracionSistemaDto> RestablecerFabricaAsync(long usuarioId, CancellationToken ct = default)
    {
        var ownsTx = db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await db.Database.BeginTransactionAsync(ct) : null;

        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);
        var entity = await db.ConfiguracionesSistema
            .FromSqlInterpolated($"SELECT * FROM configuracion_sistema WHERE id = {ConfiguracionDefaults.SingletonId} FOR UPDATE")
            .FirstOrDefaultAsync(ct)
            ?? throw new ApiDomainException(
                StatusCodes.Status404NotFound,
                ErrorCodes.RecursoNoEncontrado,
                "La configuración del sistema no está inicializada.");

        // Update in-place: never delete/reinsert id=1 due to GENERATED ALWAYS AS IDENTITY + ck_config_singleton (RF-122).
        ConfiguracionDefaults.ApplyFactoryDefaults(entity, timeProvider.GetUtcNow());
        var despues = ConfiguracionSistemaDto.FromEntity(entity);

        // Do not persist PII or bank account numbers in append-only registro_auditoria (RN-01 / RF-115).
        var snapshot = JsonSerializer.Serialize(new
        {
            operacion = "RESTABLECIDO_FABRICA",
            datos_bancarios_redactados = true,
        });

        auditoria.Agregar(new AuditoriaEntrada(
            UsuarioId: usuarioId,
            ActorSistema: null,
            Accion: "CONFIGURACION_RESTABLECIDA",
            Entidad: "configuracion_sistema",
            EntidadId: ConfiguracionDefaults.SingletonId,
            Motivo: "Restablecimiento de configuración global a valores de fábrica.",
            SnapshotJson: snapshot));

        await db.SaveChangesAsync(ct);
        if (tx is not null)
        {
            await tx.CommitAsync(ct);
        }

        return despues;
    }
}
