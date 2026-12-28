namespace Harrys.Api.Common.Security;

public static class RateLimitPolicyNames
{
    public const string AuthLogin = "AuthLogin";
    public const string AuthSegundoFactor = "AuthSegundoFactor";
    public const string AuthRegistro = "AuthRegistro";
    public const string AuthVerificarOtp = "AuthVerificarOtp";
    public const string AuthReenvioOtp = "AuthReenvioOtp";
    public const string AuthRecuperar = "AuthRecuperar";
    public const string PublicoLectura = "PublicoLectura";
    public const string AvisosLectura = "AvisosLectura";
    public const string ClienteLectura = "ClienteLectura";
    public const string ClienteOperaciones = "ClienteOperaciones";
    public const string CambiosCuenta = "CambiosCuenta";
    public const string Admin = "Admin";
    public const string AdminSubidaImagen = "AdminSubidaImagen";
}
