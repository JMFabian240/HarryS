namespace Harrys.Api.Modules.Auth.Entities;

public sealed class DispositivoVerificado
{
    public long Id { get; set; }

    public long CuentaAccesoId { get; set; }

    public required string TokenHash { get; set; }

    public required string NombreDescriptivo { get; set; }

    public DateTimeOffset UltimoUsoEn { get; set; }

    public DateTimeOffset ExpiraEn { get; set; }

    public DateTimeOffset? RevocadoEn { get; set; }

    public DateTimeOffset CreadoEn { get; set; }

    public CuentaAcceso CuentaAcceso { get; set; } = null!;
}
