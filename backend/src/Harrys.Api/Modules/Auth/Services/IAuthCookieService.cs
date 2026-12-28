namespace Harrys.Api.Modules.Auth.Services;

public interface IAuthCookieService
{
    void AppendSessionCookie(HttpResponse response, string rawToken, DateTimeOffset expiresAt);

    void DeleteSessionCookie(HttpResponse response);

    void AppendTwoFactorCookie(HttpResponse response, string rawToken, DateTimeOffset expiresAt);

    void DeleteTwoFactorCookie(HttpResponse response);

    void AppendDeviceCookie(HttpResponse response, string rawToken, DateTimeOffset expiresAt);

    void DeleteDeviceCookie(HttpResponse response);
}
