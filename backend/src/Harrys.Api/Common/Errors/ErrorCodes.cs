namespace Harrys.Api.Common.Errors;

public static class ErrorCodes
{
    public const string DominioCorreoInvalido = "DOMINIO_CORREO_INVALIDO";
    public const string ValidacionInvalida = "VALIDACION_INVALIDA";
    public const string OtpInvalido = "OTP_INVALIDO";
    public const string Codigo2FaInvalido = "CODIGO_2FA_INVALIDO";
    public const string CredencialesInvalidas = "CREDENCIALES_INVALIDAS";
    public const string SesionRequerida = "SESION_REQUERIDA";
    public const string CuentaNoVerificada = "CUENTA_NO_VERIFICADA";
    public const string CambioPasswordRequerido = "CAMBIO_PASSWORD_REQUERIDO";
    public const string TotpRequerido = "TOTP_REQUERIDO";
    public const string AccesoDenegado = "ACCESO_DENEGADO";
    public const string RecursoNoEncontrado = "RECURSO_NO_ENCONTRADO";
    public const string UsuarioNoDisponible = "USUARIO_NO_DISPONIBLE";
    public const string TotpYaActivo = "TOTP_YA_ACTIVO";
    public const string StockInsuficiente = "STOCK_INSUFICIENTE";
    public const string StockInsuficienteRescate = "STOCK_INSUFICIENTE_RESCATE";
    public const string CupoLleno = "CUPO_LLENO";
    public const string FueraDeCorte = "FUERA_DE_CORTE";
    public const string ModalidadBloqueada = "MODALIDAD_BLOQUEADA";
    public const string TopeUnidades = "TOPE_UNIDADES";
    public const string CancelacionFueraDePlazo = "CANCELACION_FUERA_DE_PLAZO";
    public const string TopeFiadoExcedido = "TOPE_FIADO_EXCEDIDO";
    public const string FiadoNoPermitido = "FIADO_NO_PERMITIDO";
    public const string FueraDeVentanaMismoDia = "FUERA_DE_VENTANA_MISMO_DIA";
    public const string CanjeActivo = "CANJE_ACTIVO";
    public const string SaldoInsuficiente = "SALDO_INSUFICIENTE";
    public const string BajaBloqueada = "BAJA_BLOQUEADA";
    public const string OcupadoReintentar = "OCUPADO_REINTENTAR";
    public const string IdempotencyKeyReutilizada = "IDEMPOTENCY_KEY_REUTILIZADA";
    public const string LimiteExcedido = "LIMITE_EXCEDIDO";
    public const string ServicioNoDisponible = "SERVICIO_NO_DISPONIBLE";
    public const string ErrorInterno = "ERROR_INTERNO";
}
