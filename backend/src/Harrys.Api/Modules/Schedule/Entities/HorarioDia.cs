namespace Harrys.Api.Modules.Schedule.Entities;

public sealed class HorarioDia
{
    public long Id { get; set; }

    public short DiaSemana { get; set; }

    public TimeOnly HoraApertura { get; set; }

    public TimeOnly HoraCierre { get; set; }

    public bool Activo { get; set; } = true;

    public DateTimeOffset ActualizadoEn { get; set; }

    public ICollection<VentanaEntrega> Ventanas { get; } = [];
}
