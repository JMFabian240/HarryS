using System.Globalization;
using System.Net;
using DnsClient;

namespace Harrys.Api.Modules.Auth.Services;

/// <summary>
/// Validates email domains via DNS MX with RFC 7505 null-MX rejection and RFC 5321 A/AAAA fallback (RF-02, CA-02).
/// Fails closed on DNS errors and enforces a single shared lookup budget.
/// </summary>
public sealed partial class DnsClientMxValidator(
    ILookupClient lookupClient,
    ILogger<DnsClientMxValidator> logger) : IDnsMxValidator
{
    private static readonly IdnMapping Idn = new() { UseStd3AsciiRules = true };
    private static readonly TimeSpan TotalLookupBudget = TimeSpan.FromSeconds(4);

    [LoggerMessage(Level = LogLevel.Warning, Message = "DNS lookup failed for email domain validation ({ErrorType})")]
    private static partial void LogDnsFailure(ILogger logger, string errorType);

    public async Task<bool> HasValidMailDomainAsync(string? email, CancellationToken ct = default)
    {
        var domain = ExtractAsciiDomain(email);
        if (domain is null)
        {
            return false;
        }

        using var budgetCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budgetCts.CancelAfter(TotalLookupBudget);
        var lookupCt = budgetCts.Token;

        try
        {
            var mxResponse = await lookupClient.QueryAsync(domain, QueryType.MX, cancellationToken: lookupCt);
            if (mxResponse.HasError)
            {
                return false;
            }

            if (mxResponse.Header.ResponseCode != DnsHeaderResponseCode.NoError)
            {
                return false;
            }

            var mxRecords = mxResponse.Answers.MxRecords().ToList();
            if (mxRecords.Count > 0)
            {
                // RFC 7505: a single MX record with exchange "." explicitly declares the domain accepts no mail.
                if (mxRecords.Count == 1 && IsNullMxExchange(mxRecords[0].Exchange.Value))
                {
                    return false;
                }

                return mxRecords.Any(r => !IsNullMxExchange(r.Exchange.Value));
            }

            // RFC 5321 §5.1 fallback to A / AAAA only on NOERROR with zero MX answers.
            var aResponse = await lookupClient.QueryAsync(domain, QueryType.A, cancellationToken: lookupCt);
            if (!aResponse.HasError && aResponse.Answers.ARecords().Any())
            {
                return true;
            }

            var aaaaResponse = await lookupClient.QueryAsync(domain, QueryType.AAAA, cancellationToken: lookupCt);
            return !aaaaResponse.HasError && aaaaResponse.Answers.AaaaRecords().Any();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (ArgumentException ex)
        {
            LogDnsFailure(logger, ex.GetType().Name);
            return false;
        }
        catch (DnsResponseException ex)
        {
            LogDnsFailure(logger, ex.GetType().Name);
            return false;
        }
        catch (OperationCanceledException ex)
        {
            LogDnsFailure(logger, ex.GetType().Name);
            return false;
        }
    }

    private static bool IsNullMxExchange(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) || string.Equals(trimmed, ".", StringComparison.Ordinal);
    }

    private static string? ExtractAsciiDomain(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        var trimmed = email.Trim();
        if (trimmed.Any(char.IsControl))
        {
            return null;
        }

        var atIndex = trimmed.IndexOf('@');
        if (atIndex <= 0 || atIndex == trimmed.Length - 1 || trimmed.LastIndexOf('@') != atIndex)
        {
            return null;
        }

        var rawDomain = trimmed[(atIndex + 1)..].Trim();
        if (rawDomain.Contains("..", StringComparison.Ordinal))
        {
            return null;
        }

        if (rawDomain.EndsWith('.'))
        {
            rawDomain = rawDomain[..^1];
        }

        if (rawDomain.Length is 0 or > 253 ||
            rawDomain.Any(char.IsWhiteSpace) ||
            rawDomain.StartsWith('.') ||
            rawDomain.StartsWith('[') ||
            rawDomain.EndsWith(']') ||
            !rawDomain.Contains('.', StringComparison.Ordinal) ||
            string.Equals(rawDomain, "localhost", StringComparison.OrdinalIgnoreCase) ||
            rawDomain.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase) ||
            IPAddress.TryParse(rawDomain, out _))
        {
            return null;
        }

        try
        {
            var ascii = Idn.GetAscii(rawDomain).ToLowerInvariant();
            if (ascii.Length is 0 or > 253 || IPAddress.TryParse(ascii, out _))
            {
                return null;
            }

            var labels = ascii.Split('.');
            if (labels.Length < 2)
            {
                return null;
            }

            foreach (var label in labels)
            {
                if (label.Length is 0 or > 63 ||
                    label.StartsWith('-') ||
                    label.EndsWith('-'))
                {
                    return null;
                }

                foreach (var ch in label)
                {
                    if (!char.IsAsciiLetterLower(ch) && !char.IsAsciiDigit(ch) && ch != '-')
                    {
                        return null;
                    }
                }
            }

            return ascii;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
