using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Harrys.Api.Modules.Auth.Models;

public sealed class AuthOptions
{
    public bool CookieSecure { get; set; } = true;

    public List<string> AllowedOrigins { get; set; } = [];

    public string? AllowedHosts { get; set; }

    public string? KeysRoot { get; set; }

    public string? DataProtectionCertPath { get; set; }

    public string? DataProtectionCertPassword { get; set; }

    public string? DataProtectionCertPasswordFile { get; set; }

    public string? SecurityEventHmacKey { get; set; }

    public string? SecurityEventHmacKeyFile { get; set; }

    public List<string> TrustedProxies { get; set; } = [];

    public string? ResolveDataProtectionCertPassword()
    {
        if (!string.IsNullOrEmpty(DataProtectionCertPassword))
        {
            return DataProtectionCertPassword;
        }

        if (!string.IsNullOrWhiteSpace(DataProtectionCertPasswordFile))
        {
            if (!File.Exists(DataProtectionCertPasswordFile))
            {
                throw new InvalidOperationException(
                    $"PS-45/PS-30 violation: DATA_PROTECTION__CERT_PASSWORD_FILE '{DataProtectionCertPasswordFile}' does not exist.");
            }

            return File.ReadAllText(DataProtectionCertPasswordFile).TrimEnd('\r', '\n');
        }

        return null;
    }

    public byte[] ResolveSecurityEventHmacKey(bool requireStrictEnvironment)
    {
        string? rawKey = null;
        if (!string.IsNullOrEmpty(SecurityEventHmacKey))
        {
            rawKey = SecurityEventHmacKey;
        }
        else if (!string.IsNullOrWhiteSpace(SecurityEventHmacKeyFile))
        {
            if (!File.Exists(SecurityEventHmacKeyFile))
            {
                throw new InvalidOperationException(
                    $"PS-47/PS-30 violation: SECURITY__EVENT_HMAC_KEY_FILE '{SecurityEventHmacKeyFile}' does not exist.");
            }

            rawKey = File.ReadAllText(SecurityEventHmacKeyFile).TrimEnd('\r', '\n');
        }

        if (!string.IsNullOrEmpty(rawKey))
        {
            var keyBytes = Encoding.UTF8.GetBytes(rawKey);
            if (keyBytes.Length < 32)
            {
                throw new InvalidOperationException(
                    "PS-47 violation: SECURITY__EVENT_HMAC_KEY must be at least 32 bytes.");
            }

            return keyBytes;
        }

        if (requireStrictEnvironment)
        {
            throw new InvalidOperationException(
                "PS-47 violation: SECURITY__EVENT_HMAC_KEY or SECURITY__EVENT_HMAC_KEY_FILE is required in non-Development/Testing environments.");
        }

        return Encoding.UTF8.GetBytes("harrys-dev-only-event-hmac-key-not-for-production-2026");
    }
}

public static class AuthOptionsBinder
{
    public static AuthOptions Bind(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var options = new AuthOptions();
        Apply(configuration, options);
        return options;
    }

    public static void Apply(IConfiguration configuration, AuthOptions options)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(options);

        var rawCookieSecure = Resolve(configuration, "AUTH:COOKIE_SECURE", "AUTH__COOKIE_SECURE");
        if (!string.IsNullOrWhiteSpace(rawCookieSecure))
        {
            if (!bool.TryParse(rawCookieSecure.Trim(), out var parsedSecure))
            {
                throw new InvalidOperationException("AUTH__COOKIE_SECURE debe ser 'true' o 'false'.");
            }

            options.CookieSecure = parsedSecure;
        }

        var rawOrigins = Resolve(configuration, "AUTH:ALLOWED_ORIGINS", "AUTH__ALLOWED_ORIGINS");
        if (!string.IsNullOrWhiteSpace(rawOrigins))
        {
            options.AllowedOrigins = rawOrigins
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(entry => NormalizeOrigin(entry)
                    ?? throw new InvalidOperationException($"AUTH__ALLOWED_ORIGINS contains invalid origin '{entry}'."))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        var allowedHosts = configuration["AllowedHosts"];
        if (!string.IsNullOrWhiteSpace(allowedHosts))
        {
            options.AllowedHosts = allowedHosts.Trim();
        }

        var keysRoot = Resolve(configuration, "APP:KEYS_ROOT", "APP__KEYS_ROOT");
        if (!string.IsNullOrWhiteSpace(keysRoot))
        {
            options.KeysRoot = keysRoot.Trim();
        }

        var certPath = Resolve(configuration, "DATA_PROTECTION:CERT_PATH", "DATA_PROTECTION__CERT_PATH");
        if (!string.IsNullOrWhiteSpace(certPath))
        {
            options.DataProtectionCertPath = certPath.Trim();
        }

        var certPassword = Resolve(configuration, "DATA_PROTECTION:CERT_PASSWORD", "DATA_PROTECTION__CERT_PASSWORD");
        if (!string.IsNullOrEmpty(certPassword))
        {
            options.DataProtectionCertPassword = certPassword;
        }

        var certPasswordFile = Resolve(configuration, "DATA_PROTECTION:CERT_PASSWORD_FILE", "DATA_PROTECTION__CERT_PASSWORD_FILE");
        if (!string.IsNullOrWhiteSpace(certPasswordFile))
        {
            options.DataProtectionCertPasswordFile = certPasswordFile.Trim();
        }

        var hmacKey = Resolve(configuration, "SECURITY:EVENT_HMAC_KEY", "SECURITY__EVENT_HMAC_KEY");
        if (!string.IsNullOrEmpty(hmacKey))
        {
            options.SecurityEventHmacKey = hmacKey;
        }

        var hmacKeyFile = Resolve(configuration, "SECURITY:EVENT_HMAC_KEY_FILE", "SECURITY__EVENT_HMAC_KEY_FILE");
        if (!string.IsNullOrWhiteSpace(hmacKeyFile))
        {
            options.SecurityEventHmacKeyFile = hmacKeyFile.Trim();
        }

        var trustedProxies = Resolve(configuration, "NETWORK:TRUSTED_PROXIES", "NETWORK__TRUSTED_PROXIES");
        if (!string.IsNullOrWhiteSpace(trustedProxies))
        {
            options.TrustedProxies = trustedProxies
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.Ordinal)
                .ToList();
        }
    }

    public static string? NormalizeOrigin(string? rawOrigin)
    {
        if (string.IsNullOrWhiteSpace(rawOrigin))
        {
            return null;
        }

        if (!Uri.TryCreate(rawOrigin.Trim(), UriKind.Absolute, out var uri))
        {
            return null;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        // Reject RFC 6454 non-origin components.
        if (!string.IsNullOrEmpty(uri.UserInfo) ||
            !string.IsNullOrEmpty(uri.Query) ||
            !string.IsNullOrEmpty(uri.Fragment) ||
            (!string.IsNullOrEmpty(uri.AbsolutePath) && !string.Equals(uri.AbsolutePath, "/", StringComparison.Ordinal)))
        {
            return null;
        }

        return uri.IsDefaultPort
            ? $"{uri.Scheme.ToLowerInvariant()}://{uri.Host.ToLowerInvariant()}"
            : $"{uri.Scheme.ToLowerInvariant()}://{uri.Host.ToLowerInvariant()}:{uri.Port}";
    }

    public static (List<IPAddress> Addresses, List<System.Net.IPNetwork> Networks) ParseTrustedProxies(
        IEnumerable<string> rawEntries)
    {
        var addresses = new List<IPAddress>();
        var networks = new List<System.Net.IPNetwork>();

        foreach (var raw in rawEntries)
        {
            var entry = raw.Trim();
            if (entry.Length == 0)
            {
                continue;
            }

            if (IPAddress.TryParse(entry, out var ip))
            {
                addresses.Add(ip);
            }
            else if (System.Net.IPNetwork.TryParse(entry, out var network))
            {
                if (network.PrefixLength == 0)
                {
                    throw new InvalidOperationException(
                        $"S-01 violation: NETWORK__TRUSTED_PROXIES must not trust wildcard network '{entry}'.");
                }

                networks.Add(network);
            }
            else
            {
                throw new InvalidOperationException(
                    $"S-01 violation: NETWORK__TRUSTED_PROXIES entry '{entry}' is not a valid IP address or CIDR network.");
            }
        }

        return (addresses, networks);
    }

    private static string? Resolve(IConfiguration configuration, string primaryKey, string fallbackKey)
    {
        var value = configuration[primaryKey];
        return string.IsNullOrWhiteSpace(value) ? configuration[fallbackKey] : value;
    }
}

public static class AuthOptionsValidator
{
    public static void ValidateForEnvironment(AuthOptions options, bool requireStrictEnvironment)
    {
        ArgumentNullException.ThrowIfNull(options);

        // Always fail fast on malformed/wildcard proxy entries and invalid HMAC key config.
        var (proxyIps, proxyNetworks) = AuthOptionsBinder.ParseTrustedProxies(options.TrustedProxies);
        _ = options.ResolveSecurityEventHmacKey(requireStrictEnvironment);

        if (!requireStrictEnvironment)
        {
            return;
        }

        if (!options.CookieSecure)
        {
            throw new InvalidOperationException(
                "PS-01 violation: AUTH__COOKIE_SECURE must be true in non-Development/Testing environments.");
        }

        if (options.AllowedOrigins.Count > 0)
        {
            throw new InvalidOperationException(
                "PS-15 violation: AUTH__ALLOWED_ORIGINS must be empty in non-Development/Testing environments (same-origin behind Nginx).");
        }

        if (proxyIps.Count == 0 && proxyNetworks.Count == 0)
        {
            throw new InvalidOperationException(
                "S-01 violation: NETWORK__TRUSTED_PROXIES must declare at least one IP or CIDR in non-Development/Testing environments.");
        }

        var hosts = (options.AllowedHosts ?? string.Empty)
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (hosts.Length == 0 || hosts.Any(h => string.Equals(h, "*", StringComparison.Ordinal)))
        {
            throw new InvalidOperationException(
                "S-01/PS-15 violation: AllowedHosts must specify explicit hostnames (not '*') in non-Development/Testing environments.");
        }

        if (string.IsNullOrWhiteSpace(options.KeysRoot))
        {
            throw new InvalidOperationException(
                "PS-45 violation: APP__KEYS_ROOT must be configured in non-Development/Testing environments.");
        }

        if (string.IsNullOrWhiteSpace(options.DataProtectionCertPath) || !File.Exists(options.DataProtectionCertPath))
        {
            throw new InvalidOperationException(
                "PS-45 violation: DATA_PROTECTION__CERT_PATH must point to an existing certificate file in non-Development/Testing environments.");
        }

        var certPassword = options.ResolveDataProtectionCertPassword();
        using var cert = X509CertificateLoader.LoadPkcs12FromFile(options.DataProtectionCertPath, certPassword);
        if (!cert.HasPrivateKey)
        {
            throw new InvalidOperationException(
                "PS-45 violation: Data Protection certificate must include a private key.");
        }
    }
}
