namespace Harrys.Api.Modules.Auth.Entities;

public sealed class Cliente
{
    public long Id { get; set; }

    public long UsuarioId { get; set; }

    public required string NombreCompleto { get; set; }

    public string? IdentificadorEscolar { get; set; }

    public DateTimeOffset CreadoEn { get; set; }

    public DateTimeOffset ActualizadoEn { get; set; }

    public Usuario Usuario { get; set; } = null!;

    public ICollection<SolicitudArco> SolicitudesArco { get; } = [];
}
