import type {
  EmailOutboxItem,
  EmailProveedorUsoResumen,
  OutboxAdminResponse,
} from '@/features/admin/api'
import { jsonResponse, nowIso, paginate, type MockModule } from './helpers'

const PROVEEDORES: EmailProveedorUsoResumen[] = [
  {
    proveedor: 'Brevo (Mock)',
    enviados_hoy: 12,
    limite_diario: 300,
    enviados_mes: 148,
    limite_mensual: 9000,
    cuota_agotada_hasta: null,
  },
  {
    proveedor: 'Resend (Mock)',
    enviados_hoy: 0,
    limite_diario: 100,
    enviados_mes: 14,
    limite_mensual: 3000,
    cuota_agotada_hasta: null,
  },
]

const ITEMS: EmailOutboxItem[] = [
  {
    id: 10,
    plantilla: 'Código de verificación',
    prioridad: 'P1',
    estado: 'ENVIADO',
    intentos: 1,
    ultimo_error: null,
    creado_en: nowIso(),
    enviado_en: nowIso(),
  },
  {
    id: 11,
    plantilla: 'Recordatorio de apartado',
    prioridad: 'P2',
    estado: 'PENDIENTE',
    intentos: 0,
    ultimo_error: null,
    creado_en: nowIso(),
    enviado_en: null,
  },
]

export const adminAvisosMock: MockModule = {
  name: 'admin-avisos',
  handle({ method, path, url }) {
    if (method === 'GET' && path === '/api/v1/admin/avisos/outbox') {
      const estado = url.searchParams.get('estado')
      const prioridad = url.searchParams.get('prioridad')
      const filtered = ITEMS.filter((item) => {
        if (estado && item.estado !== estado) return false
        if (prioridad && item.prioridad !== prioridad) return false
        return true
      })
      const response: OutboxAdminResponse = {
        ...paginate(filtered, url),
        proveedores: PROVEEDORES,
      }
      return jsonResponse(response)
    }
    return null
  },
}
