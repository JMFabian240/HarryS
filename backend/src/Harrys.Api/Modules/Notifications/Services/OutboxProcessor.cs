using System.Data;
using Harrys.Api.Common.Email;
using Harrys.Api.Data;
using Harrys.Api.Modules.Notifications.Entities;
using Harrys.Api.Modules.Notifications.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Harrys.Api.Modules.Notifications.Services;

public sealed class OutboxProcessor(
    HarrysDbContext db,
    IEmailSender emailSender,
    IOptions<SmtpOptions> smtpOptions,
    TimeProvider timeProvider) : IOutboxProcessor
{
    private const int MaxDeliveryAttempts = 5;
    private const int DefaultRetentionDays = 30;
    private static readonly TimeSpan FallbackDeferralDelay = TimeSpan.FromMinutes(15);

    private sealed record ClaimedOutboxItem(
        long Id,
        string? DestinatarioEmail,
        string Asunto,
        string? CuerpoTexto,
        string Prioridad,
        short Intentos,
        DateTimeOffset? ExpiraEn,
        DateTimeOffset LeaseUntilUtc);

    private sealed record ProviderAvailability(
        SmtpProviderOptions Options,
        QuotaWindow Window,
        int EnviadosDia,
        int EnviadosMes,
        bool IsAvailable,
        bool IsMonthlyExhausted,
        int RemainingDaily);

    public async Task<OutboxBatchSummary> ProcessPendingBatchAsync(CancellationToken ct = default)
    {
        var options = smtpOptions.Value;
        var nowUtc = timeProvider.GetUtcNow();

        // PS-49: Sweep expired PENDIENTE rows independently of proximo_intento_en so deferred P1/ARCO payloads purge promptly.
        var sweptExpired = await SweepExpiredPendingRowsAsync(nowUtc, ct);

        var claimed = await ClaimPendingBatchAsync(options, nowUtc, ct);
        if (claimed.Count == 0)
        {
            return new OutboxBatchSummary(0, 0, 0, 0, sweptExpired, 0);
        }

        await EnsureProviderRowsAsync(options.Providers, nowUtc, ct);

        var sent = 0;
        var deferred = 0;
        var failed = 0;
        var expired = sweptExpired;
        var leaseHalfLife = TimeSpan.FromSeconds(Math.Max(15, options.OutboxLeaseMinutes * 30));

        for (var i = 0; i < claimed.Count; i++)
        {
            var item = claimed[i];
            nowUtc = timeProvider.GetUtcNow();

            // Renew remaining leases if processing is approaching half the lease duration (prevents CONC-05 double-send).
            if (item.LeaseUntilUtc - nowUtc <= leaseHalfLife)
            {
                var renewedUntil = nowUtc.AddMinutes(options.OutboxLeaseMinutes);
                for (var j = i; j < claimed.Count; j++)
                {
                    if (await TryRenewLeaseAsync(claimed[j].Id, claimed[j].LeaseUntilUtc, renewedUntil, ct))
                    {
                        claimed[j] = claimed[j] with { LeaseUntilUtc = renewedUntil };
                    }
                }

                item = claimed[i];
            }

            try
            {
                if (item.ExpiraEn.HasValue && item.ExpiraEn.Value <= nowUtc)
                {
                    if (await MarkExpiredAsync(item, ct))
                    {
                        expired++;
                    }

                    continue;
                }

                if (string.IsNullOrWhiteSpace(item.DestinatarioEmail))
                {
                    if (await RecordPermanentFailureAsync(item, "Destinatario vacío en outbox.", ct))
                    {
                        failed++;
                    }

                    continue;
                }

                var availabilities = await EvaluateProvidersAsync(options.Providers, nowUtc, ct);
                var availableProviders = availabilities.Where(a => a.IsAvailable).ToList();

                if (availableProviders.Count == 0)
                {
                    var nextReset = CapAtExpiry(ComputeEarliestReset(availabilities, nowUtc), item.ExpiraEn);
                    await DeferWithoutConsumingAttemptAsync(item, nextReset, ct);
                    deferred++;
                    continue;
                }

                var totalRemainingDaily = availableProviders.Sum(a => a.RemainingDaily);
                if (string.Equals(item.Prioridad, EmailPriorities.P2, StringComparison.Ordinal) &&
                    totalRemainingDaily <= options.P1Reserve)
                {
                    var nextReset = CapAtExpiry(ComputeEarliestDailyReset(availabilities, nowUtc), item.ExpiraEn);
                    await DeferWithoutConsumingAttemptAsync(item, nextReset, ct);
                    deferred++;
                    continue;
                }

                var message = new EmailMessage(
                    item.DestinatarioEmail,
                    item.Asunto,
                    item.CuerpoTexto ?? string.Empty);

                var outcome = await SendWithCascadeAsync(item, message, availableProviders, options, nowUtc, ct);
                switch (outcome)
                {
                    case CascadeOutcome.Sent:
                        sent++;
                        break;
                    case CascadeOutcome.AllQuotaExhausted:
                    case CascadeOutcome.RetriedDeferred:
                        deferred++;
                        break;
                    case CascadeOutcome.FailedPermanent:
                        failed++;
                        break;
                    case CascadeOutcome.Expired:
                        expired++;
                        break;
                    case CascadeOutcome.LeaseLost:
                        break;
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                var permanent = await RecordTransientFailureAsync(item, ex.Message, timeProvider.GetUtcNow(), ct);
                if (permanent)
                {
                    failed++;
                }
                else
                {
                    deferred++;
                }
            }
        }

        return new OutboxBatchSummary(claimed.Count, sent, deferred, failed, expired, 0);
    }

    public async Task<int> PurgeExpiredRetentionAsync(CancellationToken ct = default)
    {
        var retentionDays = await db.ConfiguracionesSistema
            .AsNoTracking()
            .Select(c => (int?)c.DepuracionCorreosDias)
            .FirstOrDefaultAsync(ct) ?? DefaultRetentionDays;

        if (retentionDays < 1)
        {
            retentionDays = DefaultRetentionDays;
        }

        var cutoffUtc = timeProvider.GetUtcNow().AddDays(-retentionDays);

        return await db.EmailOutbox
            .Where(e =>
                e.Estado != EmailOutboxStates.Pendiente &&
                e.CreadoEn <= cutoffUtc &&
                (e.DestinatarioEmail != null || e.CuerpoTexto != null))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(e => e.DestinatarioEmail, (string?)null)
                    .SetProperty(e => e.CuerpoTexto, (string?)null),
                ct);
    }

    private enum CascadeOutcome
    {
        Sent,
        AllQuotaExhausted,
        RetriedDeferred,
        FailedPermanent,
        Expired,
        LeaseLost,
    }

    private async Task<int> SweepExpiredPendingRowsAsync(DateTimeOffset nowUtc, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);

        var expiredRows = await db.EmailOutbox
            .Where(e =>
                e.Estado == EmailOutboxStates.Pendiente &&
                e.ExpiraEn != null &&
                e.ExpiraEn <= nowUtc)
            .ToListAsync(ct);

        if (expiredRows.Count == 0)
        {
            await tx.CommitAsync(ct);
            return 0;
        }

        foreach (var row in expiredRows)
        {
            row.Estado = EmailOutboxStates.Expirado;
            ApplySensitivePayloadPurge(row);
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        db.ChangeTracker.Clear();
        return expiredRows.Count;
    }

    private async Task<List<ClaimedOutboxItem>> ClaimPendingBatchAsync(
        SmtpOptions options,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);

        var rows = await db.EmailOutbox
            .FromSqlInterpolated(
                $"""
                SELECT * FROM email_outbox
                WHERE estado = 'PENDIENTE' AND proximo_intento_en <= {nowUtc}
                ORDER BY prioridad ASC, creado_en ASC, id ASC
                FOR UPDATE SKIP LOCKED
                LIMIT {options.OutboxBatchSize}
                """)
            .ToListAsync(ct);

        if (rows.Count == 0)
        {
            await tx.CommitAsync(ct);
            return [];
        }

        var leaseUntil = nowUtc.AddMinutes(options.OutboxLeaseMinutes);
        var claimed = new List<ClaimedOutboxItem>(rows.Count);
        foreach (var row in rows)
        {
            row.ProximoIntentoEn = leaseUntil;
            claimed.Add(new ClaimedOutboxItem(
                row.Id,
                row.DestinatarioEmail,
                row.Asunto,
                row.CuerpoTexto,
                row.Prioridad,
                row.Intentos,
                row.ExpiraEn,
                leaseUntil));
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        db.ChangeTracker.Clear();
        return claimed;
    }

    private async Task<bool> TryRenewLeaseAsync(
        long outboxId,
        DateTimeOffset expectedLeaseUtc,
        DateTimeOffset renewedLeaseUtc,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);

        var affected = await db.EmailOutbox
            .Where(e =>
                e.Id == outboxId &&
                e.Estado == EmailOutboxStates.Pendiente &&
                e.ProximoIntentoEn == expectedLeaseUtc)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(e => e.ProximoIntentoEn, renewedLeaseUtc),
                ct);

        await tx.CommitAsync(ct);
        return affected == 1;
    }

    private async Task EnsureProviderRowsAsync(
        List<SmtpProviderOptions> providers,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        foreach (var provider in providers)
        {
            var window = QuotaScheduleHelper.ResolveWindow(nowUtc, provider.QuotaReset);
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO email_proveedor_uso (proveedor, fecha_dia, enviados_dia, mes_anio, enviados_mes, actualizado_en)
                VALUES ({provider.Name}, {window.FechaDia}, 0, {window.MesAnio}, 0, {nowUtc})
                ON CONFLICT (proveedor) DO NOTHING
                """,
                ct);
        }
    }

    private async Task<List<ProviderAvailability>> EvaluateProvidersAsync(
        List<SmtpProviderOptions> providers,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        var names = providers.Select(p => p.Name).ToList();
        var rows = await db.EmailProveedoresUso
            .AsNoTracking()
            .Where(p => names.Contains(p.Proveedor))
            .ToDictionaryAsync(p => p.Proveedor, StringComparer.Ordinal, ct);

        var result = new List<ProviderAvailability>(providers.Count);
        foreach (var provider in providers)
        {
            var window = QuotaScheduleHelper.ResolveWindow(nowUtc, provider.QuotaReset);
            rows.TryGetValue(provider.Name, out var row);

            var enviadosDia = row is not null && row.FechaDia == window.FechaDia ? row.EnviadosDia : 0;
            var enviadosMes = row is not null && string.Equals(row.MesAnio, window.MesAnio, StringComparison.Ordinal)
                ? row.EnviadosMes
                : 0;

            var isMonthlyExhausted = provider.MonthlyLimit.HasValue && enviadosMes >= provider.MonthlyLimit.Value;
            var exhaustedCooldown = row?.CuotaAgotadaHasta is { } until && until > nowUtc;
            var dailyRemaining = Math.Max(0, provider.DailyLimit - enviadosDia);
            var monthlyRemaining = provider.MonthlyLimit.HasValue
                ? Math.Max(0, provider.MonthlyLimit.Value - enviadosMes)
                : int.MaxValue;

            var remaining = exhaustedCooldown ? 0 : Math.Min(dailyRemaining, monthlyRemaining);
            var isAvailable = !exhaustedCooldown && remaining > 0;

            result.Add(new ProviderAvailability(
                provider,
                window,
                enviadosDia,
                enviadosMes,
                isAvailable,
                isMonthlyExhausted,
                remaining));
        }

        return result;
    }

    private async Task<CascadeOutcome> SendWithCascadeAsync(
        ClaimedOutboxItem item,
        EmailMessage message,
        IReadOnlyList<ProviderAvailability> availableProviders,
        SmtpOptions options,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        foreach (var candidate in availableProviders)
        {
            var attemptNow = timeProvider.GetUtcNow();
            if (item.ExpiraEn.HasValue && item.ExpiraEn.Value <= attemptNow)
            {
                await MarkExpiredAsync(item, ct);
                return CascadeOutcome.Expired;
            }

            var sendResult = await emailSender.SendAsync(candidate.Options, message, ct);
            if (sendResult.Outcome == EmailSendOutcome.Sent)
            {
                var updated = await MarkSentAndIncrementQuotaAsync(item, candidate.Options, options, timeProvider.GetUtcNow(), ct);
                return updated ? CascadeOutcome.Sent : CascadeOutcome.LeaseLost;
            }

            if (sendResult.Outcome == EmailSendOutcome.DailyQuotaExhausted)
            {
                await MarkProviderQuotaExhaustedAsync(candidate.Options.Name, candidate.Window.NextDailyResetUtc, timeProvider.GetUtcNow(), ct);
                continue;
            }

            if (sendResult.Outcome == EmailSendOutcome.MonthlyQuotaExhausted)
            {
                await MarkProviderQuotaExhaustedAsync(candidate.Options.Name, candidate.Window.NextMonthlyResetUtc, timeProvider.GetUtcNow(), ct);
                continue;
            }

            if (sendResult.Outcome == EmailSendOutcome.PermanentFailure)
            {
                var marked = await RecordPermanentFailureAsync(item, sendResult.SanitizedError, ct);
                return marked ? CascadeOutcome.FailedPermanent : CascadeOutcome.LeaseLost;
            }

            var permanent = await RecordTransientFailureAsync(
                item,
                sendResult.SanitizedError,
                timeProvider.GetUtcNow(),
                ct);
            return permanent ? CascadeOutcome.FailedPermanent : CascadeOutcome.RetriedDeferred;
        }

        var earliest = availableProviders
            .Select(a => a.IsMonthlyExhausted ? a.Window.NextMonthlyResetUtc : a.Window.NextDailyResetUtc)
            .DefaultIfEmpty(nowUtc.Add(FallbackDeferralDelay))
            .Min();
        await DeferWithoutConsumingAttemptAsync(item, CapAtExpiry(earliest, item.ExpiraEn), ct);
        return CascadeOutcome.AllQuotaExhausted;
    }

    private async Task<bool> MarkSentAndIncrementQuotaAsync(
        ClaimedOutboxItem item,
        SmtpProviderOptions provider,
        SmtpOptions options,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        var window = QuotaScheduleHelper.ResolveWindow(nowUtc, provider.QuotaReset);

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);

        // Verify lease ownership before touching provider counters so a stale worker never double-counts quota.
        var outboxRow = await db.EmailOutbox
            .FirstOrDefaultAsync(
                e => e.Id == item.Id &&
                     e.Estado == EmailOutboxStates.Pendiente &&
                     e.ProximoIntentoEn == item.LeaseUntilUtc,
                ct);

        if (outboxRow is null)
        {
            await tx.CommitAsync(ct);
            db.ChangeTracker.Clear();
            return false;
        }

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO email_proveedor_uso (proveedor, fecha_dia, enviados_dia, mes_anio, enviados_mes, actualizado_en)
            VALUES ({provider.Name}, {window.FechaDia}, 0, {window.MesAnio}, 0, {nowUtc})
            ON CONFLICT (proveedor) DO NOTHING
            """,
            ct);

        var provRow = await db.EmailProveedoresUso
            .FromSqlInterpolated($"SELECT * FROM email_proveedor_uso WHERE proveedor = {provider.Name} FOR UPDATE")
            .SingleAsync(ct);

        if (provRow.FechaDia != window.FechaDia)
        {
            provRow.FechaDia = window.FechaDia;
            provRow.EnviadosDia = 0;
        }

        if (!string.Equals(provRow.MesAnio, window.MesAnio, StringComparison.Ordinal))
        {
            provRow.MesAnio = window.MesAnio;
            provRow.EnviadosMes = 0;
        }

        provRow.EnviadosDia += 1;
        provRow.EnviadosMes += 1;
        provRow.ActualizadoEn = nowUtc;

        outboxRow.Estado = EmailOutboxStates.Enviado;
        outboxRow.EnviadoEn = nowUtc;
        outboxRow.EmailProveedorUsoId = provRow.Id;
        outboxRow.Intentos = (short)(outboxRow.Intentos + 1);
        outboxRow.UltimoError = null;
        ApplySensitivePayloadPurge(outboxRow);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        db.ChangeTracker.Clear();

        await CheckAndEmitDailyQuotaAlertAsync(options, nowUtc, ct);
        return true;
    }

    private async Task CheckAndEmitDailyQuotaAlertAsync(
        SmtpOptions options,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        var availabilities = await EvaluateProvidersAsync(options.Providers, nowUtc, ct);
        var usableProviders = availabilities.Where(a => !a.IsMonthlyExhausted).ToList();
        var usableDailyLimit = usableProviders.Sum(a => a.Options.DailyLimit);
        if (usableDailyLimit <= 0)
        {
            return;
        }

        var totalSentToday = usableProviders.Sum(a => a.EnviadosDia);
        if (totalSentToday * 100 < usableDailyLimit * options.AdminAlertThresholdPercent)
        {
            return;
        }

        var (startWindowUtc, endWindowUtc) = NotificationOutboxService.GetPrimaryQuotaDayRangeUtc(options.Providers, nowUtc);
        await NotificationOutboxService.EmitDailyAdminAlertIfMissingAsync(
            db,
            nowUtc,
            startWindowUtc,
            endWindowUtc,
            AvisoTipos.AlertaCuotaSmtp80,
            "Alerta de cuota SMTP diaria",
            $"Se ha consumido {totalSentToday} de {usableDailyLimit} correos diarios utilizables ({options.AdminAlertThresholdPercent}%+ del límite configurado).",
            ct);
    }

    private async Task MarkProviderQuotaExhaustedAsync(
        string providerName,
        DateTimeOffset exhaustedUntilUtc,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);

        await db.EmailProveedoresUso
            .Where(p => p.Proveedor == providerName)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(p => p.CuotaAgotadaHasta, exhaustedUntilUtc)
                    .SetProperty(p => p.ActualizadoEn, nowUtc),
                ct);

        await tx.CommitAsync(ct);
    }

    private async Task<bool> MarkExpiredAsync(ClaimedOutboxItem item, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);

        var outboxRow = await db.EmailOutbox
            .FirstOrDefaultAsync(
                e => e.Id == item.Id &&
                     e.Estado == EmailOutboxStates.Pendiente &&
                     e.ProximoIntentoEn == item.LeaseUntilUtc,
                ct);

        if (outboxRow is null)
        {
            await tx.CommitAsync(ct);
            return false;
        }

        outboxRow.Estado = EmailOutboxStates.Expirado;
        ApplySensitivePayloadPurge(outboxRow);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        db.ChangeTracker.Clear();
        return true;
    }

    private async Task DeferWithoutConsumingAttemptAsync(
        ClaimedOutboxItem item,
        DateTimeOffset nextAttemptUtc,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);

        await db.EmailOutbox
            .Where(e =>
                e.Id == item.Id &&
                e.Estado == EmailOutboxStates.Pendiente &&
                e.ProximoIntentoEn == item.LeaseUntilUtc)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(e => e.ProximoIntentoEn, nextAttemptUtc),
                ct);

        await tx.CommitAsync(ct);
    }

    private async Task<bool> RecordPermanentFailureAsync(
        ClaimedOutboxItem item,
        string? rawError,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);

        var outboxRow = await db.EmailOutbox
            .FirstOrDefaultAsync(
                e => e.Id == item.Id &&
                     e.Estado == EmailOutboxStates.Pendiente &&
                     e.ProximoIntentoEn == item.LeaseUntilUtc,
                ct);

        if (outboxRow is null)
        {
            await tx.CommitAsync(ct);
            return false;
        }

        outboxRow.Intentos = (short)(outboxRow.Intentos + 1);
        outboxRow.UltimoError = EmailHeaderValidator.SanitizeErrorWithoutPii(rawError, outboxRow.DestinatarioEmail);
        outboxRow.Estado = EmailOutboxStates.Fallido;
        ApplySensitivePayloadPurge(outboxRow);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        db.ChangeTracker.Clear();
        return true;
    }

    private async Task<bool> RecordTransientFailureAsync(
        ClaimedOutboxItem item,
        string? rawError,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);

        var outboxRow = await db.EmailOutbox
            .FirstOrDefaultAsync(
                e => e.Id == item.Id &&
                     e.Estado == EmailOutboxStates.Pendiente &&
                     e.ProximoIntentoEn == item.LeaseUntilUtc,
                ct);

        if (outboxRow is null)
        {
            await tx.CommitAsync(ct);
            return false;
        }

        var nextIntentos = (short)(outboxRow.Intentos + 1);
        var sanitized = EmailHeaderValidator.SanitizeErrorWithoutPii(rawError, outboxRow.DestinatarioEmail);
        outboxRow.Intentos = nextIntentos;
        outboxRow.UltimoError = sanitized;

        var isPermanent = nextIntentos >= MaxDeliveryAttempts;
        if (isPermanent)
        {
            outboxRow.Estado = EmailOutboxStates.Fallido;
            ApplySensitivePayloadPurge(outboxRow);
        }
        else
        {
            outboxRow.Estado = EmailOutboxStates.Pendiente;
            var scheduled = nowUtc + QuotaScheduleHelper.ComputeRetryDelay(nextIntentos);
            outboxRow.ProximoIntentoEn = CapAtExpiry(scheduled, outboxRow.ExpiraEn);
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        db.ChangeTracker.Clear();
        return isPermanent;
    }

    private static void ApplySensitivePayloadPurge(EmailOutbox row)
    {
        if (string.Equals(row.Prioridad, EmailPriorities.P1, StringComparison.Ordinal))
        {
            row.CuerpoTexto = null;
        }

        if (EmailTemplateSubjects.IsArcoBajaConfirmation(row.Asunto))
        {
            row.DestinatarioEmail = null;
            row.CuerpoTexto = null;
        }
    }

    private static DateTimeOffset CapAtExpiry(DateTimeOffset nextAttemptUtc, DateTimeOffset? expiraEn)
    {
        if (expiraEn.HasValue && expiraEn.Value < nextAttemptUtc)
        {
            return expiraEn.Value;
        }

        return nextAttemptUtc;
    }

    private static DateTimeOffset ComputeEarliestDailyReset(
        IReadOnlyList<ProviderAvailability> availabilities,
        DateTimeOffset nowUtc)
    {
        var futureResets = availabilities
            .Select(a => a.Window.NextDailyResetUtc)
            .Where(dt => dt > nowUtc)
            .ToList();

        return futureResets.Count > 0 ? futureResets.Min() : nowUtc.Add(FallbackDeferralDelay);
    }

    private static DateTimeOffset ComputeEarliestReset(
        IReadOnlyList<ProviderAvailability> availabilities,
        DateTimeOffset nowUtc)
    {
        var futureResets = availabilities
            .Select(a => a.IsMonthlyExhausted
                ? a.Window.NextMonthlyResetUtc
                : a.Window.NextDailyResetUtc)
            .Where(dt => dt > nowUtc)
            .ToList();

        return futureResets.Count > 0 ? futureResets.Min() : nowUtc.Add(FallbackDeferralDelay);
    }
}
