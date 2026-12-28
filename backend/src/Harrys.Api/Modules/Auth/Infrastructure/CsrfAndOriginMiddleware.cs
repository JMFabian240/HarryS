using System.Security.Cryptography;
using Harrys.Api.Common.Errors;
using Harrys.Api.Modules.Auth.Models;
using Harrys.Api.Modules.Auth.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace Harrys.Api.Modules.Auth.Infrastructure;

/// <summary>
/// Enforces strict <c>Origin</c> / <c>Sec-Fetch-Site</c> checks on all mutating <c>/api/*</c> requests
/// BEFORE authentication and rate limiting (PS-15).
/// </summary>
public sealed class OriginCheckMiddleware(
    RequestDelegate next,
    IDataProtectionProvider dataProtectionProvider)
{
    private const string AntiforgeryPurpose = "Microsoft.AspNetCore.Antiforgery.AntiforgeryToken.v1";

    private static readonly HashSet<string> MutatingMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Post,
        HttpMethods.Put,
        HttpMethods.Patch,
        HttpMethods.Delete,
    };

    private readonly IDataProtector _antiforgeryProtector =
        dataProtectionProvider.CreateProtector(AntiforgeryPurpose);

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

        // Fast-reject mutating route requests with missing, duplicated, or non-authentic CSRF header/cookie
        // BEFORE authentication so forged requests cannot trigger PostgreSQL session lookups (PS-15).
        // Full token-pair & user-binding validation remains in CsrfAndOriginMiddleware after UseAuthentication().
        if (context.GetEndpoint() is RouteEndpoint)
        {
            var hasValidHeader = context.Request.Headers.TryGetValue("X-CSRF-TOKEN", out var csrfHeader) &&
                csrfHeader.Count == 1 &&
                IsProtectedAntiforgeryPayload(csrfHeader[0]);
            var csrfCookieName = AuthCookieNames.ResolveAntiforgery(authOptions.Value.CookieSecure);
            var hasValidCookie = context.Request.Cookies.TryGetValue(csrfCookieName, out var csrfCookie) &&
                IsProtectedAntiforgeryPayload(csrfCookie);

            if (!hasValidHeader || !hasValidCookie)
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

    private bool IsProtectedAntiforgeryPayload(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        try
        {
            var protectedBytes = WebEncoders.Base64UrlDecode(token);
            _ = _antiforgeryProtector.Unprotect(protectedBytes);
            return true;
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or CryptographicException)
        {
            return false;
        }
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

    public async Task InvokeAsync(
        HttpContext context,
        IAntiforgery antiforgery,
        ISesionService sesionService)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(antiforgery);
        ArgumentNullException.ThrowIfNull(sesionService);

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

        // Slide expira_en only after full CSRF validation succeeds so replayed/forged pairs never extend sessions.
        if (context.Items.TryGetValue(SessionAuthenticationHandler.PendingSlideSessionItemKey, out var item) &&
            item is ValidatedSessionResult pendingSession)
        {
            context.Items.Remove(SessionAuthenticationHandler.PendingSlideSessionItemKey);
            var slid = await sesionService.TrySlideSessionAsync(pendingSession, context.RequestAborted);
            if (!slid)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsJsonAsync(
                    ApiErrorEnvelope.Create(ErrorCodes.SesionRequerida, "Sesión inválida o expirada."),
                    context.RequestAborted);
                return;
            }
        }

        await next(context);
    }
}
