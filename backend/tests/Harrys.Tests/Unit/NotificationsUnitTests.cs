using Harrys.Api.Common.Email;
using Harrys.Api.Modules.Notifications.Models;
using Harrys.Api.Modules.Notifications.Services;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Harrys.Tests.Unit;

public sealed class NotificationsUnitTests
{
    [Theory]
    [InlineData("victim@harrys.local\r\nBcc: attacker@evil.com")]
    [InlineData("subject\nInjected: header")]
    [InlineData("subject\0null")]
    public void EnsureNoCrLfRejectsHeaderInjection(string maliciousValue)
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            EmailHeaderValidator.EnsureNoCrLf(maliciousValue, "Subject"));

        Assert.Contains("PS-19", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildFixedHtmlTemplateHtmlEncodesSubjectAndBody()
    {
        var html = EmailHeaderValidator.BuildFixedHtmlTemplate(
            "Alerta <script>alert(1)</script>",
            "Linea 1 <b>x</b>\r\nLinea 2 & ok");

        Assert.DoesNotContain("<script>", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<b>x</b>", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html, StringComparison.Ordinal);
        Assert.Contains("Linea 1 &lt;b&gt;x&lt;/b&gt;<br />Linea 2 &amp; ok", html, StringComparison.Ordinal);
    }

    [Fact]
    public void SanitizeErrorWithoutPiiRedactsEmailsRemovesCrLfAndTruncates()
    {
        var longPadding = new string('x', 600);
        var raw = $"550 user cliente@uaq.mx\r\ncc admin@harrys.local failed {longPadding}";

        var sanitized = EmailHeaderValidator.SanitizeErrorWithoutPii(raw, "cliente@uaq.mx");

        Assert.DoesNotContain("cliente@uaq.mx", sanitized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("admin@harrys.local", sanitized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain('\r', sanitized);
        Assert.DoesNotContain('\n', sanitized);
        Assert.DoesNotContain('\0', sanitized);
        Assert.Equal(500, sanitized.Length);
        Assert.Contains("[email-redactado]", sanitized, StringComparison.Ordinal);
    }

    [Fact]
    public void ValidateForEnvironmentEnforcesStartTlsOnlyInProduction()
    {
        var options = new SmtpOptions
        {
            From = "no-reply@harrys.local",
            FromName = "Harry'S",
            Providers =
            [
                new SmtpProviderOptions
                {
                    Name = "Mailpit",
                    Host = "localhost",
                    Port = 1025,
                    UseStartTls = false,
                    DailyLimit = 300,
                },
            ],
        };

        SmtpOptionsValidator.ValidateForEnvironment(options, allowInsecureLocalSmtp: true);

        var ex = Assert.Throws<InvalidOperationException>(() =>
            SmtpOptionsValidator.ValidateForEnvironment(options, allowInsecureLocalSmtp: false));
        Assert.Contains("PS-31", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ValidateForEnvironmentRejectsDuplicateProvidersInvalidLimitsAndMalformedFromOrQuotaReset()
    {
        var duplicate = new SmtpOptions
        {
            Providers =
            [
                new SmtpProviderOptions { Name = "Brevo", Host = "a", Port = 587, UseStartTls = true, DailyLimit = 100 },
                new SmtpProviderOptions { Name = "brevo", Host = "b", Port = 587, UseStartTls = true, DailyLimit = 100 },
            ],
        };

        Assert.Throws<InvalidOperationException>(() =>
            SmtpOptionsValidator.ValidateForEnvironment(duplicate, allowInsecureLocalSmtp: false));

        var badMonthly = new SmtpOptions
        {
            Providers =
            [
                new SmtpProviderOptions { Name = "Brevo", Host = "a", Port = 587, UseStartTls = true, DailyLimit = 100, MonthlyLimit = 0 },
            ],
        };

        Assert.Throws<InvalidOperationException>(() =>
            SmtpOptionsValidator.ValidateForEnvironment(badMonthly, allowInsecureLocalSmtp: false));

        var badFrom = new SmtpOptions { From = "not-an-email" };
        Assert.Throws<InvalidOperationException>(() =>
            SmtpOptionsValidator.ValidateForEnvironment(badFrom, allowInsecureLocalSmtp: true));

        var displayFrom = new SmtpOptions { From = "Harry'S <ops@harrys.local>" };
        Assert.Throws<InvalidOperationException>(() =>
            SmtpOptionsValidator.ValidateForEnvironment(displayFrom, allowInsecureLocalSmtp: true));

        var badQuotaReset = new SmtpOptions
        {
            Providers =
            [
                new SmtpProviderOptions { Name = "Brevo", Host = "a", Port = 587, UseStartTls = true, DailyLimit = 100, QuotaReset = "99:99 Bad/Zone" },
            ],
        };
        Assert.Throws<InvalidOperationException>(() =>
            SmtpOptionsValidator.ValidateForEnvironment(badQuotaReset, allowInsecureLocalSmtp: true));
    }

    [Fact]
    public void SmtpOptionsBinderSupportsEnvExampleSnakeCaseAndOrdering()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SMTP:FROM"] = "ops@harrys.local",
                ["SMTP:FROM_NAME"] = "Harry'S Ops",
                ["SMTP:P1_RESERVE"] = "35",
                ["SMTP:ANONYMOUS_DAILY_CAP_PERCENT"] = "40",
                ["SMTP:ADMIN_ALERT_THRESHOLD_PERCENT"] = "80",
                ["SMTP:ENABLE_OUTBOX_WORKER"] = "false",
                ["SMTP:PROVIDERS:1:NAME"] = "Mailjet",
                ["SMTP:PROVIDERS:1:HOST"] = "in-v3.mailjet.com",
                ["SMTP:PROVIDERS:1:PORT"] = "587",
                ["SMTP:PROVIDERS:1:USE_STARTTLS"] = "true",
                ["SMTP:PROVIDERS:1:DAILY_LIMIT"] = "200",
                ["SMTP:PROVIDERS:1:MONTHLY_LIMIT"] = "6000",
                ["SMTP:PROVIDERS:1:QUOTA_RESET"] = "00:00 UTC",
                ["SMTP:PROVIDERS:0:NAME"] = "Brevo",
                ["SMTP:PROVIDERS:0:HOST"] = "smtp-relay.brevo.com",
                ["SMTP:PROVIDERS:0:PORT"] = "587",
                ["SMTP:PROVIDERS:0:USE_STARTTLS"] = "true",
                ["SMTP:PROVIDERS:0:DAILY_LIMIT"] = "300",
                ["SMTP:PROVIDERS:0:MONTHLY_LIMIT"] = "",
                ["SMTP:PROVIDERS:0:QUOTA_RESET"] = "00:00 America/Mexico_City",
            })
            .Build();

        var options = SmtpOptionsBinder.Bind(config);

        Assert.Equal("ops@harrys.local", options.From);
        Assert.Equal("Harry'S Ops", options.FromName);
        Assert.Equal(35, options.P1Reserve);
        Assert.False(options.EnableOutboxWorker);
        Assert.Equal(2, options.Providers.Count);
        Assert.Equal("Brevo", options.Providers[0].Name);
        Assert.Null(options.Providers[0].MonthlyLimit);
        Assert.Equal("00:00 America/Mexico_City", options.Providers[0].QuotaReset);
        Assert.Equal("Mailjet", options.Providers[1].Name);
        Assert.Equal(6000, options.Providers[1].MonthlyLimit);
    }

    [Fact]
    public void SmtpOptionsBinderAndConnectionStringHelperSupportSecretFilesPerPs30()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"harrys-secret-{Guid.NewGuid():N}.txt");
        File.WriteAllText(tempFile, "secret-value-2026\r\n");

        try
        {
            var smtpConfig = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["SMTP:PROVIDERS:0:NAME"] = "Brevo",
                    ["SMTP:PROVIDERS:0:HOST"] = "smtp-relay.brevo.com",
                    ["SMTP:PROVIDERS:0:PORT"] = "587",
                    ["SMTP:PROVIDERS:0:USE_STARTTLS"] = "true",
                    ["SMTP:PROVIDERS:0:PASS_FILE"] = tempFile,
                    ["SMTP:PROVIDERS:0:DAILY_LIMIT"] = "300",
                    ["SMTP:PROVIDERS:0:QUOTA_RESET"] = "00:00 UTC",
                })
                .Build();

            var smtpOpts = SmtpOptionsBinder.Bind(smtpConfig);
            Assert.Equal("secret-value-2026", smtpOpts.Providers[0].Pass);

            var missingSmtpConfig = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["SMTP:PROVIDERS:0:NAME"] = "Brevo",
                    ["SMTP:PROVIDERS:0:HOST"] = "smtp-relay.brevo.com",
                    ["SMTP:PROVIDERS:0:PASS_FILE"] = $"{tempFile}.missing",
                })
                .Build();

            var smtpEx = Assert.Throws<InvalidOperationException>(() => SmtpOptionsBinder.Bind(missingSmtpConfig));
            Assert.Contains("PASS_FILE", smtpEx.Message, StringComparison.Ordinal);

            var csConfig = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["CONNECTION_STRINGS:DEFAULT_FILE"] = tempFile,
                })
                .Build();

            Assert.Equal(
                "secret-value-2026",
                Harrys.Api.Common.Configuration.ConnectionStringHelper.ResolveDefaultConnection(csConfig));

            var missingCsConfig = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["CONNECTION_STRINGS:DEFAULT_FILE"] = $"{tempFile}.missing",
                })
                .Build();

            var csEx = Assert.Throws<InvalidOperationException>(() =>
                Harrys.Api.Common.Configuration.ConnectionStringHelper.ResolveDefaultConnection(missingCsConfig));
            Assert.Contains("CONNECTION_STRINGS__DEFAULT_FILE", csEx.Message, StringComparison.Ordinal);
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }

    [Fact]
    public void QuotaScheduleHelperHandlesMexicoCityUtcCustomResetAndBackoff()
    {
        // 2026-12-27 05:30 UTC is 2026-12-26 23:30 America/Mexico_City (UTC-6).
        var lateNightMxUtc = new DateTimeOffset(2026, 12, 27, 5, 30, 0, TimeSpan.Zero);
        var mxWindow = QuotaScheduleHelper.ResolveWindow(lateNightMxUtc, "00:00 America/Mexico_City");

        Assert.Equal(new DateOnly(2026, 12, 26), mxWindow.FechaDia);
        Assert.Equal("2026-12", mxWindow.MesAnio);
        Assert.Equal(new DateTimeOffset(2026, 12, 27, 6, 0, 0, TimeSpan.Zero), mxWindow.NextDailyResetUtc);
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 6, 0, 0, TimeSpan.Zero), mxWindow.NextMonthlyResetUtc);

        // Before custom reset hour (02:00 UTC on 2027-01-01 at 01:30 UTC -> effective date is 2026-12-31).
        var beforeCustomReset = new DateTimeOffset(2027, 1, 1, 1, 30, 0, TimeSpan.Zero);
        var customWindow = QuotaScheduleHelper.ResolveWindow(beforeCustomReset, "02:00 UTC");

        Assert.Equal(new DateOnly(2026, 12, 31), customWindow.FechaDia);
        Assert.Equal("2026-12", customWindow.MesAnio);
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 2, 0, 0, TimeSpan.Zero), customWindow.NextDailyResetUtc);
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 2, 0, 0, TimeSpan.Zero), customWindow.NextMonthlyResetUtc);

        Assert.Equal(TimeSpan.FromMinutes(1), QuotaScheduleHelper.ComputeRetryDelay(1));
        Assert.Equal(TimeSpan.FromMinutes(5), QuotaScheduleHelper.ComputeRetryDelay(2));
        Assert.Equal(TimeSpan.FromMinutes(15), QuotaScheduleHelper.ComputeRetryDelay(3));
        Assert.Equal(TimeSpan.FromMinutes(15), QuotaScheduleHelper.ComputeRetryDelay(4));
    }

    [Fact]
    public void EmailTemplateSubjectsIdentifiesArcoAndAnonymousFlows()
    {
        Assert.True(EmailTemplateSubjects.IsArcoBajaConfirmation(EmailTemplateSubjects.ArcoBajaConfirmacion));
        Assert.False(EmailTemplateSubjects.IsArcoBajaConfirmation("Resumen de compra"));

        Assert.True(EmailTemplateSubjects.IsAnonymousFlowSubject("Código de verificación — Harry'S"));
        Assert.False(EmailTemplateSubjects.IsAnonymousFlowSubject("Recuperación de contraseña — Harry'S"));
        Assert.False(EmailTemplateSubjects.IsAnonymousFlowSubject("Alerta de seguridad: TOTP reiniciado por CLI"));
        Assert.False(EmailTemplateSubjects.IsAnonymousFlowSubject("Tu código 2FA OTP"));
        Assert.False(EmailTemplateSubjects.IsAnonymousFlowSubject("Pedido entregado"));
    }

    [Theory]
    [InlineData(452, "4.2.2 Mailbox full", EmailSendOutcome.TransientFailure)]
    [InlineData(452, "4.5.3 Too many recipients", EmailSendOutcome.TransientFailure)]
    [InlineData(421, "4.7.0 Too many messages in this session", EmailSendOutcome.TransientFailure)]
    [InlineData(451, "4.7.1 Rate limit exceeded", EmailSendOutcome.TransientFailure)]
    [InlineData(554, "5.7.1 Content mentions credit card offer", EmailSendOutcome.TransientFailure)]
    [InlineData(535, "5.7.8 Authentication credentials invalid", EmailSendOutcome.TransientFailure)]
    [InlineData(530, "5.7.0 Authentication required", EmailSendOutcome.TransientFailure)]
    [InlineData(503, "5.3.0 Server busy", EmailSendOutcome.TransientFailure)]
    [InlineData(552, "5.2.2 Mailbox quota exceeded", EmailSendOutcome.PermanentFailure)]
    [InlineData(552, "5.3.4 Message size limit exceeded", EmailSendOutcome.PermanentFailure)]
    [InlineData(550, "5.1.1 User unknown", EmailSendOutcome.PermanentFailure)]
    [InlineData(554, "5.7.1 Message rejected by policy", EmailSendOutcome.PermanentFailure)]
    [InlineData(452, "Daily sending limit exceeded", EmailSendOutcome.DailyQuotaExhausted)]
    [InlineData(535, "Monthly quota exceeded", EmailSendOutcome.MonthlyQuotaExhausted)]
    [InlineData(421, "Service temporarily unavailable", EmailSendOutcome.TransientFailure)]
    public void ClassifySmtpCommandOutcomeDistinguishesQuotaFromPerRecipientErrors(
        int statusCode,
        string message,
        EmailSendOutcome expected)
    {
        var actual = Harrys.Api.Infrastructure.Email.MailKitEmailSender.ClassifySmtpCommandOutcome(
            (MailKit.Net.Smtp.SmtpStatusCode)statusCode,
            message);

        Assert.Equal(expected, actual);
    }
}
