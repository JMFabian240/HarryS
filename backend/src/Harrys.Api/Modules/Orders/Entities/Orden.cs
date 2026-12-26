namespace Harrys.Api.Modules.Orders.Entities;

public sealed class Orden
{
    public long Id { get; set; }

    public long? ClienteId { get; set; }

    public long? OrdenOrigenId { get; set; }

    public long? VentanaEntregaId { get; set; }

    public long? VentanaOriginalId { get; set; }

    public required string CodigoCorto { get; set; }

    public required string Modalidad { get; set; }

    public required string EstadoOrden { get; set; }

    public DateOnly FechaEntrega { get; set; }

    public DateOnly? FechaOriginal { get; set; }

    public bool Reprogramada { get; set; }

    public bool Reasignada { get; set; }

    public bool Revertida { get; set; }

    public DateTimeOffset? GraciaHasta { get; set; }

    public long TotalCentavos { get; set; }

    public string? MotivoCierre { get; set; }

    public DateTimeOffset CreadoEn { get; set; }

    public DateTimeOffset ActualizadoEn { get; set; }

    public Orden? OrdenOrigen { get; set; }

    public ICollection<OrdenLinea> Lineas { get; } = [];

    public Pago? Pago { get; set; }
}
