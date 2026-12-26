namespace Harrys.Api.Modules.Auth.Entities;

public sealed class CodigoVerificacion
{
    public long Id { get; set; }

    public long CuentaAccesoId { get; set; }

    public required string Proposito { get; set; }

    public string? NuevoEmail { get; set; }

    public required string CodigoHash { get; set; }

    public short IntentosFallidos { get; set; }

    public DateTimeOffset ExpiraEn { get; set; }

    public DateTimeOffset? UsadoEn { get; set; }

    public DateTimeOffset CreadoEn { get; set; }

    public CuentaAcceso CuentaAcceso { get; set; } = null!;
}
