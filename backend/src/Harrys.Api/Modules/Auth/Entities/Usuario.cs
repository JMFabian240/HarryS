namespace Harrys.Api.Modules.Auth.Entities;

public sealed class Usuario
{
    public long Id { get; set; }

    public required string Rol { get; set; }

    public bool Activo { get; set; } = true;

    public DateTimeOffset CreadoEn { get; set; }

    public DateTimeOffset ActualizadoEn { get; set; }

    public CuentaAcceso? CuentaAcceso { get; set; }

    public Cliente? Cliente { get; set; }
}
