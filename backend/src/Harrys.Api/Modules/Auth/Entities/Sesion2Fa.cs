namespace Harrys.Api.Modules.Auth.Entities;

public sealed class Sesion2Fa
{
    public long Id { get; set; }

    public long CuentaAccesoId { get; set; }

    public required string TokenHash { get; set; }

    public short IntentosFallidos { get; set; }

    public DateTimeOffset ExpiraEn { get; set; }

    public DateTimeOffset? ConsumidoEn { get; set; }

    public DateTimeOffset CreadoEn { get; set; }

    public CuentaAcceso CuentaAcceso { get; set; } = null!;
}
