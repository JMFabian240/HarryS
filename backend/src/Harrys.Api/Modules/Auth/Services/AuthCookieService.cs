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
            AuthCookieNames.Session,
            rawToken,
            BuildOptions(SameSiteMode.Lax, expiresAt));
    }

    public void DeleteSessionCookie(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Cookies.Delete(AuthCookieNames.Session, BuildOptions(SameSiteMode.Lax, expiresAt: null));
    }

    public void AppendTwoFactorCookie(HttpResponse response, string rawToken, DateTimeOffset expiresAt)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentException.ThrowIfNullOrEmpty(rawToken);

        response.Cookies.Append(
            AuthCookieNames.SecondFactor,
            rawToken,
            BuildOptions(SameSiteMode.Strict, expiresAt));
    }

    public void DeleteTwoFactorCookie(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Cookies.Delete(AuthCookieNames.SecondFactor, BuildOptions(SameSiteMode.Strict, expiresAt: null));
    }

    public void AppendDeviceCookie(HttpResponse response, string rawToken, DateTimeOffset expiresAt)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentException.ThrowIfNullOrEmpty(rawToken);

        response.Cookies.Append(
            AuthCookieNames.Device,
            rawToken,
            BuildOptions(SameSiteMode.Lax, expiresAt));
    }

    public void DeleteDeviceCookie(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Cookies.Delete(AuthCookieNames.Device, BuildOptions(SameSiteMode.Lax, expiresAt: null));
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
