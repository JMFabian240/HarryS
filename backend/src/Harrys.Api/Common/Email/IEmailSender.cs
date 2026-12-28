namespace Harrys.Api.Common.Email;

public sealed record EmailMessage(
    string ToEmail,
    string Subject,
    string PlainTextBody);

public enum EmailSendOutcome
{
    Sent = 0,
    DailyQuotaExhausted = 1,
    MonthlyQuotaExhausted = 2,
    TransientFailure = 3,
    PermanentFailure = 4,
}

public sealed record EmailSendResult(
    EmailSendOutcome Outcome,
    string? SanitizedError = null);

public interface IEmailSender
{
    Task<EmailSendResult> SendAsync(
        SmtpProviderOptions provider,
        EmailMessage message,
        CancellationToken ct = default);
}
