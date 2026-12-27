import { apiRequest } from '@/shared/api/client'
import type { LoginResponse, UsuarioSesion } from '@/shared/api/types'

export interface MensajeGenericoResponse {
  message: string
}

export interface AvisoPrivacidadResponse {
  version: string
  vigente_desde: string
  contenido: string
}

export interface RegistroRequest {
  username: string
  nombre: string
  email: string
  telefono: string
  password: string
  acepta_privacidad: true
}

export interface VerificarOtpRequest {
  email: string
  codigo: string
}

export interface VerificarOtpResponse {
  correo_verificado: true
  message: string
}

export interface ReenviarOtpRequest {
  email: string
}

export interface CorregirCorreoPendienteRequest {
  username: string
  password: string
  nuevo_email: string
}

export interface CancelarRegistroRequest {
  username: string
  email: string
  password: string
}

export interface LoginRequest {
  identificador: string
  password: string
  codigo_arranque?: string
}

export interface SegundoFactorRequest {
  codigo: string
  recordar_dispositivo: boolean
}

export interface SegundoFactorResponse {
  usuario: UsuarioSesion
  requiere_cambio_password: boolean
  dispositivo_recordado: boolean
}

export interface PasswordActualRequest {
  password_actual: string
}

export interface TotpConfigurarResponse {
  secreto_base32: string
  otpauth_uri: string
}

export interface TotpActivarRequest {
  password_actual: string
  codigo_totp: string
}

export interface TotpActivarResponse {
  totp_activo: true
  codigos_recuperacion: string[]
}

export interface TotpDesactivarRequest {
  password_actual: string
  codigo_totp: string
}

export interface DispositivoItem {
  id: number
  etiqueta?: string | null
  creado_en: string
  ultimo_uso_en: string
  expira_en: string
}

export interface RecuperarPasswordRequest {
  email: string
}

export interface RestablecerPasswordRequest {
  token: string
  password_nueva: string
}

export interface CambiarPasswordRequest {
  password_actual: string
  password_nueva: string
}

export interface CambiarCorreoRequest {
  password_actual: string
  nuevo_email: string
}

export interface ConfirmarCorreoRequest {
  codigo: string
}

export type TipoSolicitudArco = 'ACCESO' | 'RECTIFICACION' | 'CANCELACION' | 'OPOSICION'
export type EstadoSolicitudArco = 'PENDIENTE' | 'APROBADA' | 'RECHAZADA'

export interface SolicitarArcoRequest {
  tipo: TipoSolicitudArco
  motivo?: string | null
}

export interface SolicitudArcoItem {
  id: number
  cliente_id: number
  tipo: TipoSolicitudArco
  estado: EstadoSolicitudArco
  motivo?: string | null
  tiene_strikes_activos?: boolean
  creado_en: string
  atendida_por_admin_en?: string | null
}

export function getAvisoPrivacidad(): Promise<AvisoPrivacidadResponse> {
  return apiRequest<AvisoPrivacidadResponse>('/api/v1/auth/aviso-privacidad')
}

export function registrarCuenta(payload: RegistroRequest): Promise<MensajeGenericoResponse> {
  return apiRequest<MensajeGenericoResponse>('/api/v1/auth/registro', {
    method: 'POST',
    body: payload,
  })
}

export function verificarOtpRegistro(payload: VerificarOtpRequest): Promise<VerificarOtpResponse> {
  return apiRequest<VerificarOtpResponse>('/api/v1/auth/verificar-otp', {
    method: 'POST',
    body: payload,
  })
}

export function reenviarOtpRegistro(payload: ReenviarOtpRequest): Promise<MensajeGenericoResponse> {
  return apiRequest<MensajeGenericoResponse>('/api/v1/auth/registro/reenviar-otp', {
    method: 'POST',
    body: payload,
  })
}

export function corregirCorreoPendiente(
  payload: CorregirCorreoPendienteRequest,
): Promise<MensajeGenericoResponse> {
  return apiRequest<MensajeGenericoResponse>('/api/v1/auth/registro/corregir-correo', {
    method: 'POST',
    body: payload,
  })
}

export function cancelarRegistroPendiente(payload: CancelarRegistroRequest): Promise<void> {
  return apiRequest<void>('/api/v1/auth/registro/cancelar', {
    method: 'DELETE',
    body: payload,
  })
}

export function iniciarSesion(payload: LoginRequest): Promise<LoginResponse> {
  return apiRequest<LoginResponse>('/api/v1/auth/login', {
    method: 'POST',
    body: payload,
  })
}

export function completarSegundoFactor(
  payload: SegundoFactorRequest,
): Promise<SegundoFactorResponse> {
  return apiRequest<SegundoFactorResponse>('/api/v1/auth/segundo-factor', {
    method: 'POST',
    body: payload,
  })
}

export function configurarTotp(payload: PasswordActualRequest): Promise<TotpConfigurarResponse> {
  return apiRequest<TotpConfigurarResponse>('/api/v1/auth/totp/configurar', {
    method: 'POST',
    body: payload,
  })
}

export function activarTotp(payload: TotpActivarRequest): Promise<TotpActivarResponse> {
  return apiRequest<TotpActivarResponse>('/api/v1/auth/totp/activar', {
    method: 'POST',
    body: payload,
  })
}

export function desactivarTotp(payload: TotpDesactivarRequest): Promise<MensajeGenericoResponse> {
  return apiRequest<MensajeGenericoResponse>('/api/v1/auth/totp/desactivar', {
    method: 'POST',
    body: payload,
  })
}

export function listarDispositivos(): Promise<DispositivoItem[]> {
  return apiRequest<DispositivoItem[]>('/api/v1/auth/dispositivos')
}

export function revocarDispositivo(dispositivoId: number): Promise<void> {
  return apiRequest<void>(`/api/v1/auth/dispositivos/${dispositivoId}`, {
    method: 'DELETE',
  })
}

export function solicitarRecuperacionPassword(
  payload: RecuperarPasswordRequest,
): Promise<MensajeGenericoResponse> {
  return apiRequest<MensajeGenericoResponse>('/api/v1/auth/recuperar-password', {
    method: 'POST',
    body: payload,
  })
}

export function restablecerPassword(
  payload: RestablecerPasswordRequest,
): Promise<MensajeGenericoResponse> {
  return apiRequest<MensajeGenericoResponse>('/api/v1/auth/restablecer-password', {
    method: 'POST',
    body: payload,
  })
}

export function cambiarPassword(payload: CambiarPasswordRequest): Promise<MensajeGenericoResponse> {
  return apiRequest<MensajeGenericoResponse>('/api/v1/auth/cambiar-password', {
    method: 'POST',
    body: payload,
  })
}

export function solicitarCambioCorreo(
  payload: CambiarCorreoRequest,
): Promise<MensajeGenericoResponse> {
  return apiRequest<MensajeGenericoResponse>('/api/v1/auth/cambiar-correo', {
    method: 'POST',
    body: payload,
  })
}

export function confirmarCambioCorreo(
  payload: ConfirmarCorreoRequest,
): Promise<MensajeGenericoResponse> {
  return apiRequest<MensajeGenericoResponse>('/api/v1/auth/confirmar-correo', {
    method: 'POST',
    body: payload,
  })
}

export function solicitarArco(payload: SolicitarArcoRequest): Promise<SolicitudArcoItem> {
  return apiRequest<SolicitudArcoItem>('/api/v1/auth/arco/solicitar', {
    method: 'POST',
    body: payload,
  })
}
