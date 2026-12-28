using System.Net.Mime;
using System.Text.Json;
using Harrys.Api.Common.Errors;
using Harrys.Api.Common.Security;
using Harrys.Api.Modules.Configuracion.Services;

namespace Harrys.Api.Modules.Configuracion.Endpoints;

public static class ConfiguracionEndpoints
{
    private const string MergePatchContentType = "application/merge-patch+json";

    public static IEndpointRouteBuilder MapConfiguracionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/admin/configuracion")
            .RequireAuthorization(AuthPolicyNames.AdminOnly)
            .RequireRateLimiting(RateLimitPolicyNames.Admin);

        group.MapGet("/", async (IConfiguracionService service, CancellationToken ct) =>
        {
            var dto = await service.ObtenerAsync(ct);
            return Results.Ok(dto);
        });

        group.MapPatch("/", async (HttpContext ctx, IConfiguracionService service, CancellationToken ct) =>
        {
            if (!ctx.User.TryGetUsuarioId(out var usuarioId))
            {
                return Results.Json(
                    ApiErrorEnvelope.Create(ErrorCodes.SesionRequerida, "Sesión inválida."),
                    statusCode: StatusCodes.Status401Unauthorized);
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
                var updated = await service.ActualizarAsync(doc.RootElement, usuarioId, ct);
                return Results.Ok(updated);
            }
        });

        group.MapPost("/restablecer", async (HttpContext ctx, IConfiguracionService service, CancellationToken ct) =>
        {
            if (!ctx.User.TryGetUsuarioId(out var usuarioId))
            {
                return Results.Json(
                    ApiErrorEnvelope.Create(ErrorCodes.SesionRequerida, "Sesión inválida."),
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            var restored = await service.RestablecerFabricaAsync(usuarioId, ct);
            return Results.Ok(restored);
        });

        return app;
    }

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
}
