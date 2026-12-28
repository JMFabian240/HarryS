import type { OrdenClienteItem } from '@/features/admin/api'
import {
  asRecord,
  jsonResponse,
  matchPath,
  parseIntParam,
  todayDateMx,
  type MockModule,
} from './helpers'

let nextOrdenId = 950
const ordenes = new Map<number, OrdenClienteItem>()

export const adminVentasMock: MockModule = {
  name: 'admin-ventas',
  handle({ method, path, body }) {
    if (method === 'POST' && path === '/api/v1/admin/ventas-directas') {
      const payload = asRecord(body)
      const items = Array.isArray(payload.items) ? payload.items : []
      const lineas = items.map((raw) => {
        const item = asRecord(raw)
        const productoId = Number(item.producto_id ?? 101)
        const cantidad = Number(item.cantidad ?? 1)
        const esRemate = Boolean(item.es_remate)
        const unitario = esRemate ? 1200 : 2200
        return {
          producto_id: productoId,
          nombre_producto: `Producto #${productoId} (Mock)`,
          cantidad,
          es_remate: esRemate,
          precio_unitario_congelado_centavos: unitario,
          subtotal_centavos: unitario * cantidad,
        }
      })
      const total = lineas.reduce((sum, l) => sum + l.subtotal_centavos, 0)
      const id = nextOrdenId++
      const orden: OrdenClienteItem = {
        orden_id: id,
        codigo_corto: `VD-${id}`,
        fecha: todayDateMx(),
        fecha_entrega: todayDateMx(),
        modalidad: 'VENTA_DIRECTA',
        estado: 'ENTREGADA',
        estado_pago: 'PAGADO',
        total_centavos: total,
        lineas,
      }
      ordenes.set(id, orden)
      return jsonResponse(orden, 201)
    }

    const anularParams = matchPath(path, '/api/v1/admin/ventas-directas/:id/anular')
    if (method === 'POST' && anularParams) {
      const id = parseIntParam(anularParams.id) ?? 0
      const existing = ordenes.get(id)
      const updated: OrdenClienteItem = existing
        ? { ...existing, estado: 'ANULADA', estado_pago: 'REVERTIDO' }
        : {
            orden_id: id,
            codigo_corto: `VD-${id}`,
            fecha: todayDateMx(),
            fecha_entrega: todayDateMx(),
            modalidad: 'VENTA_DIRECTA',
            estado: 'ANULADA',
            estado_pago: 'REVERTIDO',
            total_centavos: 0,
            lineas: [],
          }
      ordenes.set(id, updated)
      return jsonResponse(updated)
    }

    return null
  },
}
