namespace Harrys.Api.Modules.Orders.Entities;

public sealed class OrdenLinea
{
    public long Id { get; set; }

    public long OrdenId { get; set; }

    public long ProductoId { get; set; }

    public long? ProductoEntregadoId { get; set; }

    /// <summary>
    /// Reservado para FK hacia remate_config en Entrega 3 (columna nullable sin FK en E1).
    /// </summary>
    public long? RemateConfigId { get; set; }

    public int Cantidad { get; set; }

    public bool EsRemate { get; set; }

    public bool BajoDemanda { get; set; }

    public string? PromocionAplicada { get; set; }

    public long PrecioUnitarioCongelado { get; set; }

    public decimal CogsUnitarioCongelado { get; set; }

    public bool GeneraPuntosCongelado { get; set; }

    public decimal TasaPuntosCongelada { get; set; }

    public Orden Orden { get; set; } = null!;
}
