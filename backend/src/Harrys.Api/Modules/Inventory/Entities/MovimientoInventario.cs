namespace Harrys.Api.Modules.Inventory.Entities;

/// <summary>
/// Libro mayor inmutable de movimientos de inventario.
/// OrdenLineaId y CanjeId son IDs escalares [ADP] sin propiedades de navegación hacia Orders/Loyalty.
/// </summary>
public sealed class MovimientoInventario
{
    public long Id { get; set; }

    public long? ProductoId { get; set; }

    public long? InsumoId { get; set; }

    public long? OrdenLineaId { get; set; }

    public long? CanjeId { get; set; }

    public long? EntradaSurtidoId { get; set; }

    public required string Tipo { get; set; }

    public required string SubStock { get; set; }

    public decimal CantidadDelta { get; set; }

    public decimal CostoUnitario { get; set; }

    public string? Motivo { get; set; }

    public DateTimeOffset CreadoEn { get; set; }

    public Producto? Producto { get; set; }

    public Insumo? Insumo { get; set; }

    public EntradaSurtido? EntradaSurtido { get; set; }
}
