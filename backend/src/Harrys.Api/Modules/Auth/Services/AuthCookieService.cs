using Harrys.Api.Modules.Auth.Models;
using Microsoft.Extensions.Options;

namespace Harrys.Api.Modules.Auth.Services;

/// <summary>
/// Emits hardened <c>__Host-*</c> cookies per PS-01, PS-42, and PS-44.
/// </summary>
public sealed class AuthCookieService(IOptions<AuthOptions> options) : IAuthCookieService
{
    public static readonly TimeSpan ClienteDeviceDuration = TimeSpan.FromDays(180);
    public static readonly TimeSpan AdminDeviceDuration = TimeSpan.FromDays(30);
    public static readonly TimeSpan MaxDeviceAbsoluteDuration = TimeSpan.FromDays(365);
    public static readonly TimeSpan TwoFactorCookieDuration = TimeSpan.FromMinutes(10);

    public void AppendSessionCookie(HttpResponse response, string rawToken, DateTimeOffset expiresAt)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentException.ThrowIfNullOrEmpty(rawToken);

        response.Cookies.Append(
            AuthCookieNames.ResolveSession(options.Value.CookieSecure),
            rawToken,
            BuildOptions(SameSiteMode.Lax, expiresAt));
    }

    public void DeleteSessionCookie(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Cookies.Delete(AuthCookieNames.ResolveSession(options.Value.CookieSecure), BuildOptions(SameSiteMode.Lax, expiresAt: null));
    }

    public void AppendTwoFactorCookie(HttpResponse response, string rawToken, DateTimeOffset expiresAt)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentException.ThrowIfNullOrEmpty(rawToken);

        response.Cookies.Append(
            AuthCookieNames.ResolveSecondFactor(options.Value.CookieSecure),
            rawToken,
            BuildOptions(SameSiteMode.Strict, expiresAt));
    }

    public void DeleteTwoFactorCookie(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Cookies.Delete(AuthCookieNames.ResolveSecondFactor(options.Value.CookieSecure), BuildOptions(SameSiteMode.Strict, expiresAt: null));
    }

    public void AppendDeviceCookie(HttpResponse response, string rawToken, DateTimeOffset expiresAt)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentException.ThrowIfNullOrEmpty(rawToken);

        response.Cookies.Append(
            AuthCookieNames.ResolveDevice(options.Value.CookieSecure),
            rawToken,
            BuildOptions(SameSiteMode.Lax, expiresAt));
    }

    public void DeleteDeviceCookie(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Cookies.Delete(AuthCookieNames.ResolveDevice(options.Value.CookieSecure), BuildOptions(SameSiteMode.Lax, expiresAt: null));
    }

    private CookieOptions BuildOptions(SameSiteMode sameSite, DateTimeOffset? expiresAt) => new()
    {
        HttpOnly = true,
        Secure = options.Value.CookieSecure,
        SameSite = sameSite,
        Path = "/",
        Domain = null,
        IsEssential = true,
        Expires = expiresAt,
    };
}
