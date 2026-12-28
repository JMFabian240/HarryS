using System.Data;
using Harrys.Api.Common.Email;
using Harrys.Api.Data;
using Harrys.Api.Modules.Notifications.Entities;
using Harrys.Api.Modules.Notifications.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Harrys.Api.Modules.Notifications.Services;

public sealed class NotificationOutboxService(
    HarrysDbContext db,
    IOptions<SmtpOptions> smtpOptions,
    TimeProvider timeProvider) : INotificationOutboxService
{
    private const int MaxDestinatarioEmailLength = 160;
    private const int MaxAsuntoLength = 200;

    public EmailOutbox EncolarCorreo(EncolarCorreoEntrada entrada)
    {
        ArgumentNullException.ThrowIfNull(entrada);

        var destinatario = entrada.DestinatarioEmail?.Trim() ?? string.Empty;
        var asunto = entrada.Asunto?.Trim() ?? string.Empty;
        var prioridad = entrada.Prioridad?.Trim().ToUpperInvariant() ?? string.Empty;

        EmailHeaderValidator.EnsureNoCrLf(destinatario, nameof(entrada.DestinatarioEmail));
        EmailHeaderValidator.EnsureNoCrLf(asunto, nameof(entrada.Asunto));

        if (destinatario.Length == 0 || destinatario.Length > MaxDestinatarioEmailLength)
        {
            throw new ArgumentException(
                $"El destinatario debe tener entre 1 y {MaxDestinatarioEmailLength} caracteres.",
                nameof(entrada));
        }

        if (asunto.Length == 0 || asunto.Length > MaxAsuntoLength)
        {
            throw new ArgumentException(
                $"El asunto debe tener entre 1 y {MaxAsuntoLength} caracteres.",
                nameof(entrada));
        }

        if (!EmailPriorities.All.Contains(prioridad))
        {
            throw new ArgumentException(
                $"Prioridad de correo inválida: '{entrada.Prioridad}'.",
                nameof(entrada));
        }

        var nowUtc = timeProvider.GetUtcNow();
        var item = new EmailOutbox
        {
            UsuarioId = entrada.UsuarioId,
            DestinatarioEmail = destinatario,
            Asunto = asunto,
            CuerpoTexto = entrada.CuerpoTexto,
            Prioridad = prioridad,
            Estado = EmailOutboxStates.Pendiente,
            Intentos = 0,
            ProximoIntentoEn = nowUtc,
            ExpiraEn = entrada.ExpiraEn,
            CreadoEn = nowUtc,
        };

        db.EmailOutbox.Add(item);
        return item;
    }

    public AvisoInApp CrearAvisoInApp(CrearAvisoInAppEntrada entrada)
    {
        ArgumentNullException.ThrowIfNull(entrada);

        var nowUtc = timeProvider.GetUtcNow();
        var aviso = new AvisoInApp
        {
            UsuarioId = entrada.UsuarioId,
            Tipo = entrada.Tipo.Trim(),
            Titulo = entrada.Titulo.Trim(),
            Mensaje = entrada.Mensaje.Trim(),
            EsGlobal = entrada.EsGlobal,
            Activo = true,
            IniciaEn = entrada.IniciaEn ?? nowUtc,
            ExpiraEn = entrada.ExpiraEn,
            CreadoEn = nowUtc,
        };

        db.AvisosInApp.Add(aviso);
        return aviso;
    }

    public async Task<bool> VerificarCapacidadAnonimaAsync(CancellationToken ct = default)
    {
        var options = smtpOptions.Value;
        var totalDailyLimit = options.Providers.Sum(p => p.DailyLimit);
        if (totalDailyLimit <= 0)
        {
            return false;
        }

        var maxAnon = (totalDailyLimit * options.AnonymousDailyCapPercent) / 100;
        var nowUtc = timeProvider.GetUtcNow();
        var (startWindowUtc, endWindowUtc) = GetPrimaryQuotaDayRangeUtc(options.Providers, nowUtc);

        // PS-34: 40% anonymous cap covers ONLY registration OTP, resends, and corrections
        // (reserving the remaining 60% for device 2FA codes, password recovery, alerts, and P2).
        var otpPattern = $"{EmailTemplateSubjects.RegistroOtpPrefix}%";

        var usedAnonToday = await db.EmailOutbox
            .AsNoTracking()
            .Where(e =>
                e.CreadoEn >= startWindowUtc &&
                e.CreadoEn < endWindowUtc &&
                e.Estado != EmailOutboxStates.Expirado &&
                (EF.Functions.ILike(e.Asunto, otpPattern) ||
                 EF.Functions.ILike(e.Asunto, "%OTP%")))
            .CountAsync(ct);

        if (usedAnonToday < maxAnon)
        {
            return true;
        }

        await EmitDailyAdminAlertIfMissingAsync(
            db,
            nowUtc,
            startWindowUtc,
            endWindowUtc,
            AvisoTipos.AlertaCuotaAnon40,
            "Límite diario de correos anónimos alcanzado",
            $"Los flujos anónimos alcanzaron el {options.AnonymousDailyCapPercent}% ({usedAnonToday}/{maxAnon} de {totalDailyLimit} diarios). Se pausan temporalmente nuevos envíos anónimos para proteger la cuota transaccional.",
            ct);

        return false;
    }

    internal static (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetPrimaryQuotaDayRangeUtc(
        IReadOnlyList<SmtpProviderOptions> providers,
        DateTimeOffset nowUtc)
    {
        var quotaReset = providers.Count > 0 ? providers[0].QuotaReset : "00:00 UTC";
        var window = QuotaScheduleHelper.ResolveWindow(nowUtc, quotaReset);
        var startUtc = window.NextDailyResetUtc.AddDays(-1);
        return (startUtc, window.NextDailyResetUtc);
    }

    internal static async Task EmitDailyAdminAlertIfMissingAsync(
        HarrysDbContext db,
        DateTimeOffset nowUtc,
        DateTimeOffset startWindowUtc,
        DateTimeOffset endWindowUtc,
        string tipo,
        string titulo,
        string mensaje,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);

        // Atomic deduplication per (tipo, windowStart) across concurrent workers without requiring a schema change.
        var lockKey = $"{tipo}:{startWindowUtc.UtcDateTime:yyyy-MM-ddTHH:mm}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))",
            ct);

        var alreadyExists = await db.AvisosInApp
            .AsNoTracking()
            .AnyAsync(
                a => a.Tipo == tipo && a.CreadoEn >= startWindowUtc && a.CreadoEn < endWindowUtc,
                ct);

        if (alreadyExists)
        {
            await tx.CommitAsync(ct);
            return;
        }

        var adminId = await db.Database
            .SqlQueryRaw<long>("SELECT id AS \"Value\" FROM usuario WHERE rol = 'ADMIN' AND activo = TRUE LIMIT 1")
            .FirstOrDefaultAsync(ct);

        if (adminId <= 0)
        {
            await tx.CommitAsync(ct);
            return;
        }

        db.AvisosInApp.Add(new AvisoInApp
        {
            UsuarioId = adminId,
            Tipo = tipo,
            Titulo = titulo,
            Mensaje = mensaje,
            EsGlobal = false,
            Activo = true,
            IniciaEn = nowUtc,
            CreadoEn = nowUtc,
        });

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
