using System.Globalization;

namespace Harrys.Api.Common.Money;

public readonly record struct DineroCentavos(long Centavos) : IComparable<DineroCentavos>
{
    private static readonly CultureInfo EsMx = CultureInfo.GetCultureInfo("es-MX");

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

    public static DineroCentavos FromPesos(decimal pesos)
    {
        var rounded = decimal.Round(pesos * 100m, 0, MidpointRounding.AwayFromZero);
        return new DineroCentavos(checked((long)rounded));
    }

    public decimal ToPesos() => Centavos / 100m;

    public string FormatMxn() => ToPesos().ToString("C2", EsMx);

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
