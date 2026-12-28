using System.Collections.Frozen;
using System.Reflection;

namespace Harrys.Api.Common.Security;

/// <summary>
/// Embedded local dictionary of 10,000+ common weak passwords (PS-06).
/// </summary>
public static class CommonPasswordsCatalog
{
    private const string ResourceSuffix = ".Common.Security.common-passwords-10k.txt";

    private static readonly Lazy<FrozenSet<string>> Passwords = new(LoadCatalog);

    public static int Count => Passwords.Value.Count;

    public static bool Contains(string? password)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            return false;
        }

        return Passwords.Value.Contains(password.Trim());
    }

    private static FrozenSet<string> LoadCatalog()
    {
        var assembly = typeof(CommonPasswordsCatalog).Assembly;
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(name => name.EndsWith(ResourceSuffix, StringComparison.Ordinal))
            ?? throw new InvalidOperationException(
                $"Embedded resource ending with '{ResourceSuffix}' was not found in assembly '{assembly.FullName}'.");

        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Unable to open embedded resource '{resourceName}'.");
        using var reader = new StreamReader(stream);

        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (reader.ReadLine() is { } line)
        {
            var trimmed = line.Trim();
            if (trimmed.Length > 0)
            {
                set.Add(trimmed);
            }
        }

        return set.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
    }
}
