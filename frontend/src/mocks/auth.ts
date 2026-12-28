import type { LoginResponse, PerfilResponse, UsuarioSesion } from '@/shared/api/types'
import type { DispositivoItem, SolicitudArcoItem, TipoSolicitudArco } from '@/features/auth/api'
import {
  asRecord,
  emptyResponse,
  errorResponse,
  jsonResponse,
  matchPath,
  nowIso,
  parseIntParam,
  type MockModule,
} from './helpers'

const STORAGE_KEY = 'harrys_mock_session_role'

const ADMIN_USER: UsuarioSesion = {
  id: 1,
  username: 'admin',
  nombre: 'Administrador Harry´S',
  rol: 'ADMIN',
  correo_verificado: true,
  totp_activo: true,
}

const CLIENTE_USER: UsuarioSesion = {
  id: 2,
  username: 'maria.gomez',
  nombre: 'María Gómez',
  rol: 'CLIENTE',
  correo_verificado: true,
  totp_activo: false,
}

function getStoredRole(): 'ADMIN' | 'CLIENTE' | null {
  const value = globalThis.sessionStorage?.getItem(STORAGE_KEY)
  if (value === 'ADMIN' || value === 'CLIENTE') {
    return value
  }
  return null
}

function setStoredRole(role: 'ADMIN' | 'CLIENTE' | null): void {
  if (!globalThis.sessionStorage) {
    return
  }
  if (role === null) {
    globalThis.sessionStorage.removeItem(STORAGE_KEY)
  } else {
    globalThis.sessionStorage.setItem(STORAGE_KEY, role)
  }
}

let dispositivos: DispositivoItem[] = [
  {
    id: 1,
    etiqueta: 'Navegador actual (Mock)',
    creado_en: '2026-12-01T14:00:00Z',
    ultimo_uso_en: nowIso(),
    expira_en: '2027-01-30T14:00:00Z',
  },
]

let nextArcoId = 20

function buildPerfil(user: UsuarioSesion): PerfilResponse {
  if (user.rol === 'ADMIN') {
    return {
      usuario: user,
      email: 'admin@harrys.local',
      telefono: '5512340000',
      strikes_compras: 0,
      strikes_apartados_pedidos: 0,
      bloqueo_compras: false,
      bloqueo_apartados_pedidos: false,
      fiado_activo: false,
      limite_fiado_centavos: 0,
      adeudo_fiado_centavos: 0,
      puntos_actuales: 0,
    }
  }
  return {
    usuario: user,
    email: 'maria.gomez@uni.edu.mx',
    telefono: '5512345678',
    strikes_compras: 1,
    strikes_apartados_pedidos: 0,
    bloqueo_compras: false,
    bloqueo_apartados_pedidos: false,
    progreso_rehab_compras: 2,
    progreso_rehab_apartados: 0,
    fiado_activo: true,
    limite_fiado_centavos: 15000,
    adeudo_fiado_centavos: 3500,
    margen_fiado_centavos: 11500,
    adeudos_fiados: [
      {
        pago_id: 501,
        orden_id: 901,
        codigo_corto: 'H-4821',
        fecha: '2026-12-20',
        monto_centavos: 3500,
        estado_pago: 'FIADO',
      },
    ],
    puntos_actuales: 120,
  }
}

export const authMock: MockModule = {
  name: 'auth',
  handle({ method, path, body }) {
    if (method === 'GET' && path === '/api/v1/auth/csrf') {
      return jsonResponse({ token: 'mock-csrf-token' })
    }

    if (method === 'GET' && path === '/api/v1/auth/aviso-privacidad') {
      return jsonResponse({
        version: '1.0-mock',
        vigente_desde: '2026-12-01',
        contenido:
          'Aviso de privacidad de demostración (modo mock). Los datos mostrados son ficticios y no se envían a ningún servidor.',
      })
    }

    if (method === 'GET' && path === '/api/v1/auth/perfil') {
      const role = getStoredRole()
      if (!role) {
        return errorResponse(401, 'NO_AUTENTICADO', 'Inicia sesión para consultar tu perfil.')
      }
      return jsonResponse(buildPerfil(role === 'ADMIN' ? ADMIN_USER : CLIENTE_USER))
    }

    if (method === 'POST' && path === '/api/v1/auth/login') {
      const payload = asRecord(body)
      const identificador = String(payload.identificador ?? '').toLowerCase()
      const user = identificador.includes('admin') ? ADMIN_USER : CLIENTE_USER
      setStoredRole(user.rol)
      const response: LoginResponse = {
        requiere_segundo_factor: false,
        metodo: null,
        requiere_cambio_password: false,
        usuario: user,
      }
      return jsonResponse(response)
    }

    if (method === 'POST' && path === '/api/v1/auth/segundo-factor') {
      const role = getStoredRole() ?? 'CLIENTE'
      const user = role === 'ADMIN' ? ADMIN_USER : CLIENTE_USER
      setStoredRole(user.rol)
      return jsonResponse({
        usuario: user,
        requiere_cambio_password: false,
        dispositivo_recordado: Boolean(asRecord(body).recordar_dispositivo),
      })
    }

    if (method === 'POST' && path === '/api/v1/auth/logout') {
      setStoredRole(null)
      return emptyResponse(204)
    }

    if (method === 'POST' && path === '/api/v1/auth/registro') {
      return jsonResponse({ message: 'Registro simulado. Usa el código 123456.' }, 201)
    }

    if (method === 'POST' && path === '/api/v1/auth/verificar-otp') {
      return jsonResponse({ correo_verificado: true, message: 'Correo verificado (mock).' })
    }

    if (
      method === 'POST' &&
      (path === '/api/v1/auth/registro/reenviar-otp' ||
        path === '/api/v1/auth/registro/corregir-correo' ||
        path === '/api/v1/auth/recuperar-password' ||
        path === '/api/v1/auth/restablecer-password' ||
        path === '/api/v1/auth/cambiar-password' ||
        path === '/api/v1/auth/cambiar-correo' ||
        path === '/api/v1/auth/confirmar-correo' ||
        path === '/api/v1/auth/totp/desactivar')
    ) {
      return jsonResponse({ message: 'Operación simulada correctamente (mock).' })
    }

    if (method === 'DELETE' && path === '/api/v1/auth/registro/cancelar') {
      return emptyResponse(204)
    }

    if (method === 'POST' && path === '/api/v1/auth/totp/configurar') {
      return jsonResponse({
        secreto_base32: 'JBSWY3DPEHPK3PXP',
        otpauth_uri: 'otpauth://totp/Harrys:mock?secret=JBSWY3DPEHPK3PXP&issuer=Harrys',
      })
    }

    if (method === 'POST' && path === '/api/v1/auth/totp/activar') {
      return jsonResponse({
        totp_activo: true,
        codigos_recuperacion: ['MOCK-0001', 'MOCK-0002', 'MOCK-0003', 'MOCK-0004'],
      })
    }

    if (method === 'GET' && path === '/api/v1/auth/dispositivos') {
      return jsonResponse(dispositivos)
    }

    const dispParams = matchPath(path, '/api/v1/auth/dispositivos/:id')
    if (method === 'DELETE' && dispParams) {
      const id = parseIntParam(dispParams.id)
      dispositivos = dispositivos.filter((d) => d.id !== id)
      return emptyResponse(204)
    }

    if (method === 'POST' && path === '/api/v1/auth/arco/solicitar') {
      const payload = asRecord(body)
      const solicitud: SolicitudArcoItem = {
        id: nextArcoId++,
        cliente_id: CLIENTE_USER.id,
        tipo: (payload.tipo as TipoSolicitudArco | undefined) ?? 'ACCESO',
        estado: 'PENDIENTE',
        motivo: typeof payload.motivo === 'string' ? payload.motivo : null,
        creado_en: nowIso(),
        atendida_por_admin_en: null,
      }
      return jsonResponse(solicitud, 201)
    }

    return null
  },
}
