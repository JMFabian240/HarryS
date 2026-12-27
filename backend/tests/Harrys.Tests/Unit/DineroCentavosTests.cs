using Harrys.Api.Common.Money;
using Xunit;

namespace Harrys.Tests.Unit;

public sealed class DineroCentavosTests
{
    [Fact]
    public void ArithmeticOperatorsPreserveExactCentavos()
    {
        var a = DineroCentavos.FromPesos(12.50m);
        var b = DineroCentavos.FromCentavos(750);

        Assert.Equal(1250L, a.Centavos);
        Assert.Equal(2000L, (a + b).Centavos);
        Assert.Equal(500L, (a - b).Centavos);
        Assert.Equal(3750L, (a * 3).Centavos);
        Assert.Equal(12.50m, a.ToPesos());
        Assert.Contains("12.50", a.FormatMxn(), StringComparison.Ordinal);
    }

    [Fact]
    public void FromPesosRoundsAwayFromZero()
    {
        Assert.Equal(101L, DineroCentavos.FromPesos(1.005m).Centavos);
        Assert.Equal(100L, DineroCentavos.FromPesos(1.004m).Centavos);
    }

    [Fact]
    public void FromNonNegativeRejectsNegativeAmounts()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DineroCentavos.FromNonNegative(-1));
        Assert.Equal(0L, DineroCentavos.FromNonNegative(0).Centavos);
    }

    [Fact]
    public void FromPesosExactAcceptsTwoDecimalsAndRejectsExtraPrecision()
    {
        Assert.Equal(0L, DineroCentavos.FromPesosExact(0m).Centavos);
        Assert.Equal(1250L, DineroCentavos.FromPesosExact(12.5m).Centavos);
        Assert.Equal(1250L, DineroCentavos.FromPesosExact(12.50m).Centavos);
        Assert.Equal(-345L, DineroCentavos.FromPesosExact(-3.45m).Centavos);

        Assert.Throws<ArgumentOutOfRangeException>(() => _ = DineroCentavos.FromPesosExact(1.005m));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = DineroCentavos.FromPesosExact(0.001m));
    }

    [Fact]
    public void FormatMxnFormatsWithoutDependingOnOsIcu()
    {
        Assert.Equal("$0.00", DineroCentavos.FromCentavos(0).FormatMxn());
        Assert.Equal("$12.50", DineroCentavos.FromCentavos(1250).FormatMxn());
        Assert.Equal("$1,250.50", DineroCentavos.FromCentavos(125050).FormatMxn());
        Assert.Equal("-$3.50", DineroCentavos.FromCentavos(-350).FormatMxn());
    }

    [Fact]
    public void CheckedArithmeticThrowsOnOverflow()
    {
        var max = DineroCentavos.FromCentavos(long.MaxValue);
        var one = DineroCentavos.FromCentavos(1);
        var min = DineroCentavos.FromCentavos(long.MinValue);

        Assert.Throws<OverflowException>(() => _ = max + one);
        Assert.Throws<OverflowException>(() => _ = min - one);
        Assert.Throws<OverflowException>(() => _ = max * 2);
        Assert.Throws<OverflowException>(() => _ = DineroCentavos.FromPesos(decimal.MaxValue));
    }
}
