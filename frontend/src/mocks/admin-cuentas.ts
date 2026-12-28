import type { CuentaAdminItem, SolicitudArcoItem } from '@/features/admin/api'
import {
  asRecord,
  emptyResponse,
  errorResponse,
  jsonResponse,
  matchPath,
  nowIso,
  paginate,
  parseIntParam,
  type MockModule,
} from './helpers'

let cuentas: CuentaAdminItem[] = [
  {
    cuenta_id: 2,
    usuario_id: 2,
    cliente_id: 2,
    username: 'maria.gomez',
    nombre: 'María Gómez',
    email: 'maria.gomez@uni.edu.mx',
    telefono: '5512345678',
    rol: 'CLIENTE',
    correo_verificado: true,
    totp_activo: false,
    activo: true,
    strikes_compras: 1,
    strikes_apartados_pedidos: 0,
    bloqueo_compras: false,
    bloqueo_apartados_pedidos: false,
    adeudo_fiado_centavos: 3500,
    puntos_disponibles: 120,
  },
  {
    cuenta_id: 3,
    usuario_id: 3,
    cliente_id: 3,
    username: 'luis.perez',
    nombre: 'Luis Pérez',
    email: 'luis.perez@uni.edu.mx',
    telefono: '5598765432',
    rol: 'CLIENTE',
    correo_verificado: false,
    verificacion_expira_en: '2026-12-29T23:59:59Z',
    totp_activo: false,
    activo: true,
    strikes_compras: 0,
    strikes_apartados_pedidos: 0,
    bloqueo_compras: false,
    bloqueo_apartados_pedidos: false,
    adeudo_fiado_centavos: 0,
    puntos_disponibles: 0,
  },
]

const solicitudesArco: SolicitudArcoItem[] = [
  {
    id: 1,
    cliente_id: 2,
    tipo: 'ACCESO',
    estado: 'PENDIENTE',
    motivo: 'Solicitud de copia de datos personales (mock).',
    tiene_strikes_activos: true,
    creado_en: nowIso(),
    atendida_por_admin_en: null,
  },
]

export const adminCuentasMock: MockModule = {
  name: 'admin-cuentas',
  handle({ method, path, url, body }) {
    if (method === 'GET' && path === '/api/v1/admin/cuentas') {
      const soloPendientes = url.searchParams.get('solo_pendientes') === 'true'
      const q = (url.searchParams.get('q') ?? '').trim().toLowerCase()
      const filtered = cuentas.filter((c) => {
        if (soloPendientes && c.correo_verificado) return false
        if (
          q &&
          !c.username.toLowerCase().includes(q) &&
          !c.nombre.toLowerCase().includes(q) &&
          !c.email.toLowerCase().includes(q)
        ) {
          return false
        }
        return true
      })
      return jsonResponse(paginate(filtered, url))
    }

    const corregirParams = matchPath(path, '/api/v1/admin/cuentas/:id/corregir-correo')
    if (corregirParams && method === 'PATCH') {
      const id = parseIntParam(corregirParams.id)
      const cuenta = cuentas.find((c) => c.cuenta_id === id)
      if (!cuenta) return errorResponse(404, 'NO_ENCONTRADO', 'Cuenta no encontrada.')
      const nuevoEmail = asRecord(body).nuevo_email
      if (typeof nuevoEmail === 'string' && nuevoEmail.trim()) {
        cuenta.email = nuevoEmail.trim()
      }
      return jsonResponse({ message: 'Correo actualizado (mock).' })
    }

    const pendienteParams = matchPath(path, '/api/v1/admin/cuentas/:id/pendiente')
    if (pendienteParams && method === 'DELETE') {
      const id = parseIntParam(pendienteParams.id)
      cuentas = cuentas.filter((c) => c.cuenta_id !== id)
      return emptyResponse(204)
    }

    const passParams = matchPath(path, '/api/v1/admin/cuentas/:id/restablecer-password')
    if (passParams && method === 'POST') {
      return jsonResponse({
        password_temporal: 'MockTemp!2026',
        debe_cambiar_password: true,
      })
    }

    const totpParams = matchPath(path, '/api/v1/admin/cuentas/:id/reiniciar-totp')
    if (totpParams && method === 'POST') {
      const id = parseIntParam(totpParams.id)
      const cuenta = cuentas.find((c) => c.cuenta_id === id)
      if (cuenta) cuenta.totp_activo = false
      return emptyResponse(204)
    }

    if (method === 'GET' && path === '/api/v1/admin/cuentas/arco') {
      const estado = url.searchParams.get('estado')
      const filtered = estado ? solicitudesArco.filter((s) => s.estado === estado) : solicitudesArco
      return jsonResponse(paginate(filtered, url))
    }

    const resolverParams = matchPath(path, '/api/v1/admin/cuentas/arco/:id/resolver')
    if (resolverParams && method === 'POST') {
      const id = parseIntParam(resolverParams.id)
      const solicitud = solicitudesArco.find((s) => s.id === id)
      if (!solicitud) return errorResponse(404, 'NO_ENCONTRADO', 'Solicitud ARCO no encontrada.')
      const p = asRecord(body)
      solicitud.estado = p.decision === 'APROBAR' ? 'APROBADA' : 'RECHAZADA'
      solicitud.motivo = typeof p.motivo === 'string' ? p.motivo : solicitud.motivo
      solicitud.atendida_por_admin_en = nowIso()
      return jsonResponse(solicitud)
    }

    return null
  },
}
