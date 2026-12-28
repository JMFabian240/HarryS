namespace Harrys.Api.Modules.Auth.Models;

public static class AuthCookieNames
{
    public const string Session = "__Host-harrys_session";
    public const string SecondFactor = "__Host-harrys_2fa";
    public const string Device = "__Host-harrys_device";
    public const string Antiforgery = "__Host-harrys_csrf";

    public const string DevSession = "harrys_session";
    public const string DevSecondFactor = "harrys_2fa";
    public const string DevDevice = "harrys_device";
    public const string DevAntiforgery = "harrys_csrf";

    public static string ResolveSession(bool cookieSecure) => cookieSecure ? Session : DevSession;

    public static string ResolveSecondFactor(bool cookieSecure) => cookieSecure ? SecondFactor : DevSecondFactor;

    public static string ResolveDevice(bool cookieSecure) => cookieSecure ? Device : DevDevice;

    public static string ResolveAntiforgery(bool cookieSecure) => cookieSecure ? Antiforgery : DevAntiforgery;
}
