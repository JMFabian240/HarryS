using System.Globalization;

namespace Harrys.Api.Common.Money;

public readonly record struct DineroCentavos(long Centavos) : IComparable<DineroCentavos>
{
    // Explicit MXN format independent of OS ICU data so Alpine containers without icu-libs work reliably.
    private static readonly NumberFormatInfo MxnFormat = new()
    {
        CurrencySymbol = "$",
        CurrencyDecimalSeparator = ".",
        CurrencyGroupSeparator = ",",
        CurrencyDecimalDigits = 2,
        CurrencyGroupSizes = [3],
        CurrencyPositivePattern = 0, // $n
        CurrencyNegativePattern = 1, // -$n
        NegativeSign = "-",
    };

    public static readonly DineroCentavos Zero = new(0);

    public static DineroCentavos FromCentavos(long centavos) => new(centavos);

    public static DineroCentavos FromNonNegative(long centavos)
    {
        if (centavos < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(centavos), "El monto en centavos no puede ser negativo.");
        }

        return new DineroCentavos(centavos);
    }

    /// <summary>
    /// Converts a decimal peso amount to exact centavos, rejecting inputs with more than 2 decimal places (PS-17).
    /// </summary>
    public static DineroCentavos FromPesosExact(decimal pesos)
    {
        var scaled = pesos * 100m;
        if (decimal.Truncate(scaled) != scaled)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pesos),
                "El monto en pesos no puede tener más de dos decimales.");
        }

        return new DineroCentavos(checked((long)scaled));
    }

    /// <summary>
    /// Converts a decimal peso amount for internal calculations using AwayFromZero rounding.
    /// Do not use directly on API boundary inputs; use <see cref="FromPesosExact"/> instead.
    /// </summary>
    public static DineroCentavos FromPesos(decimal pesos)
    {
        var rounded = decimal.Round(pesos * 100m, 0, MidpointRounding.AwayFromZero);
        return new DineroCentavos(checked((long)rounded));
    }

    public decimal ToPesos() => Centavos / 100m;

    public string FormatMxn() => ToPesos().ToString("C2", MxnFormat);

    public int CompareTo(DineroCentavos other) => Centavos.CompareTo(other.Centavos);

    public static DineroCentavos Add(DineroCentavos left, DineroCentavos right) =>
        new(checked(left.Centavos + right.Centavos));

    public static DineroCentavos Subtract(DineroCentavos left, DineroCentavos right) =>
        new(checked(left.Centavos - right.Centavos));

    public static DineroCentavos Multiply(DineroCentavos left, int factor) =>
        new(checked(left.Centavos * factor));

    public static DineroCentavos operator +(DineroCentavos left, DineroCentavos right) => Add(left, right);

    public static DineroCentavos operator -(DineroCentavos left, DineroCentavos right) => Subtract(left, right);

    public static DineroCentavos operator *(DineroCentavos left, int factor) => Multiply(left, factor);

    public static bool operator <(DineroCentavos left, DineroCentavos right) => left.Centavos < right.Centavos;

    public static bool operator <=(DineroCentavos left, DineroCentavos right) => left.Centavos <= right.Centavos;

    public static bool operator >(DineroCentavos left, DineroCentavos right) => left.Centavos > right.Centavos;

    public static bool operator >=(DineroCentavos left, DineroCentavos right) => left.Centavos >= right.Centavos;

    public override string ToString() => FormatMxn();
}
