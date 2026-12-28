import type {
  CatalogoResponse,
  DatosBancariosResponse,
  EstadoTiendaResponse,
} from '@/shared/api/types'
import { jsonResponse, nowIso, type MockModule } from './helpers'

const CATEGORIAS = [
  { id: 1, nombre: 'Bebidas', orden: 1 },
  { id: 2, nombre: 'Snacks', orden: 2 },
  { id: 3, nombre: 'Comida del día', orden: 3 },
  { id: 4, nombre: 'Papelería', orden: 4 },
]

const PRODUCTOS = [
  {
    id: 101,
    categoria_id: 1,
    nombre: 'Café Americano 12 oz',
    descripcion: 'Café de olla recién hecho para sobrevivir al turno.',
    imagen_url: null,
    precio_centavos: 2200,
    stock_regular_libre: 18,
    elegible_puntos: true,
    remate: null,
  },
  {
    id: 102,
    categoria_id: 1,
    nombre: 'Refresco de cola 600 ml',
    descripcion: 'Frío de vitrina.',
    imagen_url: null,
    precio_centavos: 2000,
    stock_regular_libre: 12,
    elegible_puntos: true,
    remate: null,
  },
  {
    id: 103,
    categoria_id: 2,
    nombre: 'Papas naturales 45 g',
    descripcion: 'Bolsa individual crujiente.',
    imagen_url: null,
    precio_centavos: 1800,
    stock_regular_libre: 9,
    elegible_puntos: true,
    remate: {
      precio_remate_centavos: 1200,
      stock_remate_libre: 4,
      promo_tipo: 'NX1' as const,
      promo_cantidad: 2,
      promo_precio_total_centavos: 2000,
    },
  },
  {
    id: 104,
    categoria_id: 3,
    nombre: 'Chilaquiles verdes con pollo',
    descripcion: 'Preparación del día con crema y queso.',
    imagen_url: null,
    precio_centavos: 4800,
    stock_regular_libre: 6,
    elegible_puntos: true,
    remate: null,
  },
  {
    id: 105,
    categoria_id: 4,
    nombre: 'Pluma azul punto fino',
    descripcion: 'Tinta de secado rápido.',
    imagen_url: null,
    precio_centavos: 900,
    stock_regular_libre: 0,
    elegible_puntos: false,
    remate: null,
  },
]

const ESTADO_TIENDA: EstadoTiendaResponse = {
  estado: 'Abierta',
  punto_fijo: 'Edificio B, planta baja (junto a la cafetería)',
  pausa_activa: false,
  dia_inhabil: false,
  excepcion_viernes_activa: false,
  actualizado_en: nowIso(),
  horarios: [
    {
      dia_semana: 1,
      activo: true,
      hora_apertura: '08:00',
      hora_cierre: '18:00',
      ventanas: [
        {
          id: 1,
          dia_semana: 1,
          nombre: 'Mañana',
          hora_inicio: '09:00',
          hora_fin: '11:00',
          hora_corte: '08:45',
          cupo_restante: 8,
          disponible: true,
        },
        {
          id: 2,
          dia_semana: 1,
          nombre: 'Tarde',
          hora_inicio: '13:00',
          hora_fin: '15:00',
          hora_corte: '12:45',
          cupo_restante: 5,
          disponible: true,
        },
      ],
    },
    { dia_semana: 2, activo: true, hora_apertura: '08:00', hora_cierre: '18:00', ventanas: [] },
    { dia_semana: 3, activo: true, hora_apertura: '08:00', hora_cierre: '18:00', ventanas: [] },
    { dia_semana: 4, activo: true, hora_apertura: '08:00', hora_cierre: '18:00', ventanas: [] },
    { dia_semana: 5, activo: true, hora_apertura: '08:00', hora_cierre: '16:00', ventanas: [] },
  ],
}

const DATOS_BANCARIOS: DatosBancariosResponse = {
  banco: 'BBVA México (Mock)',
  titular: 'Harry´S Tienda Estudiantil',
  clabe_o_cuenta: '012180001234567890',
  referencia_instruccion: 'Incluye tu código corto de orden en el concepto.',
}

export const catalogoMock: MockModule = {
  name: 'catalogo',
  handle({ method, path, url }) {
    if (method !== 'GET') {
      return null
    }
    if (path === '/api/v1/catalogo') {
      const catParam = url.searchParams.get('categoria_id')
      const categoriaId = catParam ? Number.parseInt(catParam, 10) : null
      const soloRemate = url.searchParams.get('solo_remate') === 'true'
      const productos = PRODUCTOS.filter((p) => {
        if (
          categoriaId !== null &&
          Number.isFinite(categoriaId) &&
          p.categoria_id !== categoriaId
        ) {
          return false
        }
        if (soloRemate && p.remate === null) {
          return false
        }
        return true
      })
      const payload: CatalogoResponse = {
        actualizado_en: nowIso(),
        categorias: CATEGORIAS,
        productos,
      }
      return jsonResponse(payload)
    }
    if (path === '/api/v1/catalogo/estado-tienda') {
      return jsonResponse({ ...ESTADO_TIENDA, actualizado_en: nowIso() })
    }
    if (path === '/api/v1/catalogo/datos-bancarios') {
      return jsonResponse(DATOS_BANCARIOS)
    }
    return null
  },
}
