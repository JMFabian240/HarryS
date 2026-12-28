import type { AgendaAdminResponse, DiaHorarioAdminConfig } from '@/features/admin/api'
import { asRecord, jsonResponse, type MockModule } from './helpers'

let agenda: AgendaAdminResponse = {
  estado_actual: 'Abierta',
  pausa_emergencia_activa: false,
  pausa_motivo: null,
  excepcion_viernes_activa: false,
  dias: [
    {
      dia_semana: 1,
      activo: true,
      hora_apertura: '08:00',
      hora_cierre: '18:00',
      ventanas: [
        {
          id: 1,
          nombre: 'Mañana',
          hora_inicio: '09:00',
          hora_fin: '11:00',
          corte_minutos_previo: 15,
          cupo_maximo: 12,
          activa: true,
        },
        {
          id: 2,
          nombre: 'Tarde',
          hora_inicio: '13:00',
          hora_fin: '15:00',
          corte_minutos_previo: 15,
          cupo_maximo: 10,
          activa: true,
        },
      ],
    },
    { dia_semana: 2, activo: true, hora_apertura: '08:00', hora_cierre: '18:00', ventanas: [] },
    { dia_semana: 3, activo: true, hora_apertura: '08:00', hora_cierre: '18:00', ventanas: [] },
    { dia_semana: 4, activo: true, hora_apertura: '08:00', hora_cierre: '18:00', ventanas: [] },
    { dia_semana: 5, activo: true, hora_apertura: '08:00', hora_cierre: '16:00', ventanas: [] },
  ],
}

export const adminHorariosMock: MockModule = {
  name: 'admin-horarios',
  handle({ method, path, body }) {
    if (method === 'GET' && path === '/api/v1/admin/horarios') {
      return jsonResponse(agenda)
    }
    if (method === 'PUT' && path === '/api/v1/admin/horarios/semana') {
      const p = asRecord(body)
      agenda = {
        ...agenda,
        excepcion_viernes_activa: Boolean(p.excepcion_viernes_activa),
        dias: Array.isArray(p.dias) ? (p.dias as DiaHorarioAdminConfig[]) : agenda.dias,
      }
      return jsonResponse({ message: 'Horarios semanales actualizados (mock).' })
    }
    return null
  },
}
