using System.Text.Json;
using System.Text.Json.Serialization;
using Harrys.Api.Common.Errors;
using Harrys.Api.Modules.Configuracion.Entities;

namespace Harrys.Api.Modules.Configuracion.Models;

public sealed record DatosBancariosInterno(
    [property: JsonPropertyName("banco")] string Banco,
    [property: JsonPropertyName("titular")] string Titular,
    [property: JsonPropertyName("clabe_o_cuenta")] string ClabeOCuenta,
    [property: JsonPropertyName("referencia_instruccion")] string ReferenciaInstruccion);

public sealed record ConfiguracionSistemaDto(
    [property: JsonPropertyName("punto_fijo")] string PuntoFijo,
    [property: JsonPropertyName("banco")] string Banco,
    [property: JsonPropertyName("titular")] string Titular,
    [property: JsonPropertyName("clabe_o_cuenta")] string ClabeOCuenta,
    [property: JsonPropertyName("referencia_instruccion")] string ReferenciaInstruccion,
    [property: JsonPropertyName("corte_minutos_default")] int CorteMinutosDefault,
    [property: JsonPropertyName("limite_cancelacion_min")] int LimiteCancelacionMin,
    [property: JsonPropertyName("gracia_cancelacion_min")] int GraciaCancelacionMin,
    [property: JsonPropertyName("expiracion_ventana_min")] int ExpiracionVentanaMin,
    [property: JsonPropertyName("expiracion_horas")] decimal ExpiracionHoras,
    [property: JsonPropertyName("depuracion_cuentas_horas")] int DepuracionCuentasHoras,
    [property: JsonPropertyName("excepcion_viernes_activa")] bool ExcepcionViernesActiva,
    [property: JsonPropertyName("max_unidades_por_producto_app")] int MaxUnidadesPorProductoApp,
    [property: JsonPropertyName("max_ordenes_activas_cliente")] int MaxOrdenesActivasCliente,
    [property: JsonPropertyName("max_canjes_activos_cliente")] int MaxCanjesActivosCliente,
    [property: JsonPropertyName("max_dias_reprogramacion")] int MaxDiasReprogramacion,
    [property: JsonPropertyName("limite_strikes")] int LimiteStrikes,
    [property: JsonPropertyName("meta_rehabilitacion_strikes")] int MetaRehabilitacionStrikes,
    [property: JsonPropertyName("fiado_general_activo")] bool FiadoGeneralActivo,
    [property: JsonPropertyName("limite_fiado_general_centavos")] long LimiteFiadoGeneralCentavos,
    [property: JsonPropertyName("tasa_centavos_por_punto")] long TasaCentavosPorPunto,
    [property: JsonPropertyName("depuracion_correos_dias")] int DepuracionCorreosDias)
{
    public static DatosBancariosInterno ParseDatosBancarios(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidOperationException("datos_bancarios_json está vacío o ausente en configuracion_sistema.");
        }

        DatosBancariosInterno? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<DatosBancariosInterno>(json);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("datos_bancarios_json contiene JSON inválido en configuracion_sistema.", ex);
        }

        if (parsed is null ||
            string.IsNullOrWhiteSpace(parsed.Banco) ||
            string.IsNullOrWhiteSpace(parsed.Titular) ||
            string.IsNullOrWhiteSpace(parsed.ClabeOCuenta) ||
            string.IsNullOrWhiteSpace(parsed.ReferenciaInstruccion))
        {
            throw new InvalidOperationException("datos_bancarios_json está incompleto en configuracion_sistema.");
        }

        return parsed;
    }

    public static ConfiguracionSistemaDto FromEntity(ConfiguracionSistema entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        var bank = ParseDatosBancarios(entity.DatosBancariosJson);
        var tasaCentavos = checked((long)decimal.Round(entity.TasaPesosPorPunto * 100m, 0, MidpointRounding.AwayFromZero));

        return new ConfiguracionSistemaDto(
            PuntoFijo: entity.PuntoFijo,
            Banco: bank.Banco,
            Titular: bank.Titular,
            ClabeOCuenta: bank.ClabeOCuenta,
            ReferenciaInstruccion: bank.ReferenciaInstruccion,
            CorteMinutosDefault: entity.CorteMinutosDefault,
            LimiteCancelacionMin: entity.LimiteCancelacionMin,
            GraciaCancelacionMin: entity.GraciaCancelacionMin,
            ExpiracionVentanaMin: entity.ExpiracionVentanaMin,
            ExpiracionHoras: entity.ExpiracionHoras,
            DepuracionCuentasHoras: entity.DepuracionCuentasHoras,
            ExcepcionViernesActiva: entity.ExcepcionViernesActiva,
            MaxUnidadesPorProductoApp: entity.MaxUnidadesPorProductoApp,
            MaxOrdenesActivasCliente: entity.MaxOrdenesActivasCliente,
            MaxCanjesActivosCliente: entity.MaxCanjesActivosCliente,
            MaxDiasReprogramacion: entity.MaxDiasReprogramacion,
            LimiteStrikes: entity.LimiteStrikes,
            MetaRehabilitacionStrikes: entity.MetaRehabilitacionStrikes,
            FiadoGeneralActivo: entity.FiadoActivo,
            LimiteFiadoGeneralCentavos: entity.LimiteFiadoGeneralCentavos,
            TasaCentavosPorPunto: tasaCentavos,
            DepuracionCorreosDias: entity.DepuracionCorreosDias);
    }
}

public static class ConfiguracionPatchParser
{
    private const long MaxTasaCentavos = 9_999_999_999L; // fits NUMERIC(10,2)

    public static void ApplyAndValidate(JsonElement root, ConfiguracionSistema entity, out Dictionary<string, object?> cambios)
    {
        ArgumentNullException.ThrowIfNull(entity);

        if (root.ValueKind != JsonValueKind.Object)
        {
            throw Invalid("El cuerpo debe ser un objeto JSON.");
        }

        // Stage all parsed values locally so a validation error never leaves the entity partially mutated.
        var bank = ConfiguracionSistemaDto.ParseDatosBancarios(entity.DatosBancariosJson);
        var puntoFijo = entity.PuntoFijo;
        var banco = bank.Banco;
        var titular = bank.Titular;
        var clabe = bank.ClabeOCuenta;
        var referencia = bank.ReferenciaInstruccion;
        var corteMinutos = entity.CorteMinutosDefault;
        var limiteCancelacion = entity.LimiteCancelacionMin;
        var graciaCancelacion = entity.GraciaCancelacionMin;
        var expiracionVentana = entity.ExpiracionVentanaMin;
        var expiracionHoras = entity.ExpiracionHoras;
        var depuracionCuentas = entity.DepuracionCuentasHoras;
        var excepcionViernes = entity.ExcepcionViernesActiva;
        var maxUnidades = entity.MaxUnidadesPorProductoApp;
        var maxOrdenes = entity.MaxOrdenesActivasCliente;
        var maxCanjes = entity.MaxCanjesActivosCliente;
        var maxDiasReprog = entity.MaxDiasReprogramacion;
        var limiteStrikes = entity.LimiteStrikes;
        var metaRehab = entity.MetaRehabilitacionStrikes;
        var fiadoActivo = entity.FiadoActivo;
        var limiteFiado = entity.LimiteFiadoGeneralCentavos;
        var tasaPesos = entity.TasaPesosPorPunto;
        var depuracionCorreos = entity.DepuracionCorreosDias;

        var bankChanged = false;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        cambios = new Dictionary<string, object?>(StringComparer.Ordinal);

        foreach (var prop in root.EnumerateObject())
        {
            if (!seen.Add(prop.Name))
            {
                throw Invalid($"La propiedad '{prop.Name}' está duplicada en el objeto JSON.");
            }

            if (prop.Value.ValueKind == JsonValueKind.Null)
            {
                throw Invalid($"El campo '{prop.Name}' no admite valores nulos.");
            }

            switch (prop.Name)
            {
                case "punto_fijo":
                    puntoFijo = ReadString(prop, 200);
                    cambios[prop.Name] = puntoFijo;
                    break;
                case "banco":
                    banco = ReadString(prop, 100);
                    bankChanged = true;
                    cambios[prop.Name] = banco;
                    break;
                case "titular":
                    titular = ReadString(prop, 150);
                    bankChanged = true;
                    cambios[prop.Name] = titular;
                    break;
                case "clabe_o_cuenta":
                    clabe = ReadString(prop, 32);
                    bankChanged = true;
                    cambios[prop.Name] = clabe;
                    break;
                case "referencia_instruccion":
                    referencia = ReadString(prop, 250);
                    bankChanged = true;
                    cambios[prop.Name] = referencia;
                    break;
                case "corte_minutos_default":
                    corteMinutos = ReadInt(prop, 0, int.MaxValue);
                    cambios[prop.Name] = corteMinutos;
                    break;
                case "limite_cancelacion_min":
                    limiteCancelacion = ReadInt(prop, 0, int.MaxValue);
                    cambios[prop.Name] = limiteCancelacion;
                    break;
                case "gracia_cancelacion_min":
                    graciaCancelacion = (short)ReadInt(prop, 0, short.MaxValue);
                    cambios[prop.Name] = graciaCancelacion;
                    break;
                case "expiracion_ventana_min":
                    expiracionVentana = (short)ReadInt(prop, 5, 120);
                    cambios[prop.Name] = expiracionVentana;
                    break;
                case "expiracion_horas":
                    expiracionHoras = ReadExpiracionHoras(prop);
                    cambios[prop.Name] = expiracionHoras;
                    break;
                case "depuracion_cuentas_horas":
                    depuracionCuentas = ReadInt(prop, 24, 48);
                    cambios[prop.Name] = depuracionCuentas;
                    break;
                case "excepcion_viernes_activa":
                    excepcionViernes = ReadBool(prop);
                    cambios[prop.Name] = excepcionViernes;
                    break;
                case "max_unidades_por_producto_app":
                    maxUnidades = (short)ReadInt(prop, 1, short.MaxValue);
                    cambios[prop.Name] = maxUnidades;
                    break;
                case "max_ordenes_activas_cliente":
                    maxOrdenes = (short)ReadInt(prop, 1, short.MaxValue);
                    cambios[prop.Name] = maxOrdenes;
                    break;
                case "max_canjes_activos_cliente":
                    maxCanjes = (short)ReadInt(prop, 1, short.MaxValue);
                    cambios[prop.Name] = maxCanjes;
                    break;
                case "max_dias_reprogramacion":
                    maxDiasReprog = (short)ReadInt(prop, 1, short.MaxValue);
                    cambios[prop.Name] = maxDiasReprog;
                    break;
                case "limite_strikes":
                    limiteStrikes = (short)ReadInt(prop, 1, short.MaxValue);
                    cambios[prop.Name] = limiteStrikes;
                    break;
                case "meta_rehabilitacion_strikes":
                    metaRehab = (short)ReadInt(prop, 1, short.MaxValue);
                    cambios[prop.Name] = metaRehab;
                    break;
                case "fiado_general_activo":
                    fiadoActivo = ReadBool(prop);
                    cambios[prop.Name] = fiadoActivo;
                    break;
                case "limite_fiado_general_centavos":
                    limiteFiado = ReadLong(prop, 0, long.MaxValue);
                    cambios[prop.Name] = limiteFiado;
                    break;
                case "tasa_centavos_por_punto":
                    var tasaCentavos = ReadLong(prop, 1, MaxTasaCentavos);
                    tasaPesos = tasaCentavos / 100m;
                    cambios[prop.Name] = tasaCentavos;
                    break;
                case "depuracion_correos_dias":
                    depuracionCorreos = ReadInt(prop, 1, int.MaxValue);
                    cambios[prop.Name] = depuracionCorreos;
                    break;
                default:
                    throw Invalid($"Propiedad no permitida en configuración: '{prop.Name}'.");
            }
        }

        if (cambios.Count == 0)
        {
            return;
        }

        entity.PuntoFijo = puntoFijo;
        entity.CorteMinutosDefault = corteMinutos;
        entity.LimiteCancelacionMin = limiteCancelacion;
        entity.GraciaCancelacionMin = graciaCancelacion;
        entity.ExpiracionVentanaMin = expiracionVentana;
        entity.ExpiracionHoras = expiracionHoras;
        entity.DepuracionCuentasHoras = depuracionCuentas;
        entity.ExcepcionViernesActiva = excepcionViernes;
        entity.MaxUnidadesPorProductoApp = maxUnidades;
        entity.MaxOrdenesActivasCliente = maxOrdenes;
        entity.MaxCanjesActivosCliente = maxCanjes;
        entity.MaxDiasReprogramacion = maxDiasReprog;
        entity.LimiteStrikes = limiteStrikes;
        entity.MetaRehabilitacionStrikes = metaRehab;
        entity.FiadoActivo = fiadoActivo;
        entity.LimiteFiadoGeneralCentavos = limiteFiado;
        entity.TasaPesosPorPunto = tasaPesos;
        entity.DepuracionCorreosDias = depuracionCorreos;

        if (bankChanged)
        {
            entity.DatosBancariosJson = JsonSerializer.Serialize(new DatosBancariosInterno(banco, titular, clabe, referencia));
        }
    }

    private static string ReadString(JsonProperty prop, int maxLength)
    {
        if (prop.Value.ValueKind != JsonValueKind.String)
        {
            throw Invalid($"El campo '{prop.Name}' debe ser texto.");
        }

        var raw = prop.Value.GetString() ?? string.Empty;
        foreach (var ch in raw)
        {
            if (ch < 0x20 || ch == 0x7f)
            {
                throw Invalid($"El campo '{prop.Name}' contiene caracteres de control no permitidos.");
            }
        }

        var trimmed = raw.Trim();
        if (trimmed.Length == 0)
        {
            throw Invalid($"El campo '{prop.Name}' no puede estar vacío.");
        }

        if (trimmed.Length > maxLength)
        {
            throw Invalid($"El campo '{prop.Name}' excede el máximo de {maxLength} caracteres.");
        }

        return trimmed;
    }

    private static int ReadInt(JsonProperty prop, int min, int max)
    {
        if (prop.Value.ValueKind != JsonValueKind.Number || !prop.Value.TryGetInt32(out var val))
        {
            throw Invalid($"El campo '{prop.Name}' debe ser un número entero válido.");
        }

        if (val < min || val > max)
        {
            throw Invalid($"El campo '{prop.Name}' debe estar entre {min} y {max}.");
        }

        return val;
    }

    private static long ReadLong(JsonProperty prop, long min, long max)
    {
        if (prop.Value.ValueKind != JsonValueKind.Number || !prop.Value.TryGetInt64(out var val))
        {
            throw Invalid($"El campo '{prop.Name}' debe ser un número entero válido.");
        }

        if (val < min || val > max)
        {
            throw Invalid($"El campo '{prop.Name}' debe estar entre {min} y {max}.");
        }

        return val;
    }

    private static bool ReadBool(JsonProperty prop)
    {
        return prop.Value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw Invalid($"El campo '{prop.Name}' debe ser booleano."),
        };
    }

    private static decimal ReadExpiracionHoras(JsonProperty prop)
    {
        if (prop.Value.ValueKind != JsonValueKind.Number || !prop.Value.TryGetDecimal(out var val))
        {
            throw Invalid("El campo 'expiracion_horas' debe ser numérico.");
        }

        if (val < 1.0m || val > 2.0m)
        {
            throw Invalid("El campo 'expiracion_horas' debe estar entre 1.0 y 2.0.");
        }

        var normalized = decimal.Round(val, 1, MidpointRounding.AwayFromZero);
        if (normalized != val)
        {
            throw Invalid("El campo 'expiracion_horas' admite máximo un decimal.");
        }

        return normalized;
    }

    private static ApiDomainException Invalid(string message) =>
        new(StatusCodes.Status400BadRequest, ErrorCodes.ValidacionInvalida, message);
}
