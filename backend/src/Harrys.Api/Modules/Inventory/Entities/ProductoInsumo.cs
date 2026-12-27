namespace Harrys.Api.Modules.Inventory.Entities;

public sealed class ProductoInsumo
{
    public long Id { get; set; }

    public long ProductoId { get; set; }

    public long InsumoId { get; set; }

    public decimal? CantidadPorUnidad { get; set; }

    public decimal? RendimientoEstimado { get; set; }

    public Producto Producto { get; set; } = null!;

    public Insumo Insumo { get; set; } = null!;
}
