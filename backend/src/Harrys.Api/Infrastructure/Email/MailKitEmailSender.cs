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

    private static readonly string[] RecipientOrMessageErrorIndicators =
    [
        "4.2.2",
        "5.2.2",
        "5.2.3",
        "5.3.4",
        "4.5.3",
        "5.5.3",
        "mailbox",
        "recipient",
        "message size",
        "size limit",
        "user unknown",
        "no such user",
        "does not exist",
        "invalid address",
    ];

    private static readonly string[] AccountQuotaPhrases =
    [
        "daily limit",
        "daily quota",
        "daily sending",
        "monthly limit",
        "monthly quota",
        "monthly sending",
        "sending limit",
        "sending quota",
        "account quota",
        "plan limit",
        "credit",
        "rate limit exceeded",
        "too many messages",
        "quota exceeded",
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

        // PR11-C3: Never disable a shared SMTP relay for per-recipient/per-message errors (mailbox full, size limit, unknown user).
        foreach (var indicator in RecipientOrMessageErrorIndicators)
        {
            if (text.Contains(indicator, StringComparison.OrdinalIgnoreCase))
            {
                return code is >= 500 and < 600
                    ? EmailSendOutcome.PermanentFailure
                    : EmailSendOutcome.TransientFailure;
            }
        }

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

        // PR11-W5: Non-quota 5xx errors are permanent failures; fail fast so P1/ARCO payloads purge promptly.
        return code is >= 500 and < 600
            ? EmailSendOutcome.PermanentFailure
            : EmailSendOutcome.TransientFailure;
    }
}
