using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Harrys.Api.Common.Security;
using Harrys.Api.Modules.Auth.Models;
using Harrys.Api.Modules.Auth.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Harrys.Api.Modules.Auth.Infrastructure;

/// <summary>
/// Cookie-based authentication handler backed by PostgreSQL <c>sesion_usuario</c> (PS-01..PS-04).
/// Never issues HTML redirects; relies on <c>UseStatusCodePages</c> for canonical JSON envelopes.
/// </summary>
public sealed class SessionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    ISesionService sesionService,
    IOptions<AuthOptions> authOptions)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "HarrysSession";
    internal const string PendingSlideSessionItemKey = "Harrys.Auth.PendingSlideSession";

    private static readonly HashSet<string> MutatingMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Post,
        HttpMethods.Put,
        HttpMethods.Patch,
        HttpMethods.Delete,
    };

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // Avoid PostgreSQL session lookups on infrastructure endpoints that never need authentication.
        if (Request.Path.StartsWithSegments("/api/v1/health", StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.NoResult();
        }

        var cookieName = AuthCookieNames.ResolveSession(authOptions.Value.CookieSecure);
        if (!Request.Cookies.TryGetValue(cookieName, out var rawToken) ||
            string.IsNullOrWhiteSpace(rawToken))
        {
            return AuthenticateResult.NoResult();
        }

        if (rawToken.Length is < 16 or > 256)
        {
            return AuthenticateResult.Fail("Sesión inválida o expirada.");
        }

        var deferSlideForCsrf = MutatingMethods.Contains(Request.Method) &&
            Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase);

        var validated = await sesionService.ValidateSessionAsync(
            rawToken,
            allowSlide: !deferSlideForCsrf,
            Context.RequestAborted);
        if (validated is null)
        {
            return AuthenticateResult.Fail("Sesión inválida o expirada.");
        }

        if (deferSlideForCsrf)
        {
            Context.Items[PendingSlideSessionItemKey] = validated;
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, validated.UsuarioId.ToString(CultureInfo.InvariantCulture)),
            new Claim(ClaimTypes.Role, validated.Rol),
            new Claim(HarrysClaimTypes.CuentaAccesoId, validated.CuentaAccesoId.ToString(CultureInfo.InvariantCulture)),
            new Claim(HarrysClaimTypes.SesionId, validated.SesionId.ToString(CultureInfo.InvariantCulture)),
            new Claim(HarrysClaimTypes.DebeCambiarPassword, validated.DebeCambiarPassword ? "true" : "false"),
            new Claim(HarrysClaimTypes.TotpActivo, validated.TotpActivo ? "true" : "false"),
        };

        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);
        return AuthenticateResult.Success(ticket);
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    }

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }
}
