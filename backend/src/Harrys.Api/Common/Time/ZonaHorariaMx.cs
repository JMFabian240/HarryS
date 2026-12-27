namespace Harrys.Api.Common.Time;

public static class ZonaHorariaMx
{
    public const string IanaId = "America/Mexico_City";

    public static TimeZoneInfo Zona { get; } = TimeZoneInfo.FindSystemTimeZoneById(IanaId);

    public static DateTimeOffset AhoraMx(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        return TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), Zona);
    }

    public static DateOnly HoyMx(TimeProvider timeProvider) => DateOnly.FromDateTime(AhoraMx(timeProvider).DateTime);

    public static DateTimeOffset ConvertirAMx(DateTimeOffset instante) => TimeZoneInfo.ConvertTime(instante, Zona);

    public static bool EsMismoDiaMx(DateTimeOffset a, DateTimeOffset b) =>
        DateOnly.FromDateTime(ConvertirAMx(a).DateTime) == DateOnly.FromDateTime(ConvertirAMx(b).DateTime);

    public static bool EsFinDeSemanaMx(DateOnly fecha) =>
        fecha.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
}
