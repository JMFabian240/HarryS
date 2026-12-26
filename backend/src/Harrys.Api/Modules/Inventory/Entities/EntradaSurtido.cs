namespace Harrys.Api.Modules.Inventory.Entities;

public sealed class EntradaSurtido
{
    public long Id { get; set; }

    public required string Tipo { get; set; }

    public long CostoTotalCentavos { get; set; }

    public string? ProveedorNota { get; set; }

    public DateTimeOffset CreadoEn { get; set; }
}
