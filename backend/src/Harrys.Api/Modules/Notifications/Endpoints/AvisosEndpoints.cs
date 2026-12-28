using Harrys.Api.Common.Errors;
using Harrys.Api.Common.Security;
using Harrys.Api.Modules.Notifications.Services;
using Microsoft.Net.Http.Headers;

namespace Harrys.Api.Modules.Notifications.Endpoints;

public static class AvisosEndpoints
{
    public static IEndpointRouteBuilder MapAvisosEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/avisos");

        group.MapGet("/", async (HttpContext ctx, IAvisosService service, CancellationToken ct) =>
        {
            ctx.Response.Headers.Append(HeaderNames.Vary, "Cookie");

            long? currentUserId = null;
            if (ctx.User.Identity?.IsAuthenticated == true)
            {
                if (!ctx.User.TryGetUsuarioId(out var parsedUserId))
                {
                    return Results.Json(
                        ApiErrorEnvelope.Create(ErrorCodes.SesionRequerida, "Sesión inválida."),
                        statusCode: StatusCodes.Status401Unauthorized);
                }

                // PR14-W2 / PS-39 / PS-14: restricted sessions only see public global avisos.
                if (ctx.User.GetSessionRestrictionErrorCode() is null)
                {
                    currentUserId = parsedUserId;
                }
            }

            var items = await service.ListarAvisosAsync(currentUserId, ct);
            return Results.Ok(items);
        })
        .AllowAnonymous()
        .RequireRateLimiting(RateLimitPolicyNames.ClienteLectura);

        group.MapPatch("/{avisoId:long}/leer", async (long avisoId, HttpContext ctx, IAvisosService service, CancellationToken ct) =>
        {
            if (!ctx.User.TryGetUsuarioId(out var usuarioId))
            {
                return Results.Json(
                    ApiErrorEnvelope.Create(ErrorCodes.SesionRequerida, "Sesión inválida."),
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            if (avisoId <= 0)
            {
                return Results.Json(
                    ApiErrorEnvelope.Create(ErrorCodes.RecursoNoEncontrado, "El recurso no existe o no pertenece a tu cuenta."),
                    statusCode: StatusCodes.Status404NotFound);
            }

            var updated = await service.MarcarAvisoLeidoAsync(avisoId, usuarioId, ct);
            if (updated is null)
            {
                return Results.Json(
                    ApiErrorEnvelope.Create(ErrorCodes.RecursoNoEncontrado, "El recurso no existe o no pertenece a tu cuenta."),
                    statusCode: StatusCodes.Status404NotFound);
            }

            return Results.Ok(updated);
        })
        .RequireAuthorization(AuthPolicyNames.ClienteOnly)
        .RequireRateLimiting(RateLimitPolicyNames.ClienteLectura);

        return app;
    }
}
