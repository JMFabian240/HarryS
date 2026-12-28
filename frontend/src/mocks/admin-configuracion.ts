import type { ConfiguracionSistemaDto } from '@/features/admin/api'
import { asRecord, jsonResponse, type MockModule } from './helpers'

const DEFAULT_CONFIG: ConfiguracionSistemaDto = {
  punto_fijo: 'Edificio B, planta baja (junto a la cafetería)',
  banco: 'BBVA México (Mock)',
  titular: 'Harry´S Tienda Estudiantil',
  clabe_o_cuenta: '012180001234567890',
  referencia_instruccion: 'Incluye tu código corto de orden.',
  corte_minutos_default: 15,
  limite_cancelacion_min: 30,
  gracia_cancelacion_min: 5,
  expiracion_ventana_min: 15,
  expiracion_horas: 2,
  depuracion_cuentas_horas: 48,
  excepcion_viernes_activa: false,
  max_unidades_por_producto_app: 5,
  max_ordenes_activas_cliente: 3,
  max_canjes_activos_cliente: 2,
  max_dias_reprogramacion: 3,
  limite_strikes: 3,
  meta_rehabilitacion_strikes: 5,
  fiado_general_activo: true,
  limite_fiado_general_centavos: 15000,
  tasa_centavos_por_punto: 1000,
  depuracion_correos_dias: 30,
}

let currentConfig: ConfiguracionSistemaDto = { ...DEFAULT_CONFIG }

export const adminConfiguracionMock: MockModule = {
  name: 'admin-configuracion',
  handle({ method, path, body }) {
    if (method === 'GET' && path === '/api/v1/admin/configuracion') {
      return jsonResponse(currentConfig)
    }
    if (method === 'PATCH' && path === '/api/v1/admin/configuracion') {
      currentConfig = { ...currentConfig, ...(asRecord(body) as Partial<ConfiguracionSistemaDto>) }
      return jsonResponse(currentConfig)
    }
    if (method === 'POST' && path === '/api/v1/admin/configuracion/restablecer') {
      currentConfig = { ...DEFAULT_CONFIG }
      return jsonResponse(currentConfig)
    }
    return null
  },
}
