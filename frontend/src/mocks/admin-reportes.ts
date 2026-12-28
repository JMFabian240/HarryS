import type {
  RankingRotacionItem,
  RegistroAuditoriaItem,
  ReportePeriodoResponse,
  ResumenDiarioResponse,
} from '@/features/admin/api'
import { jsonResponse, nowIso, paginate, todayDateMx, type MockModule } from './helpers'

const ROTACION: RankingRotacionItem[] = [
  {
    producto_id: 101,
    nombre: 'Café Americano 12 oz',
    unidades_vendidas: 42,
    ingresos_centavos: 92400,
  },
  {
    producto_id: 104,
    nombre: 'Chilaquiles verdes con pollo',
    unidades_vendidas: 28,
    ingresos_centavos: 134400,
  },
  {
    producto_id: 103,
    nombre: 'Papas naturales 45 g',
    unidades_vendidas: 19,
    ingresos_centavos: 34200,
  },
]

const AUDITORIA: RegistroAuditoriaItem[] = [
  {
    id: 1,
    actor_id: 1,
    accion: 'CONFIG_ACTUALIZADA',
    entidad: 'configuracion_sistema',
    entidad_id: 1,
    motivo: 'Ajuste de horario de prueba (mock)',
    creado_en: nowIso(),
  },
  {
    id: 2,
    actor_sistema: 'OutboxWorker',
    accion: 'OUTBOX_ENVIADO',
    entidad: 'email_outbox',
    entidad_id: 10,
    motivo: 'Notificación de demostración (mock)',
    creado_en: nowIso(),
  },
]

export const adminReportesMock: MockModule = {
  name: 'admin-reportes',
  handle({ method, path, url }) {
    if (method !== 'GET') {
      return null
    }
    if (path === '/api/v1/admin/reportes/diario') {
      const resumen: ResumenDiarioResponse = {
        fecha: url.searchParams.get('fecha') ?? todayDateMx(),
        total_recaudado_centavos: 185000,
        efectivo_centavos: 112000,
        tarjeta_terminal_centavos: 43000,
        transferencia_centavos: 30000,
        fiado_por_cobrar_centavos: 3500,
        ordenes_entregadas: 27,
        anulaciones: 1,
      }
      return jsonResponse(resumen)
    }
    if (path === '/api/v1/admin/reportes/periodo') {
      const reporte: ReportePeriodoResponse = {
        desde: url.searchParams.get('desde') ?? todayDateMx(),
        hasta: url.searchParams.get('hasta') ?? todayDateMx(),
        total_recaudado_centavos: 942000,
        cogs_centavos: 512000,
        costo_recompensas_canjeadas_centavos: 18000,
        perdida_incobrables_centavos: 0,
        ganancia_neta_centavos: 412000,
        perdida_merma_informativa_centavos: 9500,
        autoconsumo_informativo_centavos: 4400,
      }
      return jsonResponse(reporte)
    }
    if (path === '/api/v1/admin/reportes/rotacion') {
      const orden = url.searchParams.get('orden') === 'asc' ? 'asc' : 'desc'
      const sorted = [...ROTACION].sort((a, b) =>
        orden === 'asc'
          ? a.unidades_vendidas - b.unidades_vendidas
          : b.unidades_vendidas - a.unidades_vendidas,
      )
      return jsonResponse(sorted)
    }
    if (path === '/api/v1/admin/reportes/auditoria') {
      const accion = (url.searchParams.get('accion') ?? '').trim().toLowerCase()
      const filtered = accion
        ? AUDITORIA.filter((item) => item.accion.toLowerCase().includes(accion))
        : AUDITORIA
      return jsonResponse(paginate(filtered, url))
    }
    return null
  },
}
