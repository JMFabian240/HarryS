using System.Globalization;
using System.Net.Mime;
using System.Security.Claims;
using System.Text.Json;
using Harrys.Api.Common.Errors;
using Harrys.Api.Modules.Notifications.Models;
using Harrys.Api.Modules.Notifications.Services;

namespace Harrys.Api.Modules.Notifications.Endpoints;

public static class AdminAvisosEndpoints
{
    private const string JsonMediaType = "application/json";

    private static readonly JsonSerializerOptions StrictJsonOptions = new()
    {
        PropertyNameCaseInsensitive = false,
    };

    public static IEndpointRouteBuilder MapAdminAvisosEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/admin/avisos");

        group.MapPost("/", async (HttpContext ctx, IAvisosService service, CancellationToken ct) =>
        {
            var auth = RequireAdmin(ctx);
            if (auth.Error is not null)
            {
                return auth.Error;
            }

            if (!IsSupportedJsonContentType(ctx.Request.ContentType))
            {
                return Results.Json(
                    ApiErrorEnvelope.Create(
                        ErrorCodes.ValidacionInvalida,
                        "Se requiere Content-Type application/json (UTF-8)."),
                    statusCode: StatusCodes.Status415UnsupportedMediaType);
            }

            CrearAvisoManualRequest? request;
            try
            {
                using var doc = await JsonDocument.ParseAsync(ctx.Request.Body, cancellationToken: ct);
                if (doc.RootElement.ValueKind != JsonValueKind.Object)
                {
                    return Results.Json(
                        ApiErrorEnvelope.Create(ErrorCodes.ValidacionInvalida, "El cuerpo JSON debe ser un objeto."),
                        statusCode: StatusCodes.Status400BadRequest);
                }

                var seenKeys = new HashSet<string>(StringComparer.Ordinal);
                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    if (!seenKeys.Add(prop.Name))
                    {
                        return Results.Json(
                            ApiErrorEnvelope.Create(
                                ErrorCodes.ValidacionInvalida,
                                $"La propiedad JSON '{prop.Name}' está duplicada."),
                            statusCode: StatusCodes.Status400BadRequest);
                    }
                }

                request = doc.RootElement.Deserialize<CrearAvisoManualRequest>(StrictJsonOptions);
            }
            catch (JsonException)
            {
                return Results.Json(
                    ApiErrorEnvelope.Create(
                        ErrorCodes.ValidacionInvalida,
                        "El cuerpo JSON no es válido o contiene propiedades no permitidas."),
                    statusCode: StatusCodes.Status400BadRequest);
            }

            if (request is null)
            {
                return Results.Json(
                    ApiErrorEnvelope.Create(ErrorCodes.ValidacionInvalida, "El cuerpo JSON es obligatorio."),
                    statusCode: StatusCodes.Status400BadRequest);
            }

            var created = await service.CrearAvisoManualAsync(request, auth.UsuarioId, ct);
            return Results.Json(created, statusCode: StatusCodes.Status201Created);
        });

        group.MapGet("/outbox", async (HttpContext ctx, IAvisosService service, CancellationToken ct) =>
        {
            var auth = RequireAdmin(ctx);
            if (auth.Error is not null)
            {
                return auth.Error;
            }

            if (!TryParsePositiveInt(ctx.Request.Query["page"].FirstOrDefault(), defaultValue: 1, out var page))
            {
                return Results.Json(
                    ApiErrorEnvelope.Create(ErrorCodes.ValidacionInvalida, "El parámetro page debe ser un entero válido."),
                    statusCode: StatusCodes.Status400BadRequest);
            }

            if (!TryParsePositiveInt(ctx.Request.Query["page_size"].FirstOrDefault(), defaultValue: 20, out var pageSize))
            {
                return Results.Json(
                    ApiErrorEnvelope.Create(ErrorCodes.ValidacionInvalida, "El parámetro page_size debe ser un entero válido."),
                    statusCode: StatusCodes.Status400BadRequest);
            }

            var estado = ctx.Request.Query["estado"].FirstOrDefault();
            var prioridad = ctx.Request.Query["prioridad"].FirstOrDefault();

            var response = await service.ListarOutboxAdminAsync(page, pageSize, estado, prioridad, ct);
            return Results.Ok(response);
        });

        return app;
    }

    private static bool TryParsePositiveInt(string? raw, int defaultValue, out int value)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            value = defaultValue;
            return true;
        }

        return int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    private static bool IsSupportedJsonContentType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
        {
            return false;
        }

        try
        {
            var parsed = new ContentType(contentType);
            if (!string.Equals(parsed.MediaType, JsonMediaType, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return string.IsNullOrEmpty(parsed.CharSet) ||
                string.Equals(parsed.CharSet, "utf-8", StringComparison.OrdinalIgnoreCase);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    // TODO: [2026-12-27] Auth/CSRF/RateLimiter pendientes de T4 - reemplazar verificacion manual por policies y CSRF middleware
    private static (long UsuarioId, IResult? Error) RequireAdmin(HttpContext ctx)
    {
        if (ctx.User.Identity?.IsAuthenticated != true)
        {
            return (0, Results.Json(
                ApiErrorEnvelope.Create(ErrorCodes.SesionRequerida, "Debes iniciar sesión para continuar."),
                statusCode: StatusCodes.Status401Unauthorized));
        }

        if (!ctx.User.IsInRole("ADMIN"))
        {
            return (0, Results.Json(
                ApiErrorEnvelope.Create(ErrorCodes.AccesoDenegado, "No tienes permisos para ejecutar esta operación."),
                statusCode: StatusCodes.Status403Forbidden));
        }

        var rawId = ctx.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? ctx.User.FindFirstValue("sub");
        if (string.IsNullOrEmpty(rawId) ||
            !long.TryParse(rawId, NumberStyles.None, CultureInfo.InvariantCulture, out var usuarioId) ||
            usuarioId <= 0)
        {
            return (0, Results.Json(
                ApiErrorEnvelope.Create(ErrorCodes.SesionRequerida, "Sesión inválida."),
                statusCode: StatusCodes.Status401Unauthorized));
        }

        return (usuarioId, null);
    }
}
