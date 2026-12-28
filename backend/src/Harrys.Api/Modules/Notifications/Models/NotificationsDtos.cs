using System.Text.Json.Serialization;

namespace Harrys.Api.Modules.Notifications.Models;

public sealed record AvisoItemDto(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("titulo")] string Titulo,
    [property: JsonPropertyName("mensaje")] string Mensaje,
    [property: JsonPropertyName("es_global")] bool EsGlobal,
    [property: JsonPropertyName("leido")] bool Leido,
    [property: JsonPropertyName("creado_en")] DateTimeOffset CreadoEn);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CrearAvisoManualRequest(
    [property: JsonPropertyName("titulo")] string? Titulo,
    [property: JsonPropertyName("mensaje")] string? Mensaje,
    [property: JsonPropertyName("es_global")] bool? EsGlobal,
    [property: JsonPropertyName("usuario_destino_id")] long? UsuarioDestinoId = null);

public sealed record EmailProveedorUsoResumenDto(
    [property: JsonPropertyName("proveedor")] string Proveedor,
    [property: JsonPropertyName("enviados_hoy")] int EnviadosHoy,
    [property: JsonPropertyName("limite_diario")] int LimiteDiario,
    [property: JsonPropertyName("enviados_mes")] int EnviadosMes,
    [property: JsonPropertyName("limite_mensual")] int LimiteMensual,
    [property: JsonPropertyName("cuota_agotada_hasta")] DateTimeOffset? CuotaAgotadaHasta);

public sealed record EmailOutboxItemDto(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("plantilla")] string Plantilla,
    [property: JsonPropertyName("prioridad")] string Prioridad,
    [property: JsonPropertyName("estado")] string Estado,
    [property: JsonPropertyName("intentos")] short Intentos,
    [property: JsonPropertyName("ultimo_error")] string? UltimoError,
    [property: JsonPropertyName("creado_en")] DateTimeOffset CreadoEn,
    [property: JsonPropertyName("enviado_en")] DateTimeOffset? EnviadoEn);

public sealed record OutboxAdminResponseDto(
    [property: JsonPropertyName("total")] long Total,
    [property: JsonPropertyName("page")] int Page,
    [property: JsonPropertyName("page_size")] int PageSize,
    [property: JsonPropertyName("items")] IReadOnlyList<EmailOutboxItemDto> Items,
    [property: JsonPropertyName("proveedores")] IReadOnlyList<EmailProveedorUsoResumenDto> Proveedores);

public sealed record EncolarCorreoEntrada(
    long? UsuarioId,
    string DestinatarioEmail,
    string Asunto,
    string CuerpoTexto,
    string Prioridad,
    DateTimeOffset? ExpiraEn = null);

public sealed record CrearAvisoInAppEntrada(
    long? UsuarioId,
    string Tipo,
    string Titulo,
    string Mensaje,
    bool EsGlobal,
    DateTimeOffset? IniciaEn = null,
    DateTimeOffset? ExpiraEn = null);

public sealed record OutboxBatchSummary(
    int Claimed,
    int Sent,
    int Deferred,
    int Failed,
    int Expired,
    int PurgedRetention);
