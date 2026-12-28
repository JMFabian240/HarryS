using System.Globalization;
using Harrys.Api.Common.Time;

namespace Harrys.Api.Modules.Notifications.Services;

public sealed record QuotaWindow(
    DateOnly FechaDia,
    string MesAnio,
    DateTimeOffset NextDailyResetUtc,
    DateTimeOffset NextMonthlyResetUtc);

public static class QuotaScheduleHelper
{
    public static QuotaWindow ResolveWindow(DateTimeOffset nowUtc, string? quotaReset)
    {
        var (resetTime, timeZone) = ParseQuotaReset(quotaReset);
        var localNow = TimeZoneInfo.ConvertTime(nowUtc, timeZone);
        var localDate = DateOnly.FromDateTime(localNow.DateTime);
        var todayResetLocal = localDate.ToDateTime(resetTime, DateTimeKind.Unspecified);
        var effectiveDate = localNow.DateTime < todayResetLocal
            ? localDate.AddDays(-1)
            : localDate;

        var nextDailyLocal = localNow.DateTime < todayResetLocal
            ? todayResetLocal
            : localDate.AddDays(1).ToDateTime(resetTime, DateTimeKind.Unspecified);

        var nextMonthlyLocal = localDate.Day == 1 && localNow.DateTime < todayResetLocal
            ? todayResetLocal
            : new DateOnly(localDate.Year, localDate.Month, 1).AddMonths(1).ToDateTime(resetTime, DateTimeKind.Unspecified);

        var nextDailyUtc = ConvertLocalToUtc(nextDailyLocal, timeZone);
        var nextMonthlyUtc = ConvertLocalToUtc(nextMonthlyLocal, timeZone);

        return new QuotaWindow(
            FechaDia: effectiveDate,
            MesAnio: effectiveDate.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            NextDailyResetUtc: nextDailyUtc,
            NextMonthlyResetUtc: nextMonthlyUtc);
    }

    public static TimeSpan ComputeRetryDelay(int attemptNumber) => attemptNumber switch
    {
        1 => TimeSpan.FromMinutes(1),
        2 => TimeSpan.FromMinutes(5),
        3 => TimeSpan.FromMinutes(15),
        4 => TimeSpan.FromMinutes(15),
        _ => TimeSpan.FromMinutes(15),
    };

    private static (TimeOnly ResetTime, TimeZoneInfo TimeZone) ParseQuotaReset(string? quotaReset)
    {
        if (string.IsNullOrWhiteSpace(quotaReset))
        {
            return (TimeOnly.MinValue, TimeZoneInfo.Utc);
        }

        var parts = quotaReset.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var resetTime = parts.Length > 0 &&
            TimeOnly.TryParseExact(parts[0], "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
                ? parsed
                : TimeOnly.MinValue;

        if (parts.Length < 2)
        {
            return (resetTime, TimeZoneInfo.Utc);
        }

        var tzId = parts[1].Trim();
        if (string.Equals(tzId, "UTC", StringComparison.OrdinalIgnoreCase))
        {
            return (resetTime, TimeZoneInfo.Utc);
        }

        if (string.Equals(tzId, ZonaHorariaMx.IanaId, StringComparison.OrdinalIgnoreCase))
        {
            return (resetTime, ZonaHorariaMx.Zona);
        }

        try
        {
            return (resetTime, TimeZoneInfo.FindSystemTimeZoneById(tzId));
        }
        catch (TimeZoneNotFoundException)
        {
            return (resetTime, TimeZoneInfo.Utc);
        }
        catch (InvalidTimeZoneException)
        {
            return (resetTime, TimeZoneInfo.Utc);
        }
    }

    private static DateTimeOffset ConvertLocalToUtc(DateTime localUnspecified, TimeZoneInfo timeZone)
    {
        var offset = timeZone.GetUtcOffset(localUnspecified);
        return new DateTimeOffset(localUnspecified, offset).ToUniversalTime();
    }
}
