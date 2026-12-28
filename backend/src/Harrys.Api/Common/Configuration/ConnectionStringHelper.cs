using System.Data.Common;
using Npgsql;

namespace Harrys.Api.Common.Configuration;

public static class ConnectionStringHelper
{
    public const int DefaultMaxPoolSize = 50;

    public static string ResolveDefaultConnection(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var candidates = new[]
        {
            configuration["CONNECTION_STRINGS:DEFAULT"],
            configuration["CONNECTION_STRINGS__DEFAULT"],
            configuration.GetConnectionString("Default"),
        };

        foreach (var candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                return candidate;
            }
        }

        var fileCandidates = new[]
        {
            configuration["CONNECTION_STRINGS:DEFAULT_FILE"],
            configuration["CONNECTION_STRINGS__DEFAULT_FILE"],
        };

        foreach (var filePath in fileCandidates)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                continue;
            }

            if (!File.Exists(filePath))
            {
                throw new InvalidOperationException(
                    $"PS-30 violation: CONNECTION_STRINGS__DEFAULT_FILE '{filePath}' does not exist.");
            }

            return File.ReadAllText(filePath).TrimEnd('\r', '\n');
        }

        return string.Empty;
    }

    public static string BuildPooledConnectionString(string rawConnection)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawConnection);

        var raw = new DbConnectionStringBuilder { ConnectionString = rawConnection };
        var hasExplicitPoolSize = raw.ContainsKey("Maximum Pool Size") || raw.ContainsKey("MaxPoolSize");

        var builder = new NpgsqlConnectionStringBuilder(rawConnection);
        if (!hasExplicitPoolSize)
        {
            builder.MaxPoolSize = DefaultMaxPoolSize;
        }

        return builder.ConnectionString;
    }
}
