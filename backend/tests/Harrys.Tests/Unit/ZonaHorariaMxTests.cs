using Harrys.Api.Common.Time;
using Xunit;

namespace Harrys.Tests.Unit;

public sealed class ZonaHorariaMxTests
{
    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public void HoyMxConvertsAcrossUtcMidnightBoundary()
    {
        // 2026-12-22 02:30 UTC is 2026-12-21 20:30 CST (UTC-6) in America/Mexico_City.
        var provider = new FixedTimeProvider(new DateTimeOffset(2026, 12, 22, 2, 30, 0, TimeSpan.Zero));

        Assert.Equal(new DateOnly(2026, 12, 21), ZonaHorariaMx.HoyMx(provider));
        Assert.Equal(TimeSpan.FromHours(-6), ZonaHorariaMx.AhoraMx(provider).Offset);
    }

    [Fact]
    public void EsMismoDiaMxComparesLocalCalendarDay()
    {
        var first = new DateTimeOffset(2026, 12, 21, 16, 0, 0, TimeSpan.Zero); // 10:00 MX
        var sameDayUtcNext = new DateTimeOffset(2026, 12, 22, 5, 59, 0, TimeSpan.Zero); // 23:59 MX
        var nextDayMx = new DateTimeOffset(2026, 12, 22, 6, 0, 0, TimeSpan.Zero); // 00:00 MX next day

        Assert.True(ZonaHorariaMx.EsMismoDiaMx(first, sameDayUtcNext));
        Assert.False(ZonaHorariaMx.EsMismoDiaMx(first, nextDayMx));
    }

    [Fact]
    public void EsFinDeSemanaMxDetectsSaturdayAndSunday()
    {
        Assert.False(ZonaHorariaMx.EsFinDeSemanaMx(new DateOnly(2026, 12, 21))); // Mon
        Assert.False(ZonaHorariaMx.EsFinDeSemanaMx(new DateOnly(2026, 12, 25))); // Fri
        Assert.True(ZonaHorariaMx.EsFinDeSemanaMx(new DateOnly(2026, 12, 26)));  // Sat
        Assert.True(ZonaHorariaMx.EsFinDeSemanaMx(new DateOnly(2026, 12, 27)));  // Sun
    }
}
