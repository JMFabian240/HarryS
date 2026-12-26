namespace Harrys.Api.Modules.Auth.Entities;

public sealed class SolicitudArco
{
    public long Id { get; set; }

    public long ClienteId { get; set; }

    public required string Tipo { get; set; }

    public required string Estado { get; set; }

    public string? Motivo { get; set; }

    public DateTimeOffset? AtendidaPorAdminEn { get; set; }

    public DateTimeOffset CreadoEn { get; set; }

    public Cliente Cliente { get; set; } = null!;
}
