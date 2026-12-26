namespace Harrys.Api.Modules.Inventory.Entities;

public sealed class Insumo
{
    public long Id { get; set; }

    public required string Nombre { get; set; }

    public required string UnidadMedida { get; set; }

    public bool EsConsumibleMenor { get; set; }

    public decimal CostoPromedioPonderado { get; set; }

    public decimal StockFisico { get; set; }

    public decimal UmbralStockBajo { get; set; }

    public bool Activo { get; set; } = true;

    public ICollection<ProductoInsumo> ProductosVinculados { get; } = [];
}
