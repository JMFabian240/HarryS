using System.Globalization;
using System.Net.Mail;

namespace Harrys.Api.Common.Email;

public sealed class SmtpOptions
{
    public const string SectionName = "SMTP";

    public string From { get; set; } = "no-reply@harrys.local";

    public string FromName { get; set; } = "Harry'S";

    public int P1Reserve { get; set; } = 40;

    public int AnonymousDailyCapPercent { get; set; } = 40;

    public int AdminAlertThresholdPercent { get; set; } = 80;

    public int OutboxPollIntervalSeconds { get; set; } = 15;

    public int OutboxBatchSize { get; set; } = 20;

    public int OutboxLeaseMinutes { get; set; } = 2;

    public bool EnableOutboxWorker { get; set; } = true;

    public List<SmtpProviderOptions> Providers { get; set; } = [];
}

public sealed class SmtpProviderOptions
{
    public string Name { get; set; } = string.Empty;

    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 587;

    public bool UseStartTls { get; set; } = true;

    public string? User { get; set; }

    public string? Pass { get; set; }

    public int DailyLimit { get; set; } = 300;

    public int? MonthlyLimit { get; set; }

    public string QuotaReset { get; set; } = "00:00 UTC";
}

public static class SmtpOptionsValidator
{
    public static void ValidateForEnvironment(SmtpOptions options, bool allowInsecureLocalSmtp)
    {
        ArgumentNullException.ThrowIfNull(options);

        EmailHeaderValidator.EnsureNoCrLf(options.From, "SMTP:From");
        EmailHeaderValidator.EnsureNoCrLf(options.FromName, "SMTP:FromName");

        var trimmedFrom = options.From?.Trim() ?? string.Empty;
        if (trimmedFrom.Length == 0 ||
            !MailAddress.TryCreate(trimmedFrom, out var parsedFrom) ||
            !string.Equals(parsedFrom.Address, trimmedFrom, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("SMTP:From es obligatorio y debe ser una dirección de correo pura válida.");
        }

        if (options.P1Reserve < 0)
        {
            throw new InvalidOperationException("SMTP:P1Reserve no puede ser negativo.");
        }

        if (options.AnonymousDailyCapPercent is < 1 or > 100)
        {
            throw new InvalidOperationException("SMTP:AnonymousDailyCapPercent debe estar entre 1 y 100.");
        }

        if (options.AdminAlertThresholdPercent is < 1 or > 100)
        {
            throw new InvalidOperationException("SMTP:AdminAlertThresholdPercent debe estar entre 1 y 100.");
        }

        if (options.OutboxBatchSize is < 1 or > 100)
        {
            throw new InvalidOperationException("SMTP:OutboxBatchSize debe estar entre 1 y 100.");
        }

        if (options.OutboxLeaseMinutes < 1)
        {
            throw new InvalidOperationException("SMTP:OutboxLeaseMinutes debe ser al menos 1.");
        }

        if (options.OutboxPollIntervalSeconds < 1)
        {
            throw new InvalidOperationException("SMTP:OutboxPollIntervalSeconds debe ser al menos 1.");
        }

        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < options.Providers.Count; i++)
        {
            var provider = options.Providers[i];
            var prefix = $"SMTP:Providers:{i}";

            if (string.IsNullOrWhiteSpace(provider.Name) || provider.Name.Trim().Length > 40)
            {
                throw new InvalidOperationException($"{prefix}:Name debe tener entre 1 y 40 caracteres.");
            }

            if (!seenNames.Add(provider.Name.Trim()))
            {
                throw new InvalidOperationException($"Proveedor SMTP duplicado: '{provider.Name}'.");
            }

            if (string.IsNullOrWhiteSpace(provider.Host))
            {
                throw new InvalidOperationException($"{prefix}:Host es obligatorio.");
            }

            if (provider.Port is < 1 or > 65535)
            {
                throw new InvalidOperationException($"{prefix}:Port debe estar entre 1 y 65535.");
            }

            if (provider.DailyLimit < 1)
            {
                throw new InvalidOperationException($"{prefix}:DailyLimit debe ser al menos 1.");
            }

            if (provider.MonthlyLimit is < 1)
            {
                throw new InvalidOperationException($"{prefix}:MonthlyLimit debe ser null o al menos 1.");
            }

            if (string.IsNullOrWhiteSpace(provider.QuotaReset) || !IsValidQuotaReset(provider.QuotaReset))
            {
                throw new InvalidOperationException(
                    $"{prefix}:QuotaReset tiene formato inválido ('{provider.QuotaReset}'). Use 'HH:mm UTC' o 'HH:mm America/Mexico_City'.");
            }

            if (!allowInsecureLocalSmtp && !provider.UseStartTls)
            {
                throw new InvalidOperationException(
                    $"PS-31: El proveedor SMTP '{provider.Name}' requiere USE_STARTTLS=true fuera de Development/Testing.");
            }
        }
    }

    private static bool IsValidQuotaReset(string quotaReset)
    {
        var parts = quotaReset.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 ||
            !TimeOnly.TryParseExact(parts[0], "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            return false;
        }

        if (parts.Length < 2)
        {
            return true;
        }

        var tzId = parts[1].Trim();
        if (string.Equals(tzId, "UTC", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(tzId, "America/Mexico_City", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(tzId);
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            return false;
        }
    }
}

public static class SmtpOptionsBinder
{
    public static SmtpOptions Bind(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var options = new SmtpOptions();
        Apply(configuration, options);
        return options;
    }

    public static void Apply(IConfiguration configuration, SmtpOptions options)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(options);

        var section = configuration.GetSection(SmtpOptions.SectionName);
        if (!section.Exists())
        {
            return;
        }

        options.From = GetString(section, "FROM", "From") ?? options.From;
        options.FromName = GetString(section, "FROM_NAME", "FromName") ?? options.FromName;
        options.P1Reserve = GetInt(section, "P1_RESERVE", "P1Reserve") ?? options.P1Reserve;
        options.AnonymousDailyCapPercent = GetInt(section, "ANONYMOUS_DAILY_CAP_PERCENT", "AnonymousDailyCapPercent") ?? options.AnonymousDailyCapPercent;
        options.AdminAlertThresholdPercent = GetInt(section, "ADMIN_ALERT_THRESHOLD_PERCENT", "AdminAlertThresholdPercent") ?? options.AdminAlertThresholdPercent;
        options.OutboxPollIntervalSeconds = GetInt(section, "OUTBOX_POLL_INTERVAL_SECONDS", "OutboxPollIntervalSeconds") ?? options.OutboxPollIntervalSeconds;
        options.OutboxBatchSize = GetInt(section, "OUTBOX_BATCH_SIZE", "OutboxBatchSize") ?? options.OutboxBatchSize;
        options.OutboxLeaseMinutes = GetInt(section, "OUTBOX_LEASE_MINUTES", "OutboxLeaseMinutes") ?? options.OutboxLeaseMinutes;
        options.EnableOutboxWorker = GetBool(section, "ENABLE_OUTBOX_WORKER", "EnableOutboxWorker") ?? options.EnableOutboxWorker;

        var providersSection = FindChildSectionIgnoreCase(section, "PROVIDERS");
        if (providersSection is null)
        {
            return;
        }

        var children = providersSection.GetChildren().ToList();
        if (children.Count == 0)
        {
            return;
        }

        var ordered = children
            .OrderBy(c => int.TryParse(c.Key, NumberStyles.None, CultureInfo.InvariantCulture, out var idx) ? idx : int.MaxValue)
            .ThenBy(c => c.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var providers = new List<SmtpProviderOptions>(ordered.Count);
        foreach (var child in ordered)
        {
            var rawPass = NormalizeOptionalString(GetString(child, "PASS", "Pass"));
            if (rawPass is null)
            {
                var passFile = NormalizeOptionalString(GetString(child, "PASS_FILE", "PassFile"));
                if (passFile is not null)
                {
                    if (!File.Exists(passFile))
                    {
                        throw new InvalidOperationException(
                            $"PS-30 violation: SMTP provider '{(GetString(child, "NAME", "Name") ?? child.Key).Trim()}' PASS_FILE '{passFile}' does not exist.");
                    }

                    rawPass = NormalizeOptionalString(File.ReadAllText(passFile).TrimEnd('\r', '\n'));
                }
            }

            var provider = new SmtpProviderOptions
            {
                Name = (GetString(child, "NAME", "Name") ?? string.Empty).Trim(),
                Host = (GetString(child, "HOST", "Host") ?? string.Empty).Trim(),
                Port = GetInt(child, "PORT", "Port") ?? 587,
                UseStartTls = GetBool(child, "USE_STARTTLS", "UseStartTls") ?? true,
                User = NormalizeOptionalString(GetString(child, "USER", "User")),
                Pass = rawPass,
                DailyLimit = GetInt(child, "DAILY_LIMIT", "DailyLimit") ?? 300,
                MonthlyLimit = GetNullableInt(child, "MONTHLY_LIMIT", "MonthlyLimit"),
                QuotaReset = NormalizeOptionalString(GetString(child, "QUOTA_RESET", "QuotaReset")) ?? "00:00 UTC",
            };
            providers.Add(provider);
        }

        options.Providers = providers;
    }

    private static IConfigurationSection? FindChildSectionIgnoreCase(IConfigurationSection parent, string key)
    {
        foreach (var child in parent.GetChildren())
        {
            if (string.Equals(child.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                return child;
            }
        }

        return null;
    }

    private static string? GetString(IConfigurationSection section, string snakeKey, string pascalKey)
    {
        var snake = section[snakeKey];
        if (snake is not null)
        {
            return snake;
        }

        return section[pascalKey];
    }

    private static string? NormalizeOptionalString(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;

    private static int? GetInt(IConfigurationSection section, string snakeKey, string pascalKey)
    {
        var raw = GetString(section, snakeKey, pascalKey);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        if (int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }

        throw new InvalidOperationException($"Valor entero inválido para '{section.Path}:{snakeKey}': '{raw}'.");
    }

    private static int? GetNullableInt(IConfigurationSection section, string snakeKey, string pascalKey)
    {
        var raw = GetString(section, snakeKey, pascalKey);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        if (int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }

        throw new InvalidOperationException($"Valor entero inválido para '{section.Path}:{snakeKey}': '{raw}'.");
    }

    private static bool? GetBool(IConfigurationSection section, string snakeKey, string pascalKey)
    {
        var raw = GetString(section, snakeKey, pascalKey);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        if (bool.TryParse(raw.Trim(), out var parsed))
        {
            return parsed;
        }

        throw new InvalidOperationException($"Valor booleano inválido para '{section.Path}:{snakeKey}': '{raw}'.");
    }
}
