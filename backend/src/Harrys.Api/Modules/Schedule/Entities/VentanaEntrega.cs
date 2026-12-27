namespace Harrys.Api.Modules.Schedule.Entities;

public sealed class VentanaEntrega
{
    public long Id { get; set; }

    public long HorarioDiaId { get; set; }

    public required string Nombre { get; set; }

    public TimeOnly HoraInicio { get; set; }

    public TimeOnly HoraFin { get; set; }

    public int CorteMinutos { get; set; }

    public int? CupoMaximo { get; set; }

    public bool Activa { get; set; } = true;

    public HorarioDia HorarioDia { get; set; } = null!;
}
