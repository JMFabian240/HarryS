using System.Text.Json;
using Harrys.Api.Modules.Configuracion.Entities;

namespace Harrys.Api.Modules.Configuracion.Models;

public static class ConfiguracionDefaults
{
    public const long SingletonId = 1L;
    public const string PuntoFijo = "Edificio principal — Harry´S";
    public const string Banco = "Por configurar";
    public const string Titular = "Harry'S";
    public const string ClabeOCuenta = "000000000000000000";
    public const string ReferenciaInstruccion = "Indica tu código corto de orden en el concepto de transferencia.";

    public const int CorteMinutosDefault = 10;
    public const int LimiteCancelacionMin = 30;
    public const short GraciaCancelacionMin = 5;
    public const short ExpiracionVentanaMin = 15;
    public const decimal ExpiracionHoras = 1.0m;
    public const int DepuracionCuentasHoras = 24;
    public const bool ExcepcionViernesActiva = true;
    public const short MaxUnidadesPorProductoApp = 5;
    public const short MaxOrdenesActivasCliente = 2;
    public const short MaxCanjesActivosCliente = 1;
    public const short MaxDiasReprogramacion = 5;
    public const short LimiteStrikes = 3;
    public const short MetaRehabilitacionStrikes = 3;
    public const bool FiadoActivo = true;
    public const long LimiteFiadoGeneralCentavos = 20000L;
    public const decimal TasaPesosPorPunto = 10.00m;
    public const long TasaCentavosPorPunto = 1000L;
    public const int DepuracionCorreosDias = 30;

    public static DatosBancariosInterno CreateDefaultDatosBancarios() => new(
        Banco,
        Titular,
        ClabeOCuenta,
        ReferenciaInstruccion);

    public static string CreateDefaultDatosBancariosJson() =>
        JsonSerializer.Serialize(CreateDefaultDatosBancarios());

    public static ConfiguracionSistema CreateDefaultEntity(DateTimeOffset now) => new()
    {
        DatosBancariosJson = CreateDefaultDatosBancariosJson(),
        PuntoFijo = PuntoFijo,
        CorteMinutosDefault = CorteMinutosDefault,
        LimiteCancelacionMin = LimiteCancelacionMin,
        GraciaCancelacionMin = GraciaCancelacionMin,
        ExpiracionVentanaMin = ExpiracionVentanaMin,
        ExpiracionHoras = ExpiracionHoras,
        DepuracionCuentasHoras = DepuracionCuentasHoras,
        ExcepcionViernesActiva = ExcepcionViernesActiva,
        MaxUnidadesPorProductoApp = MaxUnidadesPorProductoApp,
        MaxOrdenesActivasCliente = MaxOrdenesActivasCliente,
        MaxCanjesActivosCliente = MaxCanjesActivosCliente,
        MaxDiasReprogramacion = MaxDiasReprogramacion,
        LimiteStrikes = LimiteStrikes,
        MetaRehabilitacionStrikes = MetaRehabilitacionStrikes,
        FiadoActivo = FiadoActivo,
        LimiteFiadoGeneralCentavos = LimiteFiadoGeneralCentavos,
        DepuracionCorreosDias = DepuracionCorreosDias,
        TasaPesosPorPunto = TasaPesosPorPunto,
        ActualizadoEn = now,
    };

    public static void ApplyFactoryDefaults(ConfiguracionSistema entity, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(entity);
        entity.DatosBancariosJson = CreateDefaultDatosBancariosJson();
        entity.PuntoFijo = PuntoFijo;
        entity.CorteMinutosDefault = CorteMinutosDefault;
        entity.LimiteCancelacionMin = LimiteCancelacionMin;
        entity.GraciaCancelacionMin = GraciaCancelacionMin;
        entity.ExpiracionVentanaMin = ExpiracionVentanaMin;
        entity.ExpiracionHoras = ExpiracionHoras;
        entity.DepuracionCuentasHoras = DepuracionCuentasHoras;
        entity.ExcepcionViernesActiva = ExcepcionViernesActiva;
        entity.MaxUnidadesPorProductoApp = MaxUnidadesPorProductoApp;
        entity.MaxOrdenesActivasCliente = MaxOrdenesActivasCliente;
        entity.MaxCanjesActivosCliente = MaxCanjesActivosCliente;
        entity.MaxDiasReprogramacion = MaxDiasReprogramacion;
        entity.LimiteStrikes = LimiteStrikes;
        entity.MetaRehabilitacionStrikes = MetaRehabilitacionStrikes;
        entity.FiadoActivo = FiadoActivo;
        entity.LimiteFiadoGeneralCentavos = LimiteFiadoGeneralCentavos;
        entity.DepuracionCorreosDias = DepuracionCorreosDias;
        entity.TasaPesosPorPunto = TasaPesosPorPunto;
        entity.ActualizadoEn = now;
    }
}
