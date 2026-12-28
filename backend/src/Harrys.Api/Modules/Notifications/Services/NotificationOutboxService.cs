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
    IServiceScopeFactory scopeFactory,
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
        if (options.Providers.Count == 0)
        {
            return false;
        }

        var nowUtc = timeProvider.GetUtcNow();
        var (startWindowUtc, endWindowUtc) = GetPrimaryQuotaDayRangeUtc(options.Providers, nowUtc);

        var ownsTx = db.Database.CurrentTransaction is null;
        await using var tx = ownsTx
            ? await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct)
            : null;

        if (ownsTx)
        {
            await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);
        }

        // PR11-W3: Serialize anonymous capacity checks within the quota window to prevent TOCTOU races.
        var lockKey = $"anon_cap:{startWindowUtc.UtcDateTime:yyyy-MM-ddTHH:mm}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))",
            ct);

        var usableDailyLimit = await ComputeUsableDailyLimitAsync(options.Providers, nowUtc, ct);
        if (usableDailyLimit <= 0)
        {
            if (tx is not null)
            {
                await tx.CommitAsync(ct);
            }

            return false;
        }

        var maxAnon = (usableDailyLimit * options.AnonymousDailyCapPercent) / 100;

        // PS-34: 40% anonymous cap covers ONLY registration OTP, resends, and corrections.
        // Never use ILIKE '%OTP%' because it falsely matches authenticated TOTP reset/2FA alerts.
        var otpPattern = $"{EmailTemplateSubjects.RegistroOtpPrefix}%";

        var usedAnonToday = await db.EmailOutbox
            .AsNoTracking()
            .Where(e =>
                e.CreadoEn >= startWindowUtc &&
                e.CreadoEn < endWindowUtc &&
                e.Estado != EmailOutboxStates.Expirado &&
                EF.Functions.ILike(e.Asunto, otpPattern))
            .CountAsync(ct);

        if (usedAnonToday < maxAnon)
        {
            if (tx is not null)
            {
                await tx.CommitAsync(ct);
            }

            return true;
        }

        // PR11-W3: When inside a caller transaction, persist the admin alert in an isolated DbContext/transaction
        // so rolling back the caller (e.g. to return 429) never loses ALERTA_CUOTA_ANON_40 or flushes dirty caller state.
        var alertTitle = "Límite diario de correos anónimos alcanzado";
        var alertMessage = $"Los flujos anónimos alcanzaron el {options.AnonymousDailyCapPercent}% ({usedAnonToday}/{maxAnon} de {usableDailyLimit} diarios utilizables). Se pausan temporalmente nuevos envíos anónimos para proteger la cuota transaccional.";

        if (ownsTx)
        {
            await EmitDailyAdminAlertIfMissingAsync(
                db,
                nowUtc,
                startWindowUtc,
                endWindowUtc,
                AvisoTipos.AlertaCuotaAnon40,
                alertTitle,
                alertMessage,
                ct);
            await tx!.CommitAsync(ct);
        }
        else
        {
            await EmitDailyAdminAlertInIsolatedScopeAsync(
                scopeFactory,
                nowUtc,
                startWindowUtc,
                endWindowUtc,
                AvisoTipos.AlertaCuotaAnon40,
                alertTitle,
                alertMessage,
                ct);
        }

        return false;
    }

    private async Task<int> ComputeUsableDailyLimitAsync(
        IReadOnlyList<SmtpProviderOptions> providers,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        var names = providers.Select(p => p.Name).ToList();
        var usageByName = await db.EmailProveedoresUso
            .AsNoTracking()
            .Where(p => names.Contains(p.Proveedor))
            .ToDictionaryAsync(p => p.Proveedor, StringComparer.Ordinal, ct);

        var usable = 0;
        foreach (var provider in providers)
        {
            var window = QuotaScheduleHelper.ResolveWindow(nowUtc, provider.QuotaReset);
            usageByName.TryGetValue(provider.Name, out var row);

            var enviadosMes = row is not null && string.Equals(row.MesAnio, window.MesAnio, StringComparison.Ordinal)
                ? row.EnviadosMes
                : 0;
            var monthlyExhausted = (provider.MonthlyLimit.HasValue && enviadosMes >= provider.MonthlyLimit.Value) ||
                                   (row?.CuotaAgotadaHasta is { } until && until > window.NextDailyResetUtc);
            var inCooldown = row?.CuotaAgotadaHasta is { } cooldown && cooldown > nowUtc;

            if (!monthlyExhausted && !inCooldown)
            {
                usable += provider.DailyLimit;
            }
        }

        return usable;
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

    private static async Task EmitDailyAdminAlertInIsolatedScopeAsync(
        IServiceScopeFactory scopeFactory,
        DateTimeOffset nowUtc,
        DateTimeOffset startWindowUtc,
        DateTimeOffset endWindowUtc,
        string tipo,
        string titulo,
        string mensaje,
        CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var isolatedDb = scope.ServiceProvider.GetRequiredService<HarrysDbContext>();
        await EmitDailyAdminAlertIfMissingAsync(
            isolatedDb,
            nowUtc,
            startWindowUtc,
            endWindowUtc,
            tipo,
            titulo,
            mensaje,
            ct);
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
        var ownsTx = db.Database.CurrentTransaction is null;
        await using var tx = ownsTx
            ? await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct)
            : null;

        if (ownsTx)
        {
            await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);
        }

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
            if (tx is not null)
            {
                await tx.CommitAsync(ct);
            }

            return;
        }

        var adminId = await db.Database
            .SqlQueryRaw<long>("SELECT id AS \"Value\" FROM usuario WHERE rol = 'ADMIN' AND activo = TRUE LIMIT 1")
            .FirstOrDefaultAsync(ct);

        if (adminId <= 0)
        {
            if (tx is not null)
            {
                await tx.CommitAsync(ct);
            }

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
        if (tx is not null)
        {
            await tx.CommitAsync(ct);
        }
    }
}
