namespace Harrys.Api.Modules.Inventory.Entities;

public sealed class Producto
{
    public long Id { get; set; }

    public long CategoriaId { get; set; }

    public required string Nombre { get; set; }

    public string? Descripcion { get; set; }

    public string? ImagenUrl { get; set; }

    public long PrecioRegularCentavos { get; set; }

    public decimal CostoPromedioPonderado { get; set; }

    public int StockFisico { get; set; }

    public int StockReservado { get; set; }

    public int StockRemate { get; set; }

    public int StockRemateReservado { get; set; }

    public int UmbralStockBajo { get; set; }

    public bool EsDelDia { get; set; }

    public bool PermitePedidosDemanda { get; set; }

    public int? TopePedidosDiario { get; set; }

    public bool GeneraPuntos { get; set; } = true;

    public bool Activo { get; set; } = true;

    public Categoria Categoria { get; set; } = null!;

    public ICollection<ProductoInsumo> InsumosVinculados { get; } = [];
}
