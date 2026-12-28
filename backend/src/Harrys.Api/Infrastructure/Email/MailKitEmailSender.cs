using System.Net.Sockets;
using Harrys.Api.Common.Email;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Harrys.Api.Infrastructure.Email;

public sealed partial class MailKitEmailSender(
    IOptions<SmtpOptions> smtpOptions,
    IHostEnvironment environment,
    ILogger<MailKitEmailSender> logger) : IEmailSender
{
    private const int SmtpTimeoutMs = 15_000;

    private static readonly string[] QuotaKeywords =
    [
        "limit",
        "quota",
        "exceeded",
        "daily",
        "monthly",
        "too many",
    ];

    [LoggerMessage(Level = LogLevel.Warning, Message = "SMTP quota exhausted for provider {Provider}: {Error}")]
    private partial void LogQuotaExhausted(string provider, string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SMTP transient failure for provider {Provider}: {Error}")]
    private partial void LogTransientFailure(string provider, string error);

    public async Task<EmailSendResult> SendAsync(
        SmtpProviderOptions provider,
        EmailMessage message,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(message);

        var options = smtpOptions.Value;
        EmailHeaderValidator.EnsureNoCrLf(options.From, "SMTP:From");
        EmailHeaderValidator.EnsureNoCrLf(options.FromName, "SMTP:FromName");
        EmailHeaderValidator.EnsureNoCrLf(message.ToEmail, "ToEmail");
        EmailHeaderValidator.EnsureNoCrLf(message.Subject, "Subject");

        if (!environment.IsDevelopment() && !provider.UseStartTls)
        {
            throw new InvalidOperationException(
                $"PS-31: El proveedor SMTP '{provider.Name}' requiere USE_STARTTLS=true fuera de Development.");
        }

        using var mimeMessage = new MimeMessage();
        try
        {
            mimeMessage.From.Add(new MailboxAddress(options.FromName, options.From));
            mimeMessage.To.Add(MailboxAddress.Parse(message.ToEmail));
        }
        catch (ParseException ex)
        {
            var sanitized = EmailHeaderValidator.SanitizeErrorWithoutPii(ex.Message, message.ToEmail);
            LogTransientFailure(provider.Name, sanitized);
            return new EmailSendResult(EmailSendOutcome.PermanentFailure, sanitized);
        }

        mimeMessage.Subject = message.Subject;
        mimeMessage.Body = new BodyBuilder
        {
            TextBody = message.PlainTextBody,
            HtmlBody = EmailHeaderValidator.BuildFixedHtmlTemplate(message.Subject, message.PlainTextBody),
        }.ToMessageBody();

        using var client = new SmtpClient
        {
            Timeout = SmtpTimeoutMs,
        };

        var socketOptions = provider.UseStartTls
            ? SecureSocketOptions.StartTls
            : SecureSocketOptions.None;

        try
        {
            await client.ConnectAsync(provider.Host, provider.Port, socketOptions, ct);

            if (!string.IsNullOrWhiteSpace(provider.User))
            {
                await client.AuthenticateAsync(provider.User, provider.Pass ?? string.Empty, ct);
            }

            await client.SendAsync(new SendRequest(mimeMessage), ct);
            await client.DisconnectAsync(quit: true, ct);
            return new EmailSendResult(EmailSendOutcome.Sent);
        }
        catch (SmtpCommandException ex)
        {
            var sanitized = EmailHeaderValidator.SanitizeErrorWithoutPii(ex.Message, message.ToEmail);
            var quotaOutcome = ClassifyQuotaOutcome(ex);
            if (quotaOutcome is not null)
            {
                LogQuotaExhausted(provider.Name, sanitized);
                return new EmailSendResult(quotaOutcome.Value, sanitized);
            }

            LogTransientFailure(provider.Name, sanitized);
            return new EmailSendResult(EmailSendOutcome.TransientFailure, sanitized);
        }
        catch (Exception ex) when (ex is
            SmtpProtocolException or
            AuthenticationException or
            SslHandshakeException or
            ServiceNotConnectedException or
            ServiceNotAuthenticatedException or
            IOException or
            SocketException or
            TimeoutException)
        {
            var sanitized = EmailHeaderValidator.SanitizeErrorWithoutPii(ex.Message, message.ToEmail);
            LogTransientFailure(provider.Name, sanitized);
            return new EmailSendResult(EmailSendOutcome.TransientFailure, sanitized);
        }
    }

    private static EmailSendOutcome? ClassifyQuotaOutcome(SmtpCommandException ex)
    {
        var isMonthly = ex.Message.Contains("monthly", StringComparison.OrdinalIgnoreCase);

        if (ex.StatusCode is SmtpStatusCode.InsufficientStorage || (int)ex.StatusCode == 452)
        {
            return isMonthly ? EmailSendOutcome.MonthlyQuotaExhausted : EmailSendOutcome.DailyQuotaExhausted;
        }

        var code = (int)ex.StatusCode;
        if (code is 421 or 535 or 550 or 552 or 554)
        {
            foreach (var keyword in QuotaKeywords)
            {
                if (ex.Message.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                {
                    return isMonthly ? EmailSendOutcome.MonthlyQuotaExhausted : EmailSendOutcome.DailyQuotaExhausted;
                }
            }
        }

        return null;
    }
}
