namespace Harrys.Api.Modules.Notifications.Entities;

public sealed class AvisoInApp
{
    public long Id { get; set; }

    public long? UsuarioId { get; set; }

    public required string Tipo { get; set; }

    public required string Titulo { get; set; }

    public required string Mensaje { get; set; }

    public bool EsGlobal { get; set; }

    public bool Activo { get; set; } = true;

    public DateTimeOffset IniciaEn { get; set; }

    public DateTimeOffset? ExpiraEn { get; set; }

    public DateTimeOffset CreadoEn { get; set; }
}
