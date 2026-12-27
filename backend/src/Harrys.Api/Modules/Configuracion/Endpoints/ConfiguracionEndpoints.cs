using System.Globalization;
using System.Net.Mime;
using System.Security.Claims;
using System.Text.Json;
using Harrys.Api.Common.Errors;
using Harrys.Api.Modules.Configuracion.Services;

namespace Harrys.Api.Modules.Configuracion.Endpoints;

public static class ConfiguracionEndpoints
{
    private const string MergePatchContentType = "application/merge-patch+json";

    public static IEndpointRouteBuilder MapConfiguracionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/admin/configuracion");

        group.MapGet("/", async (HttpContext ctx, IConfiguracionService service, CancellationToken ct) =>
        {
            SetNoStore(ctx);
            var auth = RequireAdmin(ctx);
            if (auth.Error is not null)
            {
                return auth.Error;
            }

            var dto = await service.ObtenerAsync(ct);
            return Results.Ok(dto);
        });

        group.MapPatch("/", async (HttpContext ctx, IConfiguracionService service, CancellationToken ct) =>
        {
            SetNoStore(ctx);
            var auth = RequireAdmin(ctx);
            if (auth.Error is not null)
            {
                return auth.Error;
            }

            if (!IsSupportedPatchContentType(ctx.Request.ContentType))
            {
                return Results.Json(
                    ApiErrorEnvelope.Create(
                        ErrorCodes.ValidacionInvalida,
                        "Se requiere Content-Type application/merge-patch+json (UTF-8)."),
                    statusCode: StatusCodes.Status415UnsupportedMediaType);
            }

            JsonDocument doc;
            try
            {
                doc = await JsonDocument.ParseAsync(ctx.Request.Body, cancellationToken: ct);
            }
            catch (JsonException)
            {
                throw new ApiDomainException(
                    StatusCodes.Status400BadRequest,
                    ErrorCodes.ValidacionInvalida,
                    "El cuerpo JSON no es válido.");
            }

            using (doc)
            {
                var updated = await service.ActualizarAsync(doc.RootElement, auth.UsuarioId, ct);
                return Results.Ok(updated);
            }
        });

        group.MapPost("/restablecer", async (HttpContext ctx, IConfiguracionService service, CancellationToken ct) =>
        {
            SetNoStore(ctx);
            var auth = RequireAdmin(ctx);
            if (auth.Error is not null)
            {
                return auth.Error;
            }

            var restored = await service.RestablecerFabricaAsync(auth.UsuarioId, ct);
            return Results.Ok(restored);
        });

        return app;
    }

    private static void SetNoStore(HttpContext ctx) =>
        ctx.Response.Headers.CacheControl = "private, no-store";

    private static bool IsSupportedPatchContentType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
        {
            return false;
        }

        try
        {
            var parsed = new ContentType(contentType);
            if (!string.Equals(parsed.MediaType, MergePatchContentType, StringComparison.OrdinalIgnoreCase))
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

    // TODO: [2026-12-26] Auth cookie middleware pendiente de T4 - reemplazar verificacion manual de ClaimsPrincipal por .RequireAuthorization("AdminOnly")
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
