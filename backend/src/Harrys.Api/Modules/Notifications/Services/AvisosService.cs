using System.Data;
using System.Text.Json;
using Harrys.Api.Common.Email;
using Harrys.Api.Common.Errors;
using Harrys.Api.Data;
using Harrys.Api.Modules.Auditoria.Services;
using Harrys.Api.Modules.Notifications.Entities;
using Harrys.Api.Modules.Notifications.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Harrys.Api.Modules.Notifications.Services;

public sealed class AvisosService(
    HarrysDbContext db,
    IAuditoriaService auditoriaService,
    IOptions<SmtpOptions> smtpOptions,
    TimeProvider timeProvider) : IAvisosService
{
    public async Task<IReadOnlyList<AvisoItemDto>> ListarAvisosAsync(long? currentUserId, CancellationToken ct = default)
    {
        var nowUtc = timeProvider.GetUtcNow();

        var readCutoffUtc = nowUtc.AddDays(-30);
        var query = db.AvisosInApp
            .AsNoTracking()
            .Where(a => a.IniciaEn <= nowUtc && (a.ExpiraEn == null || a.ExpiraEn > nowUtc));

        if (currentUserId is null)
        {
            query = query.Where(a => a.EsGlobal && a.Activo);
        }
        else
        {
            var userId = currentUserId.Value;
            query = query.Where(a =>
                (a.EsGlobal && a.Activo) ||
                (!a.EsGlobal && a.UsuarioId == userId && (a.Activo || a.CreadoEn >= readCutoffUtc)));
        }

        return await query
            .OrderByDescending(a => a.CreadoEn)
            .ThenByDescending(a => a.Id)
            .Take(100)
            .Select(a => new AvisoItemDto(
                a.Id,
                a.Titulo,
                a.Mensaje,
                a.EsGlobal,
                !a.EsGlobal && !a.Activo,
                a.CreadoEn))
            .ToListAsync(ct);
    }

    public async Task<AvisoItemDto?> MarcarAvisoLeidoAsync(long avisoId, long currentUserId, CancellationToken ct = default)
    {
        var nowUtc = timeProvider.GetUtcNow();
        var aviso = await db.AvisosInApp
            .FirstOrDefaultAsync(
                a => a.Id == avisoId &&
                     !a.EsGlobal &&
                     a.UsuarioId == currentUserId &&
                     a.IniciaEn <= nowUtc &&
                     (a.ExpiraEn == null || a.ExpiraEn > nowUtc),
                ct);

        if (aviso is null)
        {
            return null;
        }

        aviso.Activo = false;
        await db.SaveChangesAsync(ct);

        return new AvisoItemDto(
            aviso.Id,
            aviso.Titulo,
            aviso.Mensaje,
            aviso.EsGlobal,
            Leido: true,
            aviso.CreadoEn);
    }

    public async Task<AvisoItemDto> CrearAvisoManualAsync(
        CrearAvisoManualRequest request,
        long adminUsuarioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var titulo = request.Titulo?.Trim() ?? string.Empty;
        var mensaje = request.Mensaje?.Trim() ?? string.Empty;

        if (titulo.Length is < 3 or > 120 ||
            titulo.Contains('\0', StringComparison.Ordinal) ||
            titulo.Contains('\r', StringComparison.Ordinal) ||
            titulo.Contains('\n', StringComparison.Ordinal))
        {
            throw new ApiDomainException(
                StatusCodes.Status400BadRequest,
                ErrorCodes.ValidacionInvalida,
                "El título debe tener entre 3 y 120 caracteres sin saltos de línea.");
        }

        if (mensaje.Length is < 3 or > 1000 || mensaje.Contains('\0', StringComparison.Ordinal))
        {
            throw new ApiDomainException(
                StatusCodes.Status400BadRequest,
                ErrorCodes.ValidacionInvalida,
                "El mensaje debe tener entre 3 y 1000 caracteres.");
        }

        if (request.EsGlobal is null)
        {
            throw new ApiDomainException(
                StatusCodes.Status400BadRequest,
                ErrorCodes.ValidacionInvalida,
                "El campo es_global es obligatorio.");
        }

        var esGlobal = request.EsGlobal.Value;
        long? destinoId = null;

        if (esGlobal)
        {
            if (request.UsuarioDestinoId is not null)
            {
                throw new ApiDomainException(
                    StatusCodes.Status400BadRequest,
                    ErrorCodes.ValidacionInvalida,
                    "Un aviso global no debe especificar usuario_destino_id.");
            }
        }
        else
        {
            if (request.UsuarioDestinoId is not > 0)
            {
                throw new ApiDomainException(
                    StatusCodes.Status400BadRequest,
                    ErrorCodes.ValidacionInvalida,
                    "Un aviso personal requiere un usuario_destino_id válido.");
            }

            destinoId = request.UsuarioDestinoId.Value;
            var exists = await db.Database
                .SqlQueryRaw<long>("SELECT id AS \"Value\" FROM usuario WHERE id = {0} AND activo = TRUE LIMIT 1", destinoId.Value)
                .AnyAsync(ct);

            if (!exists)
            {
                throw new ApiDomainException(
                    StatusCodes.Status400BadRequest,
                    ErrorCodes.ValidacionInvalida,
                    "El usuario destinatario no existe.");
            }
        }

        var nowUtc = timeProvider.GetUtcNow();

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var aviso = new AvisoInApp
        {
            UsuarioId = destinoId,
            Tipo = AvisoTipos.Manual,
            Titulo = titulo,
            Mensaje = mensaje,
            EsGlobal = esGlobal,
            Activo = true,
            IniciaEn = nowUtc,
            CreadoEn = nowUtc,
        };

        db.AvisosInApp.Add(aviso);
        await db.SaveChangesAsync(ct);

        var snapshot = JsonSerializer.Serialize(new
        {
            es_global = esGlobal,
            usuario_destino_id = destinoId,
            tipo = aviso.Tipo,
        });

        auditoriaService.Agregar(new AuditoriaEntrada(
            UsuarioId: adminUsuarioId,
            ActorSistema: null,
            Accion: "AVISO_MANUAL_CREADO",
            Entidad: "aviso_in_app",
            EntidadId: aviso.Id,
            Motivo: esGlobal ? "Publicación de aviso global manual." : "Publicación de aviso personal manual.",
            SnapshotJson: snapshot));

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new AvisoItemDto(
            aviso.Id,
            aviso.Titulo,
            aviso.Mensaje,
            aviso.EsGlobal,
            Leido: false,
            aviso.CreadoEn);
    }

    public async Task<OutboxAdminResponseDto> ListarOutboxAdminAsync(
        int page,
        int pageSize,
        string? estado,
        string? prioridad,
        CancellationToken ct = default)
    {
        if (page < 1)
        {
            throw new ApiDomainException(
                StatusCodes.Status400BadRequest,
                ErrorCodes.ValidacionInvalida,
                "El parámetro page debe ser mayor o igual a 1.");
        }

        if (pageSize is < 1 or > 100)
        {
            throw new ApiDomainException(
                StatusCodes.Status400BadRequest,
                ErrorCodes.ValidacionInvalida,
                "El parámetro page_size debe estar entre 1 y 100.");
        }

        string? normalizedEstado = null;
        if (!string.IsNullOrWhiteSpace(estado))
        {
            normalizedEstado = estado.Trim().ToUpperInvariant();
            if (!EmailOutboxStates.All.Contains(normalizedEstado))
            {
                throw new ApiDomainException(
                    StatusCodes.Status400BadRequest,
                    ErrorCodes.ValidacionInvalida,
                    $"Estado de outbox inválido: '{estado}'.");
            }
        }

        string? normalizedPrioridad = null;
        if (!string.IsNullOrWhiteSpace(prioridad))
        {
            normalizedPrioridad = prioridad.Trim().ToUpperInvariant();
            if (!EmailPriorities.All.Contains(normalizedPrioridad))
            {
                throw new ApiDomainException(
                    StatusCodes.Status400BadRequest,
                    ErrorCodes.ValidacionInvalida,
                    $"Prioridad de outbox inválida: '{prioridad}'.");
            }
        }

        var query = db.EmailOutbox.AsNoTracking();
        if (normalizedEstado is not null)
        {
            query = query.Where(e => e.Estado == normalizedEstado);
        }

        if (normalizedPrioridad is not null)
        {
            query = query.Where(e => e.Prioridad == normalizedPrioridad);
        }

        var total = await query.LongCountAsync(ct);
        var skip = (long)(page - 1) * pageSize;
        if (skip > int.MaxValue)
        {
            throw new ApiDomainException(
                StatusCodes.Status400BadRequest,
                ErrorCodes.ValidacionInvalida,
                "El parámetro page excede el rango permitido.");
        }

        var rawItems = await query
            .OrderByDescending(e => e.CreadoEn)
            .ThenByDescending(e => e.Id)
            .Skip((int)skip)
            .Take(pageSize)
            .Select(e => new
            {
                e.Id,
                e.Asunto,
                e.Prioridad,
                e.Estado,
                e.Intentos,
                e.UltimoError,
                e.CreadoEn,
                e.EnviadoEn,
            })
            .ToListAsync(ct);

        var items = rawItems
            .Select(e => new EmailOutboxItemDto(
                e.Id,
                e.Asunto,
                e.Prioridad,
                e.Estado,
                e.Intentos,
                e.UltimoError is null ? null : EmailHeaderValidator.SanitizeErrorWithoutPii(e.UltimoError, null),
                e.CreadoEn,
                e.EnviadoEn))
            .ToList();

        var nowUtc = timeProvider.GetUtcNow();
        var configuredProviders = smtpOptions.Value.Providers;
        var providerNames = configuredProviders.Select(p => p.Name).ToList();

        var usageByName = providerNames.Count == 0
            ? []
            : await db.EmailProveedoresUso
                .AsNoTracking()
                .Where(p => providerNames.Contains(p.Proveedor))
                .ToDictionaryAsync(p => p.Proveedor, StringComparer.Ordinal, ct);

        var proveedores = configuredProviders
            .Select(p =>
            {
                var window = QuotaScheduleHelper.ResolveWindow(nowUtc, p.QuotaReset);
                usageByName.TryGetValue(p.Name, out var row);
                var enviadosHoy = row is not null && row.FechaDia == window.FechaDia ? row.EnviadosDia : 0;
                var enviadosMes = row is not null && string.Equals(row.MesAnio, window.MesAnio, StringComparison.Ordinal)
                    ? row.EnviadosMes
                    : 0;
                var daysInMonth = DateTime.DaysInMonth(window.FechaDia.Year, window.FechaDia.Month);
                var limiteMensual = p.MonthlyLimit ?? (p.DailyLimit * daysInMonth);
                var agotadaHasta = row?.CuotaAgotadaHasta is { } until && until > nowUtc ? until : (DateTimeOffset?)null;

                return new EmailProveedorUsoResumenDto(
                    p.Name,
                    enviadosHoy,
                    p.DailyLimit,
                    enviadosMes,
                    limiteMensual,
                    agotadaHasta);
            })
            .ToList();

        return new OutboxAdminResponseDto(total, page, pageSize, items, proveedores);
    }
}
