namespace Harrys.Api.Modules.Auth.Entities;

public sealed class CodigoRecuperacionTotp
{
    public long Id { get; set; }

    public long CredencialTotpId { get; set; }

    public required string CodigoHash { get; set; }

    public DateTimeOffset? UsadoEn { get; set; }

    public DateTimeOffset CreadoEn { get; set; }

    public CredencialTotp CredencialTotp { get; set; } = null!;
}
