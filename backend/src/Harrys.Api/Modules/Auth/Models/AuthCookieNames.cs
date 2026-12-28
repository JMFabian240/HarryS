namespace Harrys.Api.Modules.Auth.Models;

public static class AuthCookieNames
{
    public const string Session = "__Host-harrys_session";
    public const string SecondFactor = "__Host-harrys_2fa";
    public const string Device = "__Host-harrys_device";
    public const string Antiforgery = "__Host-harrys_csrf";
}
