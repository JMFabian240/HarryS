namespace Harrys.Api.Modules.Auth.Models;

/// <summary>
/// Configurable limits matching politica-seguridad-harrys.md §9.1 (PS-33, PS-37).
/// </summary>
public sealed class RateLimitOptions
{
    public int AuthLoginIpPerMinute { get; set; } = 60;
    public int AuthSegundoFactorIpPerMinute { get; set; } = 60;
    public int AuthRegistroIpPerHour { get; set; } = 60;
    public int AuthVerificarOtpIpPerMinute { get; set; } = 60;
    public int AuthReenvioOtpIpPerHour { get; set; } = 60;
    public int AuthRecuperarIpPerHour { get; set; } = 30;
    public int PublicoLecturaIpPerMinute { get; set; } = 300;
    public int ClienteLecturaPerMinute { get; set; } = 120;
    public int ClienteOperacionesPerMinute { get; set; } = 20;
    public int ClienteOperacionesConcurrency { get; set; } = 1;
    public int CambiosCuentaPerHour { get; set; } = 10;
    public int AdminPerMinute { get; set; } = 600;
    public int AdminSubidaImagenPerMinute { get; set; } = 30;
}
