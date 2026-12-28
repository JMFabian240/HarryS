using System.Data;
using Harrys.Api.Common.Email;
using Harrys.Api.Data;
using Harrys.Api.Modules.Notifications.Entities;
using Harrys.Api.Modules.Notifications.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Harrys.Api.Modules.Notifications.Services;

public sealed partial class OutboxProcessor(
    HarrysDbContext db,
    IEmailSender emailSender,
    IOptions<SmtpOptions> smtpOptions,
    TimeProvider timeProvider,
    ILogger<OutboxProcessor> logger) : IOutboxProcessor
{
    private const int MaxDeliveryAttempts = 5;
    private const int DefaultRetentionDays = 30;
    private static readonly TimeSpan FallbackDeferralDelay = TimeSpan.FromMinutes(15);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to evaluate or emit SMTP quota alert")]
    private partial void LogQuotaAlertFailed(Exception exception);

    private sealed class ActiveClaim(ClaimedOutboxItem item)
    {
        public ClaimedOutboxItem Item { get; set; } = item;
    }

    private enum MutationResult
    {
        LeaseLost,
        FailedPermanent,
        RetriedDeferred,
    }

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
        DateTimeOffset? CuotaAgotadaHasta,
        bool IsAvailable,
        bool IsMonthlyExhausted,
        int RemainingDaily);

    public async Task<OutboxBatchSummary> ProcessPendingBatchAsync(CancellationToken ct = default)
    {
        var options = smtpOptions.Value;
        var nowUtc = timeProvider.GetUtcNow();

        // PR11-C4 / PS-49: Sweep expired PENDIENTE rows using SKIP LOCKED + LIMIT without touching active leases.
        var sweptExpired = await SweepExpiredPendingRowsAsync(options, nowUtc, ct);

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
            if (item is null)
            {
                continue;
            }

            nowUtc = timeProvider.GetUtcNow();

            // PR11-C2: Renew leases proactively; if lease renewal fails for an item, NEVER send it.
            if (item.LeaseUntilUtc - nowUtc <= leaseHalfLife)
            {
                var renewedUntil = nowUtc.AddMinutes(options.OutboxLeaseMinutes);
                for (var j = i; j < claimed.Count; j++)
                {
                    var candidateItem = claimed[j];
                    if (candidateItem is null)
                    {
                        continue;
                    }

                    if (await TryRenewLeaseAsync(candidateItem.Id, candidateItem.LeaseUntilUtc, renewedUntil, ct))
                    {
                        claimed[j] = candidateItem with { LeaseUntilUtc = renewedUntil };
                    }
                    else
                    {
                        claimed[j] = null;
                    }
                }

                item = claimed[i];
                if (item is null)
                {
                    continue;
                }
            }

            var active = new ActiveClaim(item);
            try
            {
                if (active.Item.ExpiraEn.HasValue && active.Item.ExpiraEn.Value <= nowUtc)
                {
                    if (await MarkExpiredAsync(active.Item, ct))
                    {
                        expired++;
                    }

                    continue;
                }

                if (string.IsNullOrWhiteSpace(active.Item.DestinatarioEmail))
                {
                    if (await RecordPermanentFailureAsync(active.Item, "Destinatario vacío en outbox.", ct))
                    {
                        failed++;
                    }

                    continue;
                }

                var availabilities = await EvaluateProvidersAsync(options.Providers, nowUtc, ct);
                var availableProviders = availabilities.Where(a => a.IsAvailable).ToList();

                if (availableProviders.Count == 0)
                {
                    var nextReset = CapAtExpiry(ComputeEarliestReset(availabilities, nowUtc), active.Item.ExpiraEn);
                    await DeferWithoutConsumingAttemptAsync(active.Item, nextReset, ct);
                    deferred++;
                    continue;
                }

                var totalRemainingDaily = availableProviders.Sum(a => a.RemainingDaily);
                if (string.Equals(active.Item.Prioridad, EmailPriorities.P2, StringComparison.Ordinal) &&
                    totalRemainingDaily <= options.P1Reserve)
                {
                    var nextReset = CapAtExpiry(ComputeEarliestDailyReset(availabilities, nowUtc), active.Item.ExpiraEn);
                    await DeferWithoutConsumingAttemptAsync(active.Item, nextReset, ct);
                    deferred++;
                    continue;
                }

                var message = new EmailMessage(
                    active.Item.DestinatarioEmail,
                    active.Item.Asunto,
                    active.Item.CuerpoTexto ?? string.Empty);

                var outcome = await SendWithCascadeAsync(active, message, availabilities, availableProviders, options, leaseHalfLife, nowUtc, ct);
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
            catch (ArgumentException ex)
            {
                // PR11-R2-C1: active.Item always holds the latest renewed LeaseUntilUtc.
                if (await RecordPermanentFailureAsync(active.Item, ex.Message, ct))
                {
                    failed++;
                }
            }
            catch (Exception ex)
            {
                // PR11-R2-W1: Distinguish LeaseLost from RetriedDeferred so metrics stay accurate.
                var mutation = await RecordTransientFailureAsync(active.Item, ex.Message, timeProvider.GetUtcNow(), ct);
                if (mutation == MutationResult.FailedPermanent)
                {
                    failed++;
                }
                else if (mutation == MutationResult.RetriedDeferred)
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

    private async Task<int> SweepExpiredPendingRowsAsync(SmtpOptions options, DateTimeOffset nowUtc, CancellationToken ct)
    {
        var activeLeaseCutoff = nowUtc.AddMinutes(options.OutboxLeaseMinutes);
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);

            var expiredRows = await db.EmailOutbox
                .FromSqlInterpolated(
                    $"""
                    SELECT * FROM email_outbox
                    WHERE estado = 'PENDIENTE'
                      AND expira_en IS NOT NULL
                      AND expira_en <= {nowUtc}
                      AND (proximo_intento_en <= {nowUtc} OR proximo_intento_en > {activeLeaseCutoff})
                    ORDER BY expira_en ASC, id ASC
                    FOR UPDATE SKIP LOCKED
                    LIMIT {options.OutboxBatchSize}
                    """)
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
            return expiredRows.Count;
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    private async Task<List<ClaimedOutboxItem?>> ClaimPendingBatchAsync(
        SmtpOptions options,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        try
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
            var claimed = new List<ClaimedOutboxItem?>(rows.Count);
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
            return claimed;
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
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

            var agotadaHasta = row?.CuotaAgotadaHasta;
            var isMonthlyExhausted = (provider.MonthlyLimit.HasValue && enviadosMes >= provider.MonthlyLimit.Value) ||
                                     (agotadaHasta is { } until && until > window.NextDailyResetUtc);
            var exhaustedCooldown = agotadaHasta is { } cooldown && cooldown > nowUtc;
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
                agotadaHasta,
                isAvailable,
                isMonthlyExhausted,
                remaining));
        }

        return result;
    }

    private async Task<CascadeOutcome> SendWithCascadeAsync(
        ActiveClaim active,
        EmailMessage message,
        IReadOnlyList<ProviderAvailability> allAvailabilities,
        IReadOnlyList<ProviderAvailability> availableProviders,
        SmtpOptions options,
        TimeSpan leaseHalfLife,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        var isP2 = string.Equals(active.Item.Prioridad, EmailPriorities.P2, StringComparison.Ordinal);
        DateTimeOffset? nextResetAfterCascade = null;

        for (var idx = 0; idx < availableProviders.Count; idx++)
        {
            var candidate = availableProviders[idx];
            var attemptNow = timeProvider.GetUtcNow();

            if (active.Item.ExpiraEn.HasValue && active.Item.ExpiraEn.Value <= attemptNow)
            {
                var expiredMarked = await MarkExpiredAsync(active.Item, ct);
                return expiredMarked ? CascadeOutcome.Expired : CascadeOutcome.LeaseLost;
            }

            // PR11-C2 / PR11-R2-C1: Update active.Item in place so outer catch blocks always see the renewed lease.
            if (idx > 0 || active.Item.LeaseUntilUtc - attemptNow <= leaseHalfLife)
            {
                var renewedUntil = attemptNow.AddMinutes(options.OutboxLeaseMinutes);
                if (!await TryRenewLeaseAsync(active.Item.Id, active.Item.LeaseUntilUtc, renewedUntil, ct))
                {
                    return CascadeOutcome.LeaseLost;
                }

                active.Item = active.Item with { LeaseUntilUtc = renewedUntil };
            }

            // PR11-W2: Re-evaluate P1_RESERVE on remaining providers after a failover.
            if (isP2 && idx > 0)
            {
                var remainingAfterFailover = availableProviders.Skip(idx).Sum(a => a.RemainingDaily);
                if (remainingAfterFailover <= options.P1Reserve)
                {
                    var nextReset = CapAtExpiry(ComputeEarliestDailyReset(allAvailabilities, attemptNow), active.Item.ExpiraEn);
                    await DeferWithoutConsumingAttemptAsync(active.Item, nextReset, ct);
                    return CascadeOutcome.AllQuotaExhausted;
                }
            }

            var sendResult = await emailSender.SendAsync(candidate.Options, message, ct);
            if (sendResult.Outcome == EmailSendOutcome.Sent)
            {
                var updated = await MarkSentAndIncrementQuotaAsync(active.Item, candidate.Options, options, timeProvider.GetUtcNow(), ct);
                return updated ? CascadeOutcome.Sent : CascadeOutcome.LeaseLost;
            }

            if (sendResult.Outcome == EmailSendOutcome.DailyQuotaExhausted)
            {
                var resetUntil = candidate.Window.NextDailyResetUtc;
                nextResetAfterCascade = nextResetAfterCascade is null || resetUntil < nextResetAfterCascade
                    ? resetUntil
                    : nextResetAfterCascade;
                await MarkProviderQuotaExhaustedAsync(candidate.Options.Name, resetUntil, timeProvider.GetUtcNow(), ct);
                continue;
            }

            if (sendResult.Outcome == EmailSendOutcome.MonthlyQuotaExhausted)
            {
                var resetUntil = candidate.Window.NextMonthlyResetUtc;
                nextResetAfterCascade = nextResetAfterCascade is null || resetUntil < nextResetAfterCascade
                    ? resetUntil
                    : nextResetAfterCascade;
                await MarkProviderQuotaExhaustedAsync(candidate.Options.Name, resetUntil, timeProvider.GetUtcNow(), ct);
                continue;
            }

            if (sendResult.Outcome == EmailSendOutcome.PermanentFailure)
            {
                var marked = await RecordPermanentFailureAsync(active.Item, sendResult.SanitizedError, ct);
                return marked ? CascadeOutcome.FailedPermanent : CascadeOutcome.LeaseLost;
            }

            var mutation = await RecordTransientFailureAsync(
                active.Item,
                sendResult.SanitizedError,
                timeProvider.GetUtcNow(),
                ct);
            return mutation switch
            {
                MutationResult.FailedPermanent => CascadeOutcome.FailedPermanent,
                MutationResult.RetriedDeferred => CascadeOutcome.RetriedDeferred,
                _ => CascadeOutcome.LeaseLost,
            };
        }

        var fallbackReset = nextResetAfterCascade ?? ComputeEarliestReset(allAvailabilities, nowUtc);
        await DeferWithoutConsumingAttemptAsync(active.Item, CapAtExpiry(fallbackReset, active.Item.ExpiraEn), ct);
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
        var committed = false;

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);

            // PR11-S2: Lock email_outbox row with FOR UPDATE + lease token before touching provider counters.
            var outboxRow = await db.EmailOutbox
                .FromSqlInterpolated(
                    $"""
                    SELECT * FROM email_outbox
                    WHERE id = {item.Id} AND estado = 'PENDIENTE' AND proximo_intento_en = {item.LeaseUntilUtc}
                    FOR UPDATE
                    """)
                .FirstOrDefaultAsync(ct);

            if (outboxRow is null)
            {
                await tx.CommitAsync(ct);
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
            committed = true;
        }
        finally
        {
            // PR11-C1: Always clear ChangeTracker so a failed commit never leaks dirty entities into fallback handlers.
            db.ChangeTracker.Clear();
        }

        if (committed)
        {
            // Isolate quota alert failure so an already-sent email is never downgraded to Deferred.
            try
            {
                await CheckAndEmitDailyQuotaAlertAsync(options, nowUtc, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                db.ChangeTracker.Clear();
                LogQuotaAlertFailed(ex);
            }
        }

        return committed;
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
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);

            var outboxRow = await db.EmailOutbox
                .FromSqlInterpolated(
                    $"""
                    SELECT * FROM email_outbox
                    WHERE id = {item.Id} AND estado = 'PENDIENTE' AND proximo_intento_en = {item.LeaseUntilUtc}
                    FOR UPDATE
                    """)
                .FirstOrDefaultAsync(ct);

            if (outboxRow is null)
            {
                await tx.CommitAsync(ct);
                return false;
            }

            outboxRow.Estado = EmailOutboxStates.Expirado;
            ApplySensitivePayloadPurge(outboxRow);

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return true;
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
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
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);

            var outboxRow = await db.EmailOutbox
                .FromSqlInterpolated(
                    $"""
                    SELECT * FROM email_outbox
                    WHERE id = {item.Id} AND estado = 'PENDIENTE' AND proximo_intento_en = {item.LeaseUntilUtc}
                    FOR UPDATE
                    """)
                .FirstOrDefaultAsync(ct);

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
            return true;
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    private async Task<MutationResult> RecordTransientFailureAsync(
        ClaimedOutboxItem item,
        string? rawError,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);

            var outboxRow = await db.EmailOutbox
                .FromSqlInterpolated(
                    $"""
                    SELECT * FROM email_outbox
                    WHERE id = {item.Id} AND estado = 'PENDIENTE' AND proximo_intento_en = {item.LeaseUntilUtc}
                    FOR UPDATE
                    """)
                .FirstOrDefaultAsync(ct);

            if (outboxRow is null)
            {
                await tx.CommitAsync(ct);
                return MutationResult.LeaseLost;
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
            return isPermanent ? MutationResult.FailedPermanent : MutationResult.RetriedDeferred;
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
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
            .Select(a =>
            {
                if (a.CuotaAgotadaHasta is { } until && until > nowUtc)
                {
                    return until;
                }

                return a.IsMonthlyExhausted
                    ? a.Window.NextMonthlyResetUtc
                    : a.Window.NextDailyResetUtc;
            })
            .Where(dt => dt > nowUtc)
            .ToList();

        return futureResets.Count > 0 ? futureResets.Min() : nowUtc.Add(FallbackDeferralDelay);
    }
}
