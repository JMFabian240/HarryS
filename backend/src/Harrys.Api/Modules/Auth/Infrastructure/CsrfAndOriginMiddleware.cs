using Harrys.Api.Common.Errors;
using Harrys.Api.Modules.Auth.Models;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.Extensions.Options;

namespace Harrys.Api.Modules.Auth.Infrastructure;

/// <summary>
/// Enforces strict <c>Origin</c> / <c>Sec-Fetch-Site</c> checks on all mutating <c>/api/*</c> requests
/// BEFORE authentication and rate limiting (PS-15).
/// </summary>
public sealed class OriginCheckMiddleware(RequestDelegate next)
{
    private static readonly HashSet<string> MutatingMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Post,
        HttpMethods.Put,
        HttpMethods.Patch,
        HttpMethods.Delete,
    };

    public async Task InvokeAsync(HttpContext context, IOptions<AuthOptions> authOptions)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(authOptions);

        if (!MutatingMethods.Contains(context.Request.Method) ||
            !context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        if (!IsAllowedOrigin(context.Request, authOptions.Value))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(
                ApiErrorEnvelope.Create(ErrorCodes.AccesoDenegado, "Origen de solicitud no permitido."),
                context.RequestAborted);
            return;
        }

        // Fast-reject mutating route requests missing CSRF header or cookie BEFORE authentication
        // so forged requests cannot trigger PostgreSQL session lookups or slide expira_en (PS-15).
        // Full cryptographic antiforgery validation remains in CsrfAndOriginMiddleware after UseAuthentication().
        if (context.GetEndpoint() is RouteEndpoint)
        {
            var hasHeader = context.Request.Headers.TryGetValue("X-CSRF-TOKEN", out var csrfHeader) &&
                csrfHeader.Count > 0 &&
                !string.IsNullOrWhiteSpace(csrfHeader[0]);
            var csrfCookieName = AuthCookieNames.ResolveAntiforgery(authOptions.Value.CookieSecure);
            var hasCookie = context.Request.Cookies.TryGetValue(csrfCookieName, out var csrfCookie) &&
                !string.IsNullOrWhiteSpace(csrfCookie);

            if (!hasHeader || !hasCookie)
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(
                    ApiErrorEnvelope.Create(ErrorCodes.AccesoDenegado, "Token CSRF inválido o ausente."),
                    context.RequestAborted);
                return;
            }
        }

        await next(context);
    }

    private static bool IsAllowedOrigin(HttpRequest request, AuthOptions options)
    {
        string? normalizedOrigin = null;
        if (request.Headers.TryGetValue("Origin", out var originValues))
        {
            if (originValues.Count != 1)
            {
                return false;
            }

            normalizedOrigin = AuthOptionsBinder.NormalizeOrigin(originValues[0]);
            if (normalizedOrigin is null)
            {
                return false;
            }

            var expectedOrigin = AuthOptionsBinder.NormalizeOrigin($"{request.Scheme}://{request.Host}");
            var matchesSameOrigin = expectedOrigin is not null &&
                string.Equals(normalizedOrigin, expectedOrigin, StringComparison.OrdinalIgnoreCase);
            var matchesAllowedList = options.AllowedOrigins.Any(allowed =>
                string.Equals(normalizedOrigin, allowed, StringComparison.OrdinalIgnoreCase));

            if (!matchesSameOrigin && !matchesAllowedList)
            {
                return false;
            }
        }

        if (request.Headers.TryGetValue("Sec-Fetch-Site", out var fetchSiteValues))
        {
            if (fetchSiteValues.Count != 1)
            {
                return false;
            }

            var fetchSite = fetchSiteValues[0]?.Trim();
            if (!string.Equals(fetchSite, "same-origin", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(fetchSite, "none", StringComparison.OrdinalIgnoreCase))
            {
                var explicitAllowedOrigin = normalizedOrigin is not null &&
                    options.AllowedOrigins.Any(allowed =>
                        string.Equals(normalizedOrigin, allowed, StringComparison.OrdinalIgnoreCase));
                if (!explicitAllowedOrigin)
                {
                    return false;
                }
            }
        }

        return true;
    }
}

/// <summary>
/// Validates antiforgery token (<c>X-CSRF-TOKEN</c>) on all mutating <c>/api/*</c> route endpoints
/// BEFORE rate limiting so forged requests cannot exhaust victim quotas (PS-15, PS-33, PS-37).
/// </summary>
public sealed class CsrfAndOriginMiddleware(RequestDelegate next)
{
    private static readonly HashSet<string> MutatingMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Post,
        HttpMethods.Put,
        HttpMethods.Patch,
        HttpMethods.Delete,
    };

    public async Task InvokeAsync(HttpContext context, IAntiforgery antiforgery)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(antiforgery);

        if (!MutatingMethods.Contains(context.Request.Method) ||
            !context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        // Preserve canonical 404/405 status codes for unmatched routes or disallowed methods.
        if (context.GetEndpoint() is not RouteEndpoint)
        {
            await next(context);
            return;
        }

        try
        {
            await antiforgery.ValidateRequestAsync(context);
        }
        catch (AntiforgeryValidationException)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(
                ApiErrorEnvelope.Create(ErrorCodes.AccesoDenegado, "Token CSRF inválido o ausente."),
                context.RequestAborted);
            return;
        }

        await next(context);
    }
}
