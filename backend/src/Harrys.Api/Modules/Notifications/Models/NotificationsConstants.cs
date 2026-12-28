namespace Harrys.Api.Modules.Notifications.Models;

public static class EmailPriorities
{
    public const string P1 = "P1";
    public const string P2 = "P2";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        P1,
        P2,
    };
}

public static class EmailOutboxStates
{
    public const string Pendiente = "PENDIENTE";
    public const string Enviado = "ENVIADO";
    public const string Fallido = "FALLIDO";
    public const string Expirado = "EXPIRADO";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        Pendiente,
        Enviado,
        Fallido,
        Expirado,
    };
}

public static class AvisoTipos
{
    public const string Manual = "MANUAL";
    public const string AlertaCuotaSmtp80 = "ALERTA_CUOTA_SMTP_80";
    public const string AlertaCuotaAnon40 = "ALERTA_CUOTA_ANON_40";
    public const string Sistema = "SISTEMA";
}

public static class EmailTemplateSubjects
{
    public const string ArcoBajaConfirmacion = "Confirmación de baja ARCO — Harry'S";
    public const string RegistroOtpPrefix = "Código de verificación";
    public const string RecuperarPasswordPrefix = "Recuperación de contraseña";

    public static bool IsArcoBajaConfirmation(string asunto) =>
        asunto.Contains("baja ARCO", StringComparison.OrdinalIgnoreCase);

    public static bool IsAnonymousFlowSubject(string asunto) =>
        asunto.StartsWith(RegistroOtpPrefix, StringComparison.OrdinalIgnoreCase) ||
        asunto.Contains("OTP", StringComparison.OrdinalIgnoreCase);
}
