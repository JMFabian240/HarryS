namespace Harrys.Api.Modules.Inventory.Entities;

public sealed class Categoria
{
    public long Id { get; set; }

    public required string Nombre { get; set; }

    public int OrdenVisual { get; set; }

    public bool Activo { get; set; } = true;

    public ICollection<Producto> Productos { get; } = [];
}
