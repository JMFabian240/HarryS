using System.Globalization;
using System.Security.Claims;
using Harrys.Api.Common.Errors;
using Harrys.Api.Modules.Notifications.Services;

namespace Harrys.Api.Modules.Notifications.Endpoints;

public static class AvisosEndpoints
{
    public static IEndpointRouteBuilder MapAvisosEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/avisos");

        group.MapGet("/", async (HttpContext ctx, IAvisosService service, CancellationToken ct) =>
        {
            ctx.Response.Headers.Vary = "Cookie";

            long? currentUserId = null;
            if (ctx.User.Identity?.IsAuthenticated == true)
            {
                ctx.Response.OnStarting(static state =>
                {
                    var response = (HttpResponse)state;
                    response.Headers.CacheControl = "private, no-store";
                    return Task.CompletedTask;
                }, ctx.Response);

                currentUserId = TryGetUserId(ctx);
                if (currentUserId is null)
                {
                    return Results.Json(
                        ApiErrorEnvelope.Create(ErrorCodes.SesionRequerida, "Sesión inválida."),
                        statusCode: StatusCodes.Status401Unauthorized);
                }
            }

            var items = await service.ListarAvisosAsync(currentUserId, ct);
            return Results.Ok(items);
        });

        group.MapPatch("/{avisoId:long}/leer", async (long avisoId, HttpContext ctx, IAvisosService service, CancellationToken ct) =>
        {
            ctx.Response.OnStarting(static state =>
            {
                var response = (HttpResponse)state;
                response.Headers.CacheControl = "private, no-store";
                return Task.CompletedTask;
            }, ctx.Response);

            var auth = RequireCliente(ctx);
            if (auth.Error is not null)
            {
                return auth.Error;
            }

            if (avisoId <= 0)
            {
                return Results.Json(
                    ApiErrorEnvelope.Create(ErrorCodes.RecursoNoEncontrado, "El recurso no existe o no pertenece a tu cuenta."),
                    statusCode: StatusCodes.Status404NotFound);
            }

            var updated = await service.MarcarAvisoLeidoAsync(avisoId, auth.UsuarioId, ct);
            if (updated is null)
            {
                return Results.Json(
                    ApiErrorEnvelope.Create(ErrorCodes.RecursoNoEncontrado, "El recurso no existe o no pertenece a tu cuenta."),
                    statusCode: StatusCodes.Status404NotFound);
            }

            return Results.Ok(updated);
        });

        return app;
    }

    // TODO: [2026-12-27] Auth/CSRF/RateLimiter pendientes de T4 - reemplazar verificacion manual por policies y CSRF middleware
    private static (long UsuarioId, IResult? Error) RequireCliente(HttpContext ctx)
    {
        if (ctx.User.Identity?.IsAuthenticated != true)
        {
            return (0, Results.Json(
                ApiErrorEnvelope.Create(ErrorCodes.SesionRequerida, "Debes iniciar sesión para continuar."),
                statusCode: StatusCodes.Status401Unauthorized));
        }

        if (!ctx.User.IsInRole("CLIENTE"))
        {
            return (0, Results.Json(
                ApiErrorEnvelope.Create(ErrorCodes.AccesoDenegado, "No tienes permisos para ejecutar esta operación."),
                statusCode: StatusCodes.Status403Forbidden));
        }

        var usuarioId = TryGetUserId(ctx);
        if (usuarioId is null)
        {
            return (0, Results.Json(
                ApiErrorEnvelope.Create(ErrorCodes.SesionRequerida, "Sesión inválida."),
                statusCode: StatusCodes.Status401Unauthorized));
        }

        return (usuarioId.Value, null);
    }

    private static long? TryGetUserId(HttpContext ctx)
    {
        var rawId = ctx.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? ctx.User.FindFirstValue("sub");
        if (string.IsNullOrEmpty(rawId) ||
            !long.TryParse(rawId, NumberStyles.None, CultureInfo.InvariantCulture, out var usuarioId) ||
            usuarioId <= 0)
        {
            return null;
        }

        return usuarioId;
    }
}
