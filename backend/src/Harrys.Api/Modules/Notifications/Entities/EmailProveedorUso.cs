namespace Harrys.Api.Modules.Notifications.Entities;

public sealed class EmailProveedorUso
{
    public long Id { get; set; }

    public required string Proveedor { get; set; }

    public DateOnly FechaDia { get; set; }

    public int EnviadosDia { get; set; }

    public required string MesAnio { get; set; }

    public int EnviadosMes { get; set; }

    public DateTimeOffset? CuotaAgotadaHasta { get; set; }

    public DateTimeOffset ActualizadoEn { get; set; }

    public ICollection<EmailOutbox> Correos { get; } = [];
}
