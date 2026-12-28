using System.Security.Cryptography.X509Certificates;
using Harrys.Api.Modules.Auth.Models;
using Microsoft.AspNetCore.DataProtection;

namespace Harrys.Api.Modules.Auth.Infrastructure;

/// <summary>
/// Configures persistent Data Protection keys encrypted at rest with a certificate in Production (PS-45).
/// </summary>
public static class DataProtectionExtensions
{
    public static IDataProtectionBuilder AddHarrysDataProtection(
        this IServiceCollection services,
        AuthOptions authOptions,
        bool requireStrictEnvironment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(authOptions);

        var keysPath = ResolveKeysDirectory(authOptions.KeysRoot, requireStrictEnvironment);
        Directory.CreateDirectory(keysPath);
        if (!OperatingSystem.IsWindows())
        {
            const UnixFileMode ownerOnly =
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
            try
            {
                File.SetUnixFileMode(keysPath, ownerOnly);
            }
            catch (UnauthorizedAccessException) when (!requireStrictEnvironment)
            {
                keysPath = Path.Combine(
                    Path.GetTempPath(),
                    $"harrys-dp-keys-{GetSanitizedTempSuffix()}-{Guid.NewGuid():N}");
                Directory.CreateDirectory(keysPath);
                File.SetUnixFileMode(keysPath, ownerOnly);
            }
        }

        var dpBuilder = services
            .AddDataProtection()
            .SetApplicationName("Harrys.Api")
            .PersistKeysToFileSystem(new DirectoryInfo(keysPath))
            .SetDefaultKeyLifetime(TimeSpan.FromDays(90));

        if (!string.IsNullOrWhiteSpace(authOptions.DataProtectionCertPath))
        {
            var certPassword = authOptions.ResolveDataProtectionCertPassword();
            var certificate = X509CertificateLoader.LoadPkcs12FromFile(
                authOptions.DataProtectionCertPath,
                certPassword);
            if (!certificate.HasPrivateKey)
            {
                certificate.Dispose();
                throw new InvalidOperationException(
                    "PS-45 violation: Data Protection certificate must include a private key.");
            }

            try
            {
                dpBuilder.ProtectKeysWithCertificate(certificate);
            }
            catch
            {
                certificate.Dispose();
                throw;
            }
        }

        return dpBuilder;
    }

    private static string ResolveKeysDirectory(string? configuredKeysRoot, bool requireStrictEnvironment)
    {
        if (!string.IsNullOrWhiteSpace(configuredKeysRoot))
        {
            if (requireStrictEnvironment)
            {
                return configuredKeysRoot;
            }

            try
            {
                Directory.CreateDirectory(configuredKeysRoot);
                var probe = Path.Combine(configuredKeysRoot, $".write-probe-{Guid.NewGuid():N}");
                File.WriteAllText(probe, string.Empty);
                File.Delete(probe);
                return configuredKeysRoot;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine(
                    $"[WARN] DataProtection keys root '{configuredKeysRoot}' is not writable ({ex.Message}); falling back to temp directory for non-Production environment.");
            }
        }

        return Path.Combine(Path.GetTempPath(), $"harrys-dp-keys-{GetSanitizedTempSuffix()}");
    }

    private static string GetSanitizedTempSuffix()
    {
        var raw = Environment.UserName;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "default";
        }

        var chars = raw
            .Where(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
            .Take(32)
            .ToArray();
        return chars.Length > 0 ? new string(chars) : "default";
    }
}
