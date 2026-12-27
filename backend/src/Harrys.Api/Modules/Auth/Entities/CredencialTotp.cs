namespace Harrys.Api.Modules.Auth.Entities;

public sealed class CredencialTotp
{
    public long Id { get; set; }

    public long CuentaAccesoId { get; set; }

    public required string TotpSecretoCifrado { get; set; }

    public bool TotpActivo { get; set; }

    public long TotpUltimoPaso { get; set; }

    public DateTimeOffset ActivadoEn { get; set; }

    public DateTimeOffset ActualizadoEn { get; set; }

    public CuentaAcceso CuentaAcceso { get; set; } = null!;

    public ICollection<CodigoRecuperacionTotp> CodigosRecuperacion { get; } = [];
}
