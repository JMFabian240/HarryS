namespace Harrys.Api.Modules.Notifications.Entities;

public sealed class EmailOutbox
{
    public long Id { get; set; }

    public long? UsuarioId { get; set; }

    public long? EmailProveedorUsoId { get; set; }

    public string? DestinatarioEmail { get; set; }

    public required string Asunto { get; set; }

    public string? CuerpoTexto { get; set; }

    public required string Prioridad { get; set; }

    public required string Estado { get; set; }

    public short Intentos { get; set; }

    public DateTimeOffset ProximoIntentoEn { get; set; }

    public DateTimeOffset? ExpiraEn { get; set; }

    public DateTimeOffset? EnviadoEn { get; set; }

    public string? UltimoError { get; set; }

    public DateTimeOffset CreadoEn { get; set; }

    public EmailProveedorUso? ProveedorUso { get; set; }
}
