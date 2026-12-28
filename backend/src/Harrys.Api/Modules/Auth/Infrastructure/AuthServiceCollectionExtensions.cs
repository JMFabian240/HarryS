using DnsClient;
using Harrys.Api.Common.Security;
using Harrys.Api.Modules.Auth.Models;
using Harrys.Api.Modules.Auth.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace Harrys.Api.Modules.Auth.Infrastructure;

public static class AuthServiceCollectionExtensions
{
    public static IServiceCollection AddHarrysAuthInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        AuthOptions authOptions,
        bool requireStrictEnvironment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(authOptions);

        services.Configure<AuthOptions>(opts => AuthOptionsBinder.Apply(configuration, opts));
        services.AddHarrysDataProtection(authOptions, requireStrictEnvironment);

        services.AddSingleton<ILookupClient>(_ => new LookupClient(new LookupClientOptions
        {
            Timeout = TimeSpan.FromSeconds(3),
            Retries = 1,
            UseCache = true,
        }));
        services.AddScoped<IDnsMxValidator, DnsClientMxValidator>();
        services.AddSingleton<IAuthCookieService, AuthCookieService>();
        services.AddScoped<ISesionService, SesionService>();

        services.AddSingleton<IAuthorizationHandler, UnrestrictedSessionAuthorizationHandler>();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, HarrysAuthorizationMiddlewareResultHandler>();

        services.AddAuthentication(SessionAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>(
                SessionAuthenticationHandler.SchemeName,
                _ => { });

        var unrestrictedRequirement = new UnrestrictedSessionRequirement();

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(unrestrictedRequirement)
                .Build())
            .AddPolicy(AuthPolicyNames.SessionAllowRestricted, policy =>
                policy.RequireAuthenticatedUser())
            .AddPolicy(AuthPolicyNames.AuthenticatedUser, policy =>
                policy.RequireAuthenticatedUser()
                    .AddRequirements(unrestrictedRequirement))
            .AddPolicy(AuthPolicyNames.AdminOnly, policy =>
                policy.RequireAuthenticatedUser()
                    .RequireRole("ADMIN")
                    .AddRequirements(unrestrictedRequirement))
            .AddPolicy(AuthPolicyNames.ClienteOnly, policy =>
                policy.RequireAuthenticatedUser()
                    .RequireRole("CLIENTE")
                    .AddRequirements(unrestrictedRequirement));

        services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-CSRF-TOKEN";
            options.Cookie.Name = AuthCookieNames.ResolveAntiforgery(authOptions.CookieSecure);
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = authOptions.CookieSecure
                ? CookieSecurePolicy.Always
                : CookieSecurePolicy.None;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.Path = "/";
            options.Cookie.Domain = null;
            options.Cookie.IsEssential = true;
        });

        services.AddHarrysRateLimiting(configuration);

        return services;
    }
}
