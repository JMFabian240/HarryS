namespace Harrys.Api.Modules.Auth.Entities;

public sealed class CuentaAcceso
{
    public long Id { get; set; }

    public long UsuarioId { get; set; }

    public required string Username { get; set; }

    public required string Email { get; set; }

    public required string Telefono { get; set; }

    public required string PasswordHash { get; set; }

    public bool CorreoVerificado { get; set; }

    public DateTimeOffset? VerificacionExpiraEn { get; set; }

    public bool DebeCambiarPassword { get; set; }

    public DateTimeOffset AvisoPrivacidadAceptadoEn { get; set; }

    public DateTimeOffset CreadoEn { get; set; }

    public DateTimeOffset ActualizadoEn { get; set; }

    public Usuario Usuario { get; set; } = null!;

    public CredencialTotp? CredencialTotp { get; set; }

    public ICollection<CodigoVerificacion> CodigosVerificacion { get; } = [];

    public ICollection<SesionUsuario> Sesiones { get; } = [];

    public ICollection<Sesion2Fa> Sesiones2Fa { get; } = [];

    public ICollection<DispositivoVerificado> DispositivosVerificados { get; } = [];
}
