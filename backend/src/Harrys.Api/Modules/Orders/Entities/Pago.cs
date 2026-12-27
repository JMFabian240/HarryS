namespace Harrys.Api.Modules.Orders.Entities;

public sealed class Pago
{
    public long Id { get; set; }

    public long OrdenId { get; set; }

    public required string EstadoPago { get; set; }

    public string? MetodoPago { get; set; }

    public long MontoCentavos { get; set; }

    public DateTimeOffset? PagadoEn { get; set; }

    public DateTimeOffset? CondonadoEn { get; set; }

    public string? MotivoCondonacion { get; set; }

    public DateTimeOffset ActualizadoEn { get; set; }

    public Orden Orden { get; set; } = null!;
}
