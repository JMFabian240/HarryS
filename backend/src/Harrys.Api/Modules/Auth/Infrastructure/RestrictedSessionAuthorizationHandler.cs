using Harrys.Api.Common.Errors;
using Harrys.Api.Common.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace Harrys.Api.Modules.Auth.Infrastructure;

public sealed class UnrestrictedSessionRequirement : IAuthorizationRequirement;

public sealed class UnrestrictedSessionAuthorizationHandler : AuthorizationHandler<UnrestrictedSessionRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        UnrestrictedSessionRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            return Task.CompletedTask;
        }

        // Test headers or legacy principals without the claim default to unrestricted unless explicitly restricted.
        var mustChangePassword = string.Equals(
            context.User.FindFirst(HarrysClaimTypes.DebeCambiarPassword)?.Value,
            "true",
            StringComparison.OrdinalIgnoreCase);

        if (context.User.IsInRole("ADMIN"))
        {
            var totpClaim = context.User.FindFirst(HarrysClaimTypes.TotpActivo)?.Value;
            var missingTotp = string.Equals(totpClaim, "false", StringComparison.OrdinalIgnoreCase);
            if (missingTotp)
            {
                context.Fail(new AuthorizationFailureReason(this, ErrorCodes.TotpRequerido));
                return Task.CompletedTask;
            }
        }

        if (mustChangePassword)
        {
            context.Fail(new AuthorizationFailureReason(this, ErrorCodes.CambioPasswordRequerido));
            return Task.CompletedTask;
        }

        context.Succeed(requirement);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Maps PS-39 (<c>TOTP_REQUERIDO</c>) and PS-14 (<c>CAMBIO_PASSWORD_REQUERIDO</c>) failures
/// to canonical 403 JSON envelopes (precedence: PS-39 &gt; PS-14).
/// </summary>
public sealed class HarrysAuthorizationMiddlewareResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _defaultHandler = new();

    public async Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Forbidden && authorizeResult.AuthorizationFailure is not null)
        {
            var reasons = authorizeResult.AuthorizationFailure.FailureReasons;
            if (reasons.Any(r => string.Equals(r.Message, ErrorCodes.TotpRequerido, StringComparison.Ordinal)))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(
                    ApiErrorEnvelope.Create(
                        ErrorCodes.TotpRequerido,
                        "Debes activar la verificación en dos pasos (TOTP) antes de operar."),
                    context.RequestAborted);
                return;
            }

            if (reasons.Any(r => string.Equals(r.Message, ErrorCodes.CambioPasswordRequerido, StringComparison.Ordinal)))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(
                    ApiErrorEnvelope.Create(
                        ErrorCodes.CambioPasswordRequerido,
                        "Debes cambiar tu contraseña temporal antes de continuar."),
                    context.RequestAborted);
                return;
            }
        }

        await _defaultHandler.HandleAsync(next, context, policy, authorizeResult);
    }
}
