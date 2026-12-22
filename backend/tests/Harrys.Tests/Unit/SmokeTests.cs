using Xunit;

namespace Harrys.Tests.Unit;

public sealed class SmokeTests
{
    [Fact]
    public void SolutionLoadsAndRunsXunit()
    {
        Assert.Equal("America/Mexico_City", TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City").Id);
    }
}
