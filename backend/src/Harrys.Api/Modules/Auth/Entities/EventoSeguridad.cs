namespace Harrys.Api.Modules.Auth.Entities;

public sealed class EventoSeguridad
{
    public long Id { get; set; }

    public long? CuentaAccesoId { get; set; }

    public required string IdentificadorHash { get; set; }

    public required string Tipo { get; set; }

    public required string IpHash { get; set; }

    public DateTimeOffset CreadoEn { get; set; }

    public CuentaAcceso? CuentaAcceso { get; set; }
}
