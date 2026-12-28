using System.Net;
using System.Text.RegularExpressions;

namespace Harrys.Api.Common.Email;

public static partial class EmailHeaderValidator
{
    private const int MaxSanitizedErrorLength = 500;

    [GeneratedRegex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex EmailAddressRegex();

    public static void EnsureNoCrLf(string? value, string fieldName)
    {
        if (value is null)
        {
            return;
        }

        if (value.Contains('\r', StringComparison.Ordinal) ||
            value.Contains('\n', StringComparison.Ordinal) ||
            value.Contains('\0', StringComparison.Ordinal))
        {
            throw new ArgumentException($"El campo '{fieldName}' contiene caracteres de control no permitidos (PS-19).", fieldName);
        }
    }

    public static string BuildFixedHtmlTemplate(string subject, string plainTextBody)
    {
        var safeSubject = WebUtility.HtmlEncode(subject);
        var safeBody = WebUtility.HtmlEncode(plainTextBody)
            .Replace("\r\n", "<br />", StringComparison.Ordinal)
            .Replace("\n", "<br />", StringComparison.Ordinal)
            .Replace("\r", "<br />", StringComparison.Ordinal);

        return $"<!DOCTYPE html><html lang=\"es\"><head><meta charset=\"utf-8\" /><title>{safeSubject}</title></head>" +
               "<body style=\"font-family:sans-serif;background:#f4f0e5;color:#11263b;padding:24px;\">" +
               "<main style=\"max-width:560px;margin:0 auto;background:#ffffff;border:1px solid #11263b;padding:24px;\">" +
               $"<h1 style=\"font-size:18px;margin:0 0 16px;\">{safeSubject}</h1>" +
               $"<p style=\"font-size:14px;line-height:1.5;margin:0;\">{safeBody}</p>" +
               "<hr style=\"border:none;border-top:1px solid #d7d2c6;margin:24px 0 12px;\" />" +
               "<p style=\"font-size:12px;color:#526171;margin:0;\">Harry&apos;S — Notificación transaccional automática.</p>" +
               "</main></body></html>";
    }

    public static string SanitizeErrorWithoutPii(string? rawError, string? recipientEmail)
    {
        if (string.IsNullOrWhiteSpace(rawError))
        {
            return "Error SMTP no especificado.";
        }

        var sanitized = rawError;
        if (!string.IsNullOrWhiteSpace(recipientEmail))
        {
            sanitized = sanitized.Replace(recipientEmail.Trim(), "[email-redactado]", StringComparison.OrdinalIgnoreCase);
        }

        sanitized = EmailAddressRegex().Replace(sanitized, "[email-redactado]");
        sanitized = sanitized
            .Replace('\r', ' ')
            .Replace('\n', ' ')
            .Replace('\0', ' ')
            .Trim();

        return sanitized.Length <= MaxSanitizedErrorLength
            ? sanitized
            : sanitized[..MaxSanitizedErrorLength];
    }
}
