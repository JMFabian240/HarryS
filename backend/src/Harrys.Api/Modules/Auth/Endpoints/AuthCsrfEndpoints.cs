using Harrys.Api.Common.Security;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.Net.Http.Headers;

namespace Harrys.Api.Modules.Auth.Endpoints;

public static class AuthCsrfEndpoints
{
    public static IEndpointRouteBuilder MapAuthCsrfEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/auth/csrf", (HttpContext ctx, IAntiforgery antiforgery) =>
        {
            var tokens = antiforgery.GetAndStoreTokens(ctx);
            ctx.Response.Headers[HeaderNames.CacheControl] = "private, no-store";
            return Results.Ok(new { token = tokens.RequestToken });
        })
        .AllowAnonymous()
        .RequireRateLimiting(RateLimitPolicyNames.PublicoLectura);

        return app;
    }
}
