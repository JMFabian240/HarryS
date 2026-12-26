namespace Harrys.Api.Modules.Auditoria.Entities;

public sealed class RegistroAuditoria
{
    public long Id { get; set; }

    public long? UsuarioId { get; set; }

    public string? ActorSistema { get; set; }

    public required string Accion { get; set; }

    public required string Entidad { get; set; }

    public long? EntidadId { get; set; }

    public required string Motivo { get; set; }

    public string? SnapshotJson { get; set; }

    public DateTimeOffset CreadoEn { get; set; }
}
