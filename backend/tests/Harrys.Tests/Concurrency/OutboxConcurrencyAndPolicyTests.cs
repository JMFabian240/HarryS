using System.Collections.Concurrent;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Harrys.Api.Common.Email;
using Harrys.Api.Common.Errors;
using Harrys.Api.Common.Security;
using Harrys.Api.Data;
using Harrys.Api.Modules.Auditoria.Services;
using Harrys.Api.Modules.Auth.Entities;
using Harrys.Api.Modules.Configuracion.Entities;
using Harrys.Api.Modules.Notifications.Entities;
using Harrys.Api.Modules.Notifications.Models;
using Harrys.Api.Modules.Notifications.Services;
using Harrys.Tests.Integration;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Harrys.Tests.Concurrency;

[Collection(PostgresIntegrationGroup.Name)]
public sealed class OutboxConcurrencyAndPolicyTests
{
    private sealed class MutableTimeProvider(DateTimeOffset initial) : TimeProvider
    {
        private DateTimeOffset _now = initial;

        public void SetUtcNow(DateTimeOffset value) => _now = value;

        public void Advance(TimeSpan delta) => _now += delta;

        public override DateTimeOffset GetUtcNow() => _now;
    }

    private sealed class FakeEmailSender(Func<SmtpProviderOptions, EmailMessage, CancellationToken, Task<EmailSendResult>> handler) : IEmailSender
    {
        public ConcurrentBag<(string Provider, string Subject, string ToEmail)> Calls { get; } = [];

        public async Task<EmailSendResult> SendAsync(SmtpProviderOptions provider, EmailMessage message, CancellationToken ct = default)
        {
            Calls.Add((provider.Name, message.Subject, message.ToEmail));
            return await handler(provider, message, ct);
        }
    }

    private sealed class TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "TestHeaderNotif";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-Role", out var roleValues))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var role = roleValues.ToString();
            var userId = Request.Headers.TryGetValue("X-Test-UserId", out var idValues)
                ? idValues.ToString()
                : "1";

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId),
                new Claim(ClaimTypes.Role, role),
                new Claim(HarrysClaimTypes.DebeCambiarPassword, "false"),
                new Claim(HarrysClaimTypes.TotpActivo, string.Equals(role, "ADMIN", StringComparison.OrdinalIgnoreCase) ? "true" : "false"),
            };
            var identity = new ClaimsIdentity(claims, SchemeName);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
        }

        protected override Task HandleChallengeAsync(AuthenticationProperties properties)
        {
            Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }

        protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Conc05TwoConcurrentProcessorsSendTwentyEmailsExactlyOnce()
    {
        var ct = TestContext.Current.CancellationToken;
        var (ownerCs, appCs) = LoadConnectionStrings();
        var now = new DateTimeOffset(2026, 12, 27, 18, 0, 0, TimeSpan.Zero);

        await PrepareCleanDbAsync(ownerCs, now, ct);

        try
        {
            await using (var seedDb = CreateContext(appCs))
            {
                var notifier = CreateNotifier(seedDb, appCs, Options.Create(SingleProviderOptions(100)), new MutableTimeProvider(now));
                for (var i = 1; i <= 20; i++)
                {
                    notifier.EncolarCorreo(new EncolarCorreoEntrada(
                        UsuarioId: null,
                        DestinatarioEmail: $"c{i}@uaq.mx",
                        Asunto: $"CONC05-{i:D2}",
                        CuerpoTexto: $"Mensaje {i}",
                        Prioridad: EmailPriorities.P2));
                }

                await seedDb.SaveChangesAsync(ct);
            }

            var sender = new FakeEmailSender(async (_, _, token) =>
            {
                await Task.Delay(25, token);
                return new EmailSendResult(EmailSendOutcome.Sent);
            });

            var options = Options.Create(SingleProviderOptions(dailyLimit: 100, batchSize: 10));

            var task1 = Task.Run(async () =>
            {
                await using var db1 = CreateContext(appCs);
                var p1 = new OutboxProcessor(db1, sender, options, new MutableTimeProvider(now), NullLogger<OutboxProcessor>.Instance);
                var totalSent = 0;
                for (var round = 0; round < 5; round++)
                {
                    var s = await p1.ProcessPendingBatchAsync(ct);
                    totalSent += s.Sent;
                    if (s.Claimed == 0)
                    {
                        break;
                    }
                }

                return totalSent;
            }, ct);

            var task2 = Task.Run(async () =>
            {
                await using var db2 = CreateContext(appCs);
                var p2 = new OutboxProcessor(db2, sender, options, new MutableTimeProvider(now), NullLogger<OutboxProcessor>.Instance);
                var totalSent = 0;
                for (var round = 0; round < 5; round++)
                {
                    var s = await p2.ProcessPendingBatchAsync(ct);
                    totalSent += s.Sent;
                    if (s.Claimed == 0)
                    {
                        break;
                    }
                }

                return totalSent;
            }, ct);

            var counts = await Task.WhenAll(task1, task2);
            Assert.Equal(20, counts[0] + counts[1]);
            Assert.Equal(20, sender.Calls.Count);
            Assert.Equal(20, sender.Calls.Select(c => c.Subject).Distinct(StringComparer.Ordinal).Count());

            await using var verifyDb = CreateContext(appCs);
            Assert.Equal(20, await verifyDb.EmailOutbox.CountAsync(e => e.Estado == EmailOutboxStates.Enviado, ct));
            var usage = await verifyDb.EmailProveedoresUso.SingleAsync(p => p.Proveedor == "Primary", ct);
            Assert.Equal(20, usage.EnviadosDia);
            Assert.Equal(20, usage.EnviadosMes);
        }
        finally
        {
            await CleanupOwnerAsync(ownerCs);
        }
    }

    [Fact]
    public async Task CascadeFailoverP1ReserveExhaustionBackoffPurgeAndAlertsWork()
    {
        var ct = TestContext.Current.CancellationToken;
        var (ownerCs, appCs) = LoadConnectionStrings();
        var now = new DateTimeOffset(2026, 12, 27, 18, 0, 0, TimeSpan.Zero);
        var clock = new MutableTimeProvider(now);

        var (adminId, _) = await PrepareCleanDbAsync(ownerCs, now, ct);

        try
        {
            // 1. Cascade failover: Primary returns QuotaExhausted, Secondary succeeds.
            var cascadeOptions = Options.Create(new SmtpOptions
            {
                P1Reserve = 0,
                AdminAlertThresholdPercent = 80,
                OutboxBatchSize = 20,
                Providers =
                [
                    new SmtpProviderOptions { Name = "Primary", Host = "p1", Port = 587, UseStartTls = true, DailyLimit = 5, QuotaReset = "00:00 UTC" },
                    new SmtpProviderOptions { Name = "Secondary", Host = "p2", Port = 587, UseStartTls = true, DailyLimit = 5, QuotaReset = "00:00 UTC" },
                ],
            });

            var cascadeSender = new FakeEmailSender((prov, _, _) =>
                Task.FromResult(prov.Name == "Primary"
                    ? new EmailSendResult(EmailSendOutcome.DailyQuotaExhausted, "452 daily limit exceeded")
                    : new EmailSendResult(EmailSendOutcome.Sent)));

            long p1Id;
            long arcoId;
            long expiredP1Id;
            await using (var db = CreateContext(appCs))
            {
                var notifier = CreateNotifier(db, appCs, cascadeOptions, clock);
                var p1 = notifier.EncolarCorreo(new EncolarCorreoEntrada(null, "otp@uaq.mx", "Código de verificación — Harry'S", "Tu OTP es 123456", EmailPriorities.P1, now.AddMinutes(10)));
                var arco = notifier.EncolarCorreo(new EncolarCorreoEntrada(null, "arco@uaq.mx", EmailTemplateSubjects.ArcoBajaConfirmacion, "Tu cuenta fue eliminada.", EmailPriorities.P1, now.AddHours(1)));
                var expired = notifier.EncolarCorreo(new EncolarCorreoEntrada(null, "exp@uaq.mx", "Código de verificación — expirado", "OTP viejo 999999", EmailPriorities.P1, now.AddMinutes(-1)));
                await db.SaveChangesAsync(ct);
                p1Id = p1.Id;
                arcoId = arco.Id;
                expiredP1Id = expired.Id;
            }

            await using (var db = CreateContext(appCs))
            {
                var processor = new OutboxProcessor(db, cascadeSender, cascadeOptions, clock, NullLogger<OutboxProcessor>.Instance);
                var summary = await processor.ProcessPendingBatchAsync(ct);
                Assert.Equal(2, summary.Sent);
                Assert.Equal(1, summary.Expired);
            }

            await using (var db = CreateContext(appCs))
            {
                var primaryUsage = await db.EmailProveedoresUso.SingleAsync(p => p.Proveedor == "Primary", ct);
                Assert.NotNull(primaryUsage.CuotaAgotadaHasta);
                Assert.Equal(0, primaryUsage.EnviadosDia);

                var secondaryUsage = await db.EmailProveedoresUso.SingleAsync(p => p.Proveedor == "Secondary", ct);
                Assert.Equal(2, secondaryUsage.EnviadosDia);

                // PS-49: P1 body purged on ENVIADO and EXPIRADO
                var p1Row = await db.EmailOutbox.SingleAsync(e => e.Id == p1Id, ct);
                Assert.Equal(EmailOutboxStates.Enviado, p1Row.Estado);
                Assert.Null(p1Row.CuerpoTexto);
                Assert.NotNull(p1Row.DestinatarioEmail);

                var expiredRow = await db.EmailOutbox.SingleAsync(e => e.Id == expiredP1Id, ct);
                Assert.Equal(EmailOutboxStates.Expirado, expiredRow.Estado);
                Assert.Null(expiredRow.CuerpoTexto);

                // PS-28: ARCO baja confirmation purges BOTH recipient and body
                var arcoRow = await db.EmailOutbox.SingleAsync(e => e.Id == arcoId, ct);
                Assert.Equal(EmailOutboxStates.Enviado, arcoRow.Estado);
                Assert.Null(arcoRow.DestinatarioEmail);
                Assert.Null(arcoRow.CuerpoTexto);
            }

            // 2. All providers exhausted -> deferred with 0 attempts consumed.
            var exhaustedSender = new FakeEmailSender((_, _, _) =>
                Task.FromResult(new EmailSendResult(EmailSendOutcome.MonthlyQuotaExhausted, "535 monthly quota exceeded")));
            long allExhaustedId;
            await using (var db = CreateContext(appCs))
            {
                var notifier = CreateNotifier(db, appCs, cascadeOptions, clock);
                var row = notifier.EncolarCorreo(new EncolarCorreoEntrada(null, "wait@uaq.mx", "Espera cuota", "Body", EmailPriorities.P2));
                await db.SaveChangesAsync(ct);
                allExhaustedId = row.Id;
            }

            await using (var db = CreateContext(appCs))
            {
                var processor = new OutboxProcessor(db, exhaustedSender, cascadeOptions, clock, NullLogger<OutboxProcessor>.Instance);
                var summary = await processor.ProcessPendingBatchAsync(ct);
                Assert.Equal(1, summary.Deferred);
            }

            await using (var db = CreateContext(appCs))
            {
                var row = await db.EmailOutbox.SingleAsync(e => e.Id == allExhaustedId, ct);
                Assert.Equal(EmailOutboxStates.Pendiente, row.Estado);
                Assert.Equal(0, row.Intentos);
                Assert.True(row.ProximoIntentoEn > now);
            }

            // 3. P1_RESERVE: DailyLimit=5, P1Reserve=2, 3 already sent -> P2 deferred (0 attempts), P1 sent!
            var reserveOptions = Options.Create(new SmtpOptions
            {
                P1Reserve = 2,
                AdminAlertThresholdPercent = 80,
                OutboxBatchSize = 20,
                Providers =
                [
                    new SmtpProviderOptions { Name = "ReserveProv", Host = "r", Port = 587, UseStartTls = true, DailyLimit = 5, QuotaReset = "00:00 UTC" },
                ],
            });

            var okSender = new FakeEmailSender((_, _, _) => Task.FromResult(new EmailSendResult(EmailSendOutcome.Sent)));
            long p2DeferredId;
            long p1AllowedId;
            await using (var db = CreateContext(appCs))
            {
                db.EmailOutbox.RemoveRange(db.EmailOutbox);
                await db.SaveChangesAsync(ct);

                var window = QuotaScheduleHelper.ResolveWindow(now, "00:00 UTC");
                db.EmailProveedoresUso.Add(new EmailProveedorUso
                {
                    Proveedor = "ReserveProv",
                    FechaDia = window.FechaDia,
                    EnviadosDia = 3,
                    MesAnio = window.MesAnio,
                    EnviadosMes = 3,
                    ActualizadoEn = now,
                });

                var notifier = CreateNotifier(db, appCs, reserveOptions, clock);
                var p2 = notifier.EncolarCorreo(new EncolarCorreoEntrada(null, "p2@uaq.mx", "Aviso regular", "Body P2", EmailPriorities.P2));
                var p1 = notifier.EncolarCorreo(new EncolarCorreoEntrada(null, "p1@uaq.mx", "Código de verificación", "OTP 424242", EmailPriorities.P1));
                await db.SaveChangesAsync(ct);
                p2DeferredId = p2.Id;
                p1AllowedId = p1.Id;
            }

            await using (var db = CreateContext(appCs))
            {
                var processor = new OutboxProcessor(db, okSender, reserveOptions, clock, NullLogger<OutboxProcessor>.Instance);
                var summary = await processor.ProcessPendingBatchAsync(ct);
                Assert.Equal(1, summary.Sent);
                Assert.Equal(1, summary.Deferred);
            }

            await using (var db = CreateContext(appCs))
            {
                var p2Row = await db.EmailOutbox.SingleAsync(e => e.Id == p2DeferredId, ct);
                Assert.Equal(EmailOutboxStates.Pendiente, p2Row.Estado);
                Assert.Equal(0, p2Row.Intentos);

                var p1Row = await db.EmailOutbox.SingleAsync(e => e.Id == p1AllowedId, ct);
                Assert.Equal(EmailOutboxStates.Enviado, p1Row.Estado);
                Assert.Null(p1Row.CuerpoTexto);

                // PS-34: 4/5 = 80% triggered ALERTA_CUOTA_SMTP_80 for admin (deduplicated 1/day)
                var smtpAlerts = await db.AvisosInApp
                    .Where(a => a.Tipo == AvisoTipos.AlertaCuotaSmtp80 && a.UsuarioId == adminId)
                    .ToListAsync(ct);
                Assert.Single(smtpAlerts);
            }

            // 4. Transient backoff 1, 5, 15, 15 min -> 5th attempt FALLIDO with PS-26 error sanitization & PS-49 P1 purge.
            var failOptions = Options.Create(new SmtpOptions
            {
                P1Reserve = 0,
                AnonymousDailyCapPercent = 40,
                OutboxBatchSize = 20,
                Providers =
                [
                    new SmtpProviderOptions { Name = "FlakyProv", Host = "f", Port = 587, UseStartTls = true, DailyLimit = 5, QuotaReset = "00:00 UTC" },
                ],
            });
            var flakySender = new FakeEmailSender((_, msg, _) =>
                Task.FromResult(new EmailSendResult(
                    EmailSendOutcome.TransientFailure,
                    EmailHeaderValidator.SanitizeErrorWithoutPii($"450 temporary error for {msg.ToEmail}", msg.ToEmail))));

            long flakyId;
            await using (var db = CreateContext(appCs))
            {
                db.EmailOutbox.RemoveRange(db.EmailOutbox);
                await db.SaveChangesAsync(ct);

                var notifier = CreateNotifier(db, appCs, failOptions, clock);
                var row = notifier.EncolarCorreo(new EncolarCorreoEntrada(null, "flaky@uaq.mx", "Código de verificación flaky", "Secret OTP", EmailPriorities.P1));
                await db.SaveChangesAsync(ct);
                flakyId = row.Id;
            }

            int[] expectedMinutes = [1, 5, 15, 15];
            for (var attempt = 1; attempt <= 5; attempt++)
            {
                var attemptNow = clock.GetUtcNow();
                await using var db = CreateContext(appCs);
                var processor = new OutboxProcessor(db, flakySender, failOptions, clock, NullLogger<OutboxProcessor>.Instance);
                await processor.ProcessPendingBatchAsync(ct);

                var row = await db.EmailOutbox.AsNoTracking().SingleAsync(e => e.Id == flakyId, ct);
                Assert.Equal(attempt, row.Intentos);
                Assert.DoesNotContain("flaky@uaq.mx", row.UltimoError ?? string.Empty, StringComparison.OrdinalIgnoreCase);

                if (attempt < 5)
                {
                    Assert.Equal(EmailOutboxStates.Pendiente, row.Estado);
                    Assert.Equal(attemptNow.AddMinutes(expectedMinutes[attempt - 1]), row.ProximoIntentoEn);
                    clock.SetUtcNow(row.ProximoIntentoEn);
                }
                else
                {
                    Assert.Equal(EmailOutboxStates.Fallido, row.Estado);
                    Assert.Null(row.CuerpoTexto);
                }
            }

            // 5. PS-34: Anonymous 40% daily cap (DailyLimit=5 -> maxAnon=2).
            // Password recovery, TOTP alerts, and non-OTP UsuarioId==null rows MUST NOT consume the 40% anonymous cap.
            await using (var db = CreateContext(appCs))
            {
                var notifier = CreateNotifier(db, appCs, failOptions, clock);
                notifier.EncolarCorreo(new EncolarCorreoEntrada(null, "recover@uaq.mx", "Recuperación de contraseña — Harry'S", "Reset", EmailPriorities.P1));
                notifier.EncolarCorreo(new EncolarCorreoEntrada(adminId, "admin@harrys.local", "Alerta de seguridad: TOTP reiniciado por CLI", "TOTP reset", EmailPriorities.P1));
                notifier.EncolarCorreo(new EncolarCorreoEntrada(null, "info@uaq.mx", "Confirmación de venta", "Recibo", EmailPriorities.P2));
                await db.SaveChangesAsync(ct);

                // Still only 1 registration OTP row exists today (from flaky test above).
                await using (var outerTx = await db.Database.BeginTransactionAsync(ct))
                {
                    Assert.True(await notifier.VerificarCapacidadAnonimaAsync(ct));
                    await outerTx.CommitAsync(ct);
                }

                notifier.EncolarCorreo(new EncolarCorreoEntrada(null, "anon2@uaq.mx", "Código de verificación 2", "Body", EmailPriorities.P1));
                await db.SaveChangesAsync(ct);

                // PR11-W3: Even if the caller rolls back to return 429, ALERTA_CUOTA_ANON_40 persists via isolated scope.
                await using (var rolledBackTx = await db.Database.BeginTransactionAsync(ct))
                {
                    Assert.False(await notifier.VerificarCapacidadAnonimaAsync(ct));
                    await rolledBackTx.RollbackAsync(ct);
                }

                Assert.False(await notifier.VerificarCapacidadAnonimaAsync(ct));

                var anonAlerts = await db.AvisosInApp
                    .Where(a => a.Tipo == AvisoTipos.AlertaCuotaAnon40 && a.UsuarioId == adminId)
                    .ToListAsync(ct);
                Assert.Single(anonAlerts);
            }

            // 5b. Deferred P1/ARCO expiration sweep purges payload even when proximo_intento_en is in the future.
            long deferredExpiredP1Id;
            long deferredExpiredArcoId;
            await using (var db = CreateContext(appCs))
            {
                var deferredP1 = new EmailOutbox
                {
                    DestinatarioEmail = "defp1@uaq.mx",
                    Asunto = "Código de verificación diferido",
                    CuerpoTexto = "OTP_NO_EXPUESTO",
                    Prioridad = EmailPriorities.P1,
                    Estado = EmailOutboxStates.Pendiente,
                    Intentos = 1,
                    ProximoIntentoEn = clock.GetUtcNow().AddHours(3),
                    ExpiraEn = clock.GetUtcNow().AddMinutes(-1),
                    CreadoEn = clock.GetUtcNow().AddMinutes(-20),
                };
                var deferredArco = new EmailOutbox
                {
                    DestinatarioEmail = "defarco@uaq.mx",
                    Asunto = EmailTemplateSubjects.ArcoBajaConfirmacion,
                    CuerpoTexto = "DATOS_ARCO",
                    Prioridad = EmailPriorities.P2,
                    Estado = EmailOutboxStates.Pendiente,
                    Intentos = 1,
                    ProximoIntentoEn = clock.GetUtcNow().AddHours(3),
                    ExpiraEn = clock.GetUtcNow().AddMinutes(-1),
                    CreadoEn = clock.GetUtcNow().AddMinutes(-20),
                };
                db.EmailOutbox.AddRange(deferredP1, deferredArco);
                await db.SaveChangesAsync(ct);
                deferredExpiredP1Id = deferredP1.Id;
                deferredExpiredArcoId = deferredArco.Id;
            }

            await using (var db = CreateContext(appCs))
            {
                var processor = new OutboxProcessor(db, okSender, failOptions, clock, NullLogger<OutboxProcessor>.Instance);
                var sweepSummary = await processor.ProcessPendingBatchAsync(ct);
                Assert.Equal(2, sweepSummary.Expired);

                var p1After = await db.EmailOutbox.AsNoTracking().SingleAsync(e => e.Id == deferredExpiredP1Id, ct);
                Assert.Equal(EmailOutboxStates.Expirado, p1After.Estado);
                Assert.Null(p1After.CuerpoTexto);

                var arcoAfter = await db.EmailOutbox.AsNoTracking().SingleAsync(e => e.Id == deferredExpiredArcoId, ct);
                Assert.Equal(EmailOutboxStates.Expirado, arcoAfter.Estado);
                Assert.Null(arcoAfter.DestinatarioEmail);
                Assert.Null(arcoAfter.CuerpoTexto);
            }

            // 6. RF-111: 30-day retention purge clears destinatario_email & cuerpo_texto preserving metadata.
            long oldSentId;
            long recentSentId;
            await using (var db = CreateContext(appCs))
            {
                var oldRow = new EmailOutbox
                {
                    DestinatarioEmail = "old@uaq.mx",
                    Asunto = "Pedido entregado viejo",
                    CuerpoTexto = "Detalle antiguo",
                    Prioridad = EmailPriorities.P2,
                    Estado = EmailOutboxStates.Enviado,
                    Intentos = 1,
                    ProximoIntentoEn = now.AddDays(-31),
                    CreadoEn = now.AddDays(-31),
                    EnviadoEn = now.AddDays(-31),
                };
                var recentRow = new EmailOutbox
                {
                    DestinatarioEmail = "recent@uaq.mx",
                    Asunto = "Pedido entregado reciente",
                    CuerpoTexto = "Detalle reciente",
                    Prioridad = EmailPriorities.P2,
                    Estado = EmailOutboxStates.Enviado,
                    Intentos = 1,
                    ProximoIntentoEn = now.AddDays(-10),
                    CreadoEn = now.AddDays(-10),
                    EnviadoEn = now.AddDays(-10),
                };
                db.EmailOutbox.AddRange(oldRow, recentRow);
                await db.SaveChangesAsync(ct);
                oldSentId = oldRow.Id;
                recentSentId = recentRow.Id;
            }

            await using (var db = CreateContext(appCs))
            {
                var processor = new OutboxProcessor(db, okSender, failOptions, clock, NullLogger<OutboxProcessor>.Instance);
                var purged = await processor.PurgeExpiredRetentionAsync(ct);
                Assert.Equal(1, purged);

                var oldAfter = await db.EmailOutbox.AsNoTracking().SingleAsync(e => e.Id == oldSentId, ct);
                Assert.Null(oldAfter.DestinatarioEmail);
                Assert.Null(oldAfter.CuerpoTexto);
                Assert.Equal("Pedido entregado viejo", oldAfter.Asunto);
                Assert.Equal(EmailOutboxStates.Enviado, oldAfter.Estado);
                Assert.NotNull(oldAfter.EnviadoEn);

                var recentAfter = await db.EmailOutbox.AsNoTracking().SingleAsync(e => e.Id == recentSentId, ct);
                Assert.Equal("recent@uaq.mx", recentAfter.DestinatarioEmail);
                Assert.Equal("Detalle reciente", recentAfter.CuerpoTexto);
            }

            // 7. PR11-R2-C1: Lease renewed during cascade followed by ArgumentException still records FALLIDO & purges P1 body.
            long renewedFailId;
            await using (var db = CreateContext(appCs))
            {
                var row = new EmailOutbox
                {
                    DestinatarioEmail = "renewfail@uaq.mx",
                    Asunto = "Código de verificación",
                    CuerpoTexto = "OTP_TO_PURGE",
                    Prioridad = EmailPriorities.P1,
                    Estado = EmailOutboxStates.Pendiente,
                    Intentos = 0,
                    ProximoIntentoEn = clock.GetUtcNow().AddMinutes(-1),
                    CreadoEn = clock.GetUtcNow().AddMinutes(-1),
                };
                db.EmailOutbox.Add(row);
                await db.SaveChangesAsync(ct);
                renewedFailId = row.Id;
            }

            var renewOptions = Options.Create(new SmtpOptions
            {
                P1Reserve = 0,
                AdminAlertThresholdPercent = 80,
                OutboxBatchSize = 20,
                Providers =
                [
                    new SmtpProviderOptions { Name = "RenewP1", Host = "p1", Port = 587, UseStartTls = true, DailyLimit = 5, QuotaReset = "00:00 UTC" },
                    new SmtpProviderOptions { Name = "RenewP2", Host = "p2", Port = 587, UseStartTls = true, DailyLimit = 5, QuotaReset = "00:00 UTC" },
                ],
            });

            var renewThenThrowSender = new FakeEmailSender((prov, _, _) =>
            {
                if (prov.Name == "RenewP1")
                {
                    return Task.FromResult(new EmailSendResult(EmailSendOutcome.DailyQuotaExhausted, "452 daily limit exceeded"));
                }

                throw new ArgumentException("Simulated PS-19 header injection after lease renewal");
            });

            await using (var db = CreateContext(appCs))
            {
                var processor = new OutboxProcessor(db, renewThenThrowSender, renewOptions, clock, NullLogger<OutboxProcessor>.Instance);
                var summary = await processor.ProcessPendingBatchAsync(ct);
                Assert.Equal(1, summary.Failed);

                var rowAfter = await db.EmailOutbox.AsNoTracking().SingleAsync(e => e.Id == renewedFailId, ct);
                Assert.Equal(EmailOutboxStates.Fallido, rowAfter.Estado);
                Assert.Equal(1, rowAfter.Intentos);
                Assert.Null(rowAfter.CuerpoTexto);
            }
        }
        finally
        {
            await CleanupOwnerAsync(ownerCs);
        }
    }

    [Fact]
    public async Task AvisosAndAdminOutboxEndpointsEnforceAuthAntiIdorAuditAndZeroPii()
    {
        var ct = TestContext.Current.CancellationToken;
        var (ownerCs, appCs) = LoadConnectionStrings();
        var now = DateTimeOffset.UtcNow;

        var (adminId, cliente1Id, cliente2Id) = await PrepareCleanDbWithTwoClientesAsync(ownerCs, now, ct);

        try
        {
            long outboxId;
            await using (var seedDb = CreateContext(appCs))
            {
                var row = new EmailOutbox
                {
                    UsuarioId = cliente1Id,
                    DestinatarioEmail = "secreto.cliente@uaq.mx",
                    Asunto = "Confirmación de pedido",
                    CuerpoTexto = "CUERPO_ULTRA_SECRETO_12345",
                    Prioridad = EmailPriorities.P2,
                    Estado = EmailOutboxStates.Fallido,
                    Intentos = 5,
                    UltimoError = "550 failed for secreto.cliente@uaq.mx",
                    ProximoIntentoEn = now,
                    CreadoEn = now,
                };
                seedDb.EmailOutbox.Add(row);
                await seedDb.SaveChangesAsync(ct);
                outboxId = row.Id;
            }

            await using var factory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(builder =>
                {
                    builder.UseEnvironment("Development");
                    builder.UseSetting("CONNECTION_STRINGS:DEFAULT", appCs);
                    builder.UseSetting("SMTP:ENABLE_OUTBOX_WORKER", "false");
                    builder.UseSetting("SMTP:PROVIDERS:0:NAME", "Mailpit");
                    builder.UseSetting("SMTP:PROVIDERS:0:HOST", "localhost");
                    builder.UseSetting("SMTP:PROVIDERS:0:PORT", "1025");
                    builder.UseSetting("SMTP:PROVIDERS:0:USE_STARTTLS", "false");
                    builder.UseSetting("SMTP:PROVIDERS:0:DAILY_LIMIT", "300");
                    builder.UseSetting("SMTP:PROVIDERS:0:MONTHLY_LIMIT", "");
                    builder.UseSetting("SMTP:PROVIDERS:0:QUOTA_RESET", "00:00 America/Mexico_City");
                    builder.UseSetting("AUTH:COOKIE_SECURE", "false");
                    builder.ConfigureTestServices(services =>
                    {
                        services.AddAuthentication(options =>
                            {
                                options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                                options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
                                options.DefaultForbidScheme = TestAuthHandler.SchemeName;
                            })
                            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
                    });
                });

            using var client = factory.CreateClient();

            // 1. Admin creates global notice (201) and personal notice for cliente1 (201).
            using var createGlobalReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/avisos")
            {
                Content = new StringContent(
                    """{"titulo":"Aviso Global","mensaje":"Hoy cerramos temprano.","es_global":true}""",
                    Encoding.UTF8,
                    "application/json"),
            };
            createGlobalReq.Headers.Add("X-Test-Role", "ADMIN");
            createGlobalReq.Headers.Add("X-Test-UserId", adminId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            using var createGlobalRes = await TestCsrfClientHelper.SendWithCsrfAsync(client, createGlobalReq, ct);
            Assert.Equal(HttpStatusCode.Created, createGlobalRes.StatusCode);
            AssertPrivateNoStore(createGlobalRes);
            long globalAvisoId;
            using (var createGlobalDoc = JsonDocument.Parse(await createGlobalRes.Content.ReadAsStringAsync(ct)))
            {
                globalAvisoId = createGlobalDoc.RootElement.GetProperty("id").GetInt64();
            }

            using var createPersonalReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/avisos")
            {
                Content = new StringContent(
                    $$"""{"titulo":"Aviso Personal","mensaje":"Tu pedido está listo.","es_global":false,"usuario_destino_id":{{cliente1Id}}}""",
                    Encoding.UTF8,
                    "application/json"),
            };
            createPersonalReq.Headers.Add("X-Test-Role", "ADMIN");
            createPersonalReq.Headers.Add("X-Test-UserId", adminId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            using var createPersonalRes = await TestCsrfClientHelper.SendWithCsrfAsync(client, createPersonalReq, ct);
            Assert.Equal(HttpStatusCode.Created, createPersonalRes.StatusCode);
            long personalAvisoId;
            using (var createPersonalDoc = JsonDocument.Parse(await createPersonalRes.Content.ReadAsStringAsync(ct)))
            {
                personalAvisoId = createPersonalDoc.RootElement.GetProperty("id").GetInt64();
            }

            // Reject duplicate JSON keys (400).
            using var dupKeyReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/avisos")
            {
                Content = new StringContent(
                    """{"titulo":"Uno","titulo":"Dos","mensaje":"Texto","es_global":true}""",
                    Encoding.UTF8,
                    "application/json"),
            };
            dupKeyReq.Headers.Add("X-Test-Role", "ADMIN");
            dupKeyReq.Headers.Add("X-Test-UserId", adminId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            using var dupKeyRes = await TestCsrfClientHelper.SendWithCsrfAsync(client, dupKeyReq, ct);
            Assert.Equal(HttpStatusCode.BadRequest, dupKeyRes.StatusCode);

            // Reject extra properties (additionalProperties: false) & nonexistent user & client role.
            using var extraPropReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/avisos")
            {
                Content = new StringContent(
                    """{"titulo":"Bad","mensaje":"Extra prop","es_global":true,"hack":1}""",
                    Encoding.UTF8,
                    "application/json"),
            };
            extraPropReq.Headers.Add("X-Test-Role", "ADMIN");
            extraPropReq.Headers.Add("X-Test-UserId", adminId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            using var extraPropRes = await TestCsrfClientHelper.SendWithCsrfAsync(client, extraPropReq, ct);
            Assert.Equal(HttpStatusCode.BadRequest, extraPropRes.StatusCode);

            using var missingUserReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/avisos")
            {
                Content = new StringContent(
                    """{"titulo":"Missing","mensaje":"No existe usuario","es_global":false,"usuario_destino_id":999999}""",
                    Encoding.UTF8,
                    "application/json"),
            };
            missingUserReq.Headers.Add("X-Test-Role", "ADMIN");
            missingUserReq.Headers.Add("X-Test-UserId", adminId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            using var missingUserRes = await TestCsrfClientHelper.SendWithCsrfAsync(client, missingUserReq, ct);
            Assert.Equal(HttpStatusCode.BadRequest, missingUserRes.StatusCode);

            using var clientCreateReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/avisos")
            {
                Content = new StringContent(
                    """{"titulo":"Denied","mensaje":"Cliente no puede","es_global":true}""",
                    Encoding.UTF8,
                    "application/json"),
            };
            clientCreateReq.Headers.Add("X-Test-Role", "CLIENTE");
            clientCreateReq.Headers.Add("X-Test-UserId", cliente1Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
            using var clientCreateRes = await TestCsrfClientHelper.SendWithCsrfAsync(client, clientCreateReq, ct);
            Assert.Equal(HttpStatusCode.Forbidden, clientCreateRes.StatusCode);

            // Verify immutable audit entries exist.
            await using (var auditDb = CreateContext(appCs))
            {
                var auditCount = await auditDb.RegistrosAuditoria.CountAsync(a => a.Accion == "AVISO_MANUAL_CREADO", ct);
                Assert.Equal(2, auditCount);
            }

            // 2. GET /api/v1/avisos visibility: anon -> global only; cliente1 -> global + personal; cliente2 -> global only.
            using var anonListRes = await client.GetAsync("/api/v1/avisos", ct);
            Assert.Equal(HttpStatusCode.OK, anonListRes.StatusCode);
            Assert.Contains("Cookie", anonListRes.Headers.Vary, StringComparer.OrdinalIgnoreCase);
            using (var doc = JsonDocument.Parse(await anonListRes.Content.ReadAsStringAsync(ct)))
            {
                Assert.Single(doc.RootElement.EnumerateArray());
                Assert.Equal(globalAvisoId, doc.RootElement[0].GetProperty("id").GetInt64());
            }

            using var c1ListReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/avisos");
            c1ListReq.Headers.Add("X-Test-Role", "CLIENTE");
            c1ListReq.Headers.Add("X-Test-UserId", cliente1Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
            using var c1ListRes = await client.SendAsync(c1ListReq, ct);
            Assert.Equal(HttpStatusCode.OK, c1ListRes.StatusCode);
            AssertPrivateNoStore(c1ListRes);
            using (var doc = JsonDocument.Parse(await c1ListRes.Content.ReadAsStringAsync(ct)))
            {
                Assert.Equal(2, doc.RootElement.GetArrayLength());
            }

            using var c2ListReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/avisos");
            c2ListReq.Headers.Add("X-Test-Role", "CLIENTE");
            c2ListReq.Headers.Add("X-Test-UserId", cliente2Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
            using var c2ListRes = await client.SendAsync(c2ListReq, ct);
            Assert.Equal(HttpStatusCode.OK, c2ListRes.StatusCode);
            using (var doc = JsonDocument.Parse(await c2ListRes.Content.ReadAsStringAsync(ct)))
            {
                Assert.Single(doc.RootElement.EnumerateArray());
                Assert.Equal(globalAvisoId, doc.RootElement[0].GetProperty("id").GetInt64());
            }

            // 3. PATCH /api/v1/avisos/{id}/leer: anti-IDOR 404, role checks, and success.
            using var anonPatchReq = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/avisos/{personalAvisoId}/leer");
            using var anonPatchRes = await TestCsrfClientHelper.SendWithCsrfAsync(client, anonPatchReq, ct);
            Assert.Equal(HttpStatusCode.Unauthorized, anonPatchRes.StatusCode);

            using var adminPatchReq = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/avisos/{personalAvisoId}/leer");
            adminPatchReq.Headers.Add("X-Test-Role", "ADMIN");
            adminPatchReq.Headers.Add("X-Test-UserId", adminId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            using var adminPatchRes = await TestCsrfClientHelper.SendWithCsrfAsync(client, adminPatchReq, ct);
            Assert.Equal(HttpStatusCode.Forbidden, adminPatchRes.StatusCode);

            using var c2IdorReq = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/avisos/{personalAvisoId}/leer");
            c2IdorReq.Headers.Add("X-Test-Role", "CLIENTE");
            c2IdorReq.Headers.Add("X-Test-UserId", cliente2Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
            using var c2IdorRes = await TestCsrfClientHelper.SendWithCsrfAsync(client, c2IdorReq, ct);
            Assert.Equal(HttpStatusCode.NotFound, c2IdorRes.StatusCode);

            using var c1GlobalReq = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/avisos/{globalAvisoId}/leer");
            c1GlobalReq.Headers.Add("X-Test-Role", "CLIENTE");
            c1GlobalReq.Headers.Add("X-Test-UserId", cliente1Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
            using var c1GlobalRes = await TestCsrfClientHelper.SendWithCsrfAsync(client, c1GlobalReq, ct);
            Assert.Equal(HttpStatusCode.NotFound, c1GlobalRes.StatusCode);

            using var c1ReadReq = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/avisos/{personalAvisoId}/leer");
            c1ReadReq.Headers.Add("X-Test-Role", "CLIENTE");
            c1ReadReq.Headers.Add("X-Test-UserId", cliente1Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
            using var c1ReadRes = await TestCsrfClientHelper.SendWithCsrfAsync(client, c1ReadReq, ct);
            Assert.Equal(HttpStatusCode.OK, c1ReadRes.StatusCode);
            AssertPrivateNoStore(c1ReadRes);
            using (var doc = JsonDocument.Parse(await c1ReadRes.Content.ReadAsStringAsync(ct)))
            {
                Assert.True(doc.RootElement.GetProperty("leido").GetBoolean());
            }

            // 4. GET /api/v1/admin/avisos/outbox: filters, non-null limite_mensual, private/no-store, and ZERO PII.
            using var outboxReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/avisos/outbox?page=1&page_size=10&estado=FALLIDO&prioridad=P2");
            outboxReq.Headers.Add("X-Test-Role", "ADMIN");
            outboxReq.Headers.Add("X-Test-UserId", adminId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            using var outboxRes = await client.SendAsync(outboxReq, ct);
            Assert.Equal(HttpStatusCode.OK, outboxRes.StatusCode);
            AssertPrivateNoStore(outboxRes);

            var outboxBody = await outboxRes.Content.ReadAsStringAsync(ct);
            Assert.DoesNotContain("destinatario_email", outboxBody, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cuerpo_texto", outboxBody, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("secreto.cliente@uaq.mx", outboxBody, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("CUERPO_ULTRA_SECRETO_12345", outboxBody, StringComparison.Ordinal);

            using var outboxDoc = JsonDocument.Parse(outboxBody);
            Assert.Equal(1, outboxDoc.RootElement.GetProperty("total").GetInt64());
            var item = outboxDoc.RootElement.GetProperty("items")[0];
            Assert.Equal(outboxId, item.GetProperty("id").GetInt64());
            Assert.Contains("[email-redactado]", item.GetProperty("ultimo_error").GetString(), StringComparison.Ordinal);
            var prov = outboxDoc.RootElement.GetProperty("proveedores")[0];
            Assert.Equal("Mailpit", prov.GetProperty("proveedor").GetString());
            var expectedMonthLimit = 300 * DateTime.DaysInMonth(
                Harrys.Api.Common.Time.ZonaHorariaMx.HoyMx(TimeProvider.System).Year,
                Harrys.Api.Common.Time.ZonaHorariaMx.HoyMx(TimeProvider.System).Month);
            Assert.Equal(expectedMonthLimit, prov.GetProperty("limite_mensual").GetInt32());

            // PR11-W4: Huge page must return 400 (no int overflow -> 500).
            using var overflowReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/avisos/outbox?page=21474838&page_size=100");
            overflowReq.Headers.Add("X-Test-Role", "ADMIN");
            overflowReq.Headers.Add("X-Test-UserId", adminId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            using var overflowRes = await client.SendAsync(overflowReq, ct);
            Assert.Equal(HttpStatusCode.BadRequest, overflowRes.StatusCode);

            // Bad query param returns 400.
            using var badQueryReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/avisos/outbox?estado=NO_EXISTE");
            badQueryReq.Headers.Add("X-Test-Role", "ADMIN");
            badQueryReq.Headers.Add("X-Test-UserId", adminId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            using var badQueryRes = await client.SendAsync(badQueryReq, ct);
            Assert.Equal(HttpStatusCode.BadRequest, badQueryRes.StatusCode);
            using var badDoc = JsonDocument.Parse(await badQueryRes.Content.ReadAsStringAsync(ct));
            Assert.Equal(ErrorCodes.ValidacionInvalida, badDoc.RootElement.GetProperty("code").GetString());
        }
        finally
        {
            await CleanupOwnerAsync(ownerCs);
        }
    }

    private static SmtpOptions SingleProviderOptions(int dailyLimit, int batchSize = 20) => new()
    {
        P1Reserve = 0,
        AdminAlertThresholdPercent = 80,
        OutboxBatchSize = batchSize,
        OutboxLeaseMinutes = 2,
        Providers =
        [
            new SmtpProviderOptions
            {
                Name = "Primary",
                Host = "localhost",
                Port = 1025,
                UseStartTls = false,
                DailyLimit = dailyLimit,
                QuotaReset = "00:00 UTC",
            },
        ],
    };

    private static NotificationOutboxService CreateNotifier(
        HarrysDbContext db,
        string appCs,
        IOptions<SmtpOptions> options,
        TimeProvider timeProvider)
    {
        var services = new ServiceCollection();
        services.AddDbContext<HarrysDbContext>(o => o.UseNpgsql(appCs));
        var provider = services.BuildServiceProvider();
        return new NotificationOutboxService(
            db,
            provider.GetRequiredService<IServiceScopeFactory>(),
            options,
            timeProvider);
    }

    private static HarrysDbContext CreateContext(string connectionString) =>
        new(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(connectionString).Options);

    private static async Task<(long AdminId, long Cliente1Id)> PrepareCleanDbAsync(string ownerCs, DateTimeOffset now, CancellationToken ct)
    {
        var (adminId, cliente1Id, _) = await PrepareCleanDbWithTwoClientesAsync(ownerCs, now, ct);
        return (adminId, cliente1Id);
    }

    private static async Task<(long AdminId, long Cliente1Id, long Cliente2Id)> PrepareCleanDbWithTwoClientesAsync(
        string ownerCs,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var ownerDb = CreateContext(ownerCs);
        await ownerDb.Database.MigrateAsync(ct);
        await TruncateTablesAsync(ownerDb, ct);

        ownerDb.ConfiguracionesSistema.Add(new ConfiguracionSistema
        {
            DatosBancariosJson = "{}",
            PuntoFijo = "Campus",
            DepuracionCorreosDias = 30,
            ActualizadoEn = now,
        });

        var admin = new Usuario
        {
            Rol = "ADMIN",
            Activo = true,
            CreadoEn = now,
            ActualizadoEn = now,
        };
        var cliente1 = new Usuario
        {
            Rol = "CLIENTE",
            Activo = true,
            CreadoEn = now,
            ActualizadoEn = now,
        };
        var cliente2 = new Usuario
        {
            Rol = "CLIENTE",
            Activo = true,
            CreadoEn = now,
            ActualizadoEn = now,
        };
        ownerDb.Usuarios.AddRange(admin, cliente1, cliente2);
        await ownerDb.SaveChangesAsync(ct);
        return (admin.Id, cliente1.Id, cliente2.Id);
    }

    private static async Task CleanupOwnerAsync(string ownerCs)
    {
        await using var ownerDb = CreateContext(ownerCs);
        await TruncateTablesAsync(ownerDb, CancellationToken.None);
    }

    private static Task<int> TruncateTablesAsync(HarrysDbContext db, CancellationToken ct) =>
        db.Database.ExecuteSqlRawAsync(
            "TRUNCATE TABLE aviso_in_app, email_outbox, email_proveedor_uso, registro_auditoria, configuracion_sistema, usuario RESTART IDENTITY CASCADE",
            ct);

    private static void AssertPrivateNoStore(HttpResponseMessage response)
    {
        var cc = response.Headers.CacheControl;
        Assert.NotNull(cc);
        Assert.True(cc.Private);
        Assert.True(cc.NoStore);
    }

    private static (string OwnerCs, string AppCs) LoadConnectionStrings()
    {
        var env = new Dictionary<string, string>(StringComparer.Ordinal);
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, ".env");
            if (File.Exists(candidate))
            {
                foreach (var line in File.ReadAllLines(candidate))
                {
                    var trimmed = line.Trim();
                    if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith('#'))
                    {
                        continue;
                    }

                    var eq = trimmed.IndexOf('=', StringComparison.Ordinal);
                    if (eq > 0)
                    {
                        env[trimmed[..eq].Trim()] = trimmed[(eq + 1)..].Trim().Trim('"');
                    }
                }

                break;
            }

            dir = dir.Parent;
        }

        var host = Environment.GetEnvironmentVariable("TEST_PG_HOST") ?? "127.0.0.1";
        var port = Environment.GetEnvironmentVariable("TEST_PG_PORT") ?? "5433";
        var db = Environment.GetEnvironmentVariable("POSTGRES_DB") ?? env["POSTGRES_DB"];
        var ownerPass = Environment.GetEnvironmentVariable("HARRYS_OWNER_PASSWORD") ?? env["HARRYS_OWNER_PASSWORD"];
        var appPass = Environment.GetEnvironmentVariable("HARRYS_APP_PASSWORD") ?? env["HARRYS_APP_PASSWORD"];

        return (
            Environment.GetEnvironmentVariable("CONNECTION_STRINGS__MIGRATIONS")
                ?? $"Host={host};Port={port};Database={db};Username=harrys_owner;Password={ownerPass}",
            Environment.GetEnvironmentVariable("CONNECTION_STRINGS__DEFAULT")
                ?? $"Host={host};Port={port};Database={db};Username=harrys_app;Password={appPass}");
    }
}
