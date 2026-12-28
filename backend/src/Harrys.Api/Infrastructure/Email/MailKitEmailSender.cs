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

    // PR11-C3: Only unambiguous provider/account sending-quota exhaustion phrases may disable a shared SMTP relay.
    // Transient throttling ("rate limit exceeded", "too many messages") and unanchored words ("credit", "quota exceeded")
    // are intentionally excluded so temporary spikes or content rejections never take down the relay for 24h.
    private static readonly string[] AccountQuotaPhrases =
    [
        "daily limit",
        "daily quota",
        "daily sending limit",
        "daily sending quota",
        "monthly limit",
        "monthly quota",
        "monthly sending limit",
        "monthly sending quota",
        "sending limit exceeded",
        "sending quota exceeded",
        "account quota exceeded",
        "plan limit reached",
        "plan limit exceeded",
        "out of credits",
        "insufficient credits",
    ];

    private static readonly string[] RecipientOrMessagePermanentIndicators =
    [
        "5.1.1",
        "5.1.2",
        "5.1.3",
        "5.2.1",
        "5.2.2",
        "5.2.3",
        "5.3.4",
        "5.4.4",
        "5.5.0",
        "5.5.3",
        "user unknown",
        "no such user",
        "does not exist",
        "invalid address",
        "mailbox not found",
        "mailbox quota exceeded",
        "message size",
        "size limit",
        "rejected by policy",
    ];

    [LoggerMessage(Level = LogLevel.Warning, Message = "SMTP quota exhausted for provider {Provider}: {Error}")]
    private partial void LogQuotaExhausted(string provider, string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SMTP transient failure for provider {Provider}: {Error}")]
    private partial void LogTransientFailure(string provider, string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SMTP permanent failure for provider {Provider}: {Error}")]
    private partial void LogPermanentFailure(string provider, string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SMTP disconnect failed after accepted send for provider {Provider}: {Error}")]
    private partial void LogDisconnectAfterSendFailed(string provider, string error);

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

        var allowInsecureLocal = environment.IsDevelopment() || environment.IsEnvironment("Testing");
        if (!allowInsecureLocal && !provider.UseStartTls)
        {
            throw new InvalidOperationException(
                $"PS-31: El proveedor SMTP '{provider.Name}' requiere USE_STARTTLS=true fuera de Development/Testing.");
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
            LogPermanentFailure(provider.Name, sanitized);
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

        var sendAccepted = false;
        try
        {
            await client.ConnectAsync(provider.Host, provider.Port, socketOptions, ct);

            if (!string.IsNullOrWhiteSpace(provider.User))
            {
                await client.AuthenticateAsync(provider.User, provider.Pass ?? string.Empty, ct);
            }

            await client.SendAsync(new SendRequest(mimeMessage), ct);
            sendAccepted = true;
        }
        catch (SmtpCommandException ex)
        {
            var sanitized = EmailHeaderValidator.SanitizeErrorWithoutPii(ex.Message, message.ToEmail);
            var outcome = ClassifySmtpCommandOutcome(ex.StatusCode, ex.Message);
            if (outcome is EmailSendOutcome.DailyQuotaExhausted or EmailSendOutcome.MonthlyQuotaExhausted)
            {
                LogQuotaExhausted(provider.Name, sanitized);
            }
            else if (outcome == EmailSendOutcome.PermanentFailure)
            {
                LogPermanentFailure(provider.Name, sanitized);
            }
            else
            {
                LogTransientFailure(provider.Name, sanitized);
            }

            return new EmailSendResult(outcome, sanitized);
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

        if (sendAccepted)
        {
            // PR11-W1: Disconnect errors after 250 OK must NOT trigger retries/double-sends.
            try
            {
                await client.DisconnectAsync(quit: true, CancellationToken.None);
            }
            catch (Exception ex) when (ex is
                SmtpCommandException or
                SmtpProtocolException or
                ServiceNotConnectedException or
                IOException or
                SocketException or
                TimeoutException)
            {
                var sanitized = EmailHeaderValidator.SanitizeErrorWithoutPii(ex.Message, message.ToEmail);
                LogDisconnectAfterSendFailed(provider.Name, sanitized);
            }
        }

        return new EmailSendResult(EmailSendOutcome.Sent);
    }

    public static EmailSendOutcome ClassifySmtpCommandOutcome(SmtpStatusCode statusCode, string? message)
    {
        var code = (int)statusCode;
        var text = message ?? string.Empty;

        // 1. Strict provider/account quota exhaustion takes precedence (even if message mentions "recipients").
        if (code is 421 or 450 or 451 or 452 or 535 or 550 or 552 or 554)
        {
            foreach (var phrase in AccountQuotaPhrases)
            {
                if (text.Contains(phrase, StringComparison.OrdinalIgnoreCase))
                {
                    return text.Contains("monthly", StringComparison.OrdinalIgnoreCase)
                        ? EmailSendOutcome.MonthlyQuotaExhausted
                        : EmailSendOutcome.DailyQuotaExhausted;
                }
            }
        }

        // 2. PR11-R2-S1: Provider auth/config/gateway/server 5xx errors must retry instead of purging P1/ARCO payloads.
        if (code is 502 or 503 or 504 or 530 or 534 or 535)
        {
            return EmailSendOutcome.TransientFailure;
        }

        // 3. Explicit per-recipient / per-message permanent errors fail fast (PS-49).
        if (code is >= 500 and < 600)
        {
            foreach (var indicator in RecipientOrMessagePermanentIndicators)
            {
                if (text.Contains(indicator, StringComparison.OrdinalIgnoreCase))
                {
                    return EmailSendOutcome.PermanentFailure;
                }
            }
        }

        // 4. All other 4xx / unknown 5xx responses are treated as transient retries rather than destroying queued payloads.
        return EmailSendOutcome.TransientFailure;
    }
}
