namespace Harrys.Api.Modules.Configuracion.Entities;

public sealed class ConfiguracionSistema
{
    public long Id { get; set; }

    public required string DatosBancariosJson { get; set; }

    public required string PuntoFijo { get; set; }

    public int CorteMinutosDefault { get; set; } = 10;

    public int LimiteCancelacionMin { get; set; } = 30;

    public short GraciaCancelacionMin { get; set; } = 5;

    public short ExpiracionVentanaMin { get; set; } = 15;

    public decimal ExpiracionHoras { get; set; } = 1.0m;

    public int DepuracionCuentasHoras { get; set; } = 24;

    public bool ExcepcionViernesActiva { get; set; } = true;

    public short MaxUnidadesPorProductoApp { get; set; } = 5;

    public short MaxOrdenesActivasCliente { get; set; } = 2;

    public short MaxCanjesActivosCliente { get; set; } = 1;

    public short MaxDiasReprogramacion { get; set; } = 5;

    public short LimiteStrikes { get; set; } = 3;

    public short MetaRehabilitacionStrikes { get; set; } = 3;

    public bool FiadoActivo { get; set; } = true;

    public long LimiteFiadoGeneralCentavos { get; set; }

    public int DepuracionCorreosDias { get; set; } = 30;

    public decimal TasaPesosPorPunto { get; set; } = 10.00m;

    public DateTimeOffset ActualizadoEn { get; set; }
}
