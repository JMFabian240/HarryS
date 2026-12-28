import type {
  AlertaStockItem,
  CategoriaAdminItem,
  InsumoAdminItem,
  MovimientoInventarioItem,
  ProductoAdminItem,
  ProductoInsumoVinculoItem,
} from '@/features/admin/api'
import {
  asRecord,
  errorResponse,
  jsonResponse,
  matchPath,
  nowIso,
  paginate,
  parseIntParam,
  type MockModule,
} from './helpers'

let nextCatId = 5
let nextProdId = 106
let nextInsumoId = 4
let nextMovId = 10

const categorias: CategoriaAdminItem[] = [
  { id: 1, nombre: 'Bebidas', orden: 1, activa: true },
  { id: 2, nombre: 'Snacks', orden: 2, activa: true },
  { id: 3, nombre: 'Comida del día', orden: 3, activa: true },
  { id: 4, nombre: 'Papelería', orden: 4, activa: true },
]

const productos: ProductoAdminItem[] = [
  {
    id: 101,
    categoria_id: 1,
    nombre: 'Café Americano 12 oz',
    descripcion: 'Café de olla recién hecho.',
    precio_centavos: 2200,
    costo_promedio_centavos: 950,
    stock_fisico: 20,
    stock_reservado: 2,
    stock_libre: 18,
    stock_remate_fisico: 0,
    stock_remate_reservado: 0,
    es_del_dia: false,
    permite_pedidos_demanda: true,
    tope_demanda_diario: 20,
    elegible_puntos: true,
    umbral_stock_bajo: 5,
    activo: true,
  },
  {
    id: 102,
    categoria_id: 1,
    nombre: 'Refresco de cola 600 ml',
    descripcion: 'Frío de vitrina.',
    precio_centavos: 2000,
    costo_promedio_centavos: 1150,
    stock_fisico: 12,
    stock_reservado: 0,
    stock_libre: 12,
    es_del_dia: false,
    permite_pedidos_demanda: false,
    elegible_puntos: true,
    umbral_stock_bajo: 6,
    activo: true,
  },
  {
    id: 103,
    categoria_id: 2,
    nombre: 'Papas naturales 45 g',
    descripcion: 'Bolsa individual crujiente.',
    precio_centavos: 1800,
    costo_promedio_centavos: 900,
    stock_fisico: 9,
    stock_reservado: 0,
    stock_libre: 9,
    stock_remate_fisico: 4,
    stock_remate_reservado: 0,
    es_del_dia: false,
    permite_pedidos_demanda: false,
    elegible_puntos: true,
    umbral_stock_bajo: 5,
    activo: true,
  },
  {
    id: 104,
    categoria_id: 3,
    nombre: 'Chilaquiles verdes con pollo',
    descripcion: 'Preparación del día.',
    precio_centavos: 4800,
    costo_promedio_centavos: 2400,
    stock_fisico: 6,
    stock_reservado: 0,
    stock_libre: 6,
    es_del_dia: true,
    permite_pedidos_demanda: true,
    tope_demanda_diario: 12,
    elegible_puntos: true,
    umbral_stock_bajo: 4,
    activo: true,
  },
]

const insumos: InsumoAdminItem[] = [
  {
    id: 1,
    nombre: 'Vaso desechable 12 oz',
    unidad: 'pz',
    es_consumible_menor: false,
    stock_fisico: 80,
    costo_promedio_centavos: 120,
    umbral_stock_bajo: 25,
    activo: true,
  },
  {
    id: 2,
    nombre: 'Servilleta de papel',
    unidad: 'pz',
    es_consumible_menor: true,
    stock_fisico: 18,
    costo_promedio_centavos: 15,
    umbral_stock_bajo: 30,
    activo: true,
  },
]

const vinculos = new Map<number, ProductoInsumoVinculoItem[]>([
  [
    101,
    [
      {
        insumo_id: 1,
        modo_consumo: 'EXACTO',
        cantidad_por_unidad: 1,
        rendimiento_estimado: null,
      },
    ],
  ],
])

const movimientos: MovimientoInventarioItem[] = [
  {
    id: 1,
    tipo: 'ENTRADA_PAQUETE',
    sub_stock: 'REGULAR',
    producto_id: 102,
    cantidad_delta: 12,
    costo_unitario_centavos: 1150,
    motivo: 'Surtido inicial (mock)',
    creado_en: nowIso(),
  },
  {
    id: 2,
    tipo: 'PREPARACION_DIA',
    sub_stock: 'REGULAR',
    producto_id: 104,
    cantidad_delta: 6,
    costo_unitario_centavos: 2400,
    motivo: 'Preparación matutina (mock)',
    creado_en: nowIso(),
  },
]

export const adminInventarioMock: MockModule = {
  name: 'admin-inventario',
  handle({ method, path, url, body }) {
    if (path === '/api/v1/admin/inventario/categorias') {
      if (method === 'GET') {
        return jsonResponse(categorias)
      }
      if (method === 'POST') {
        const p = asRecord(body)
        const item: CategoriaAdminItem = {
          id: nextCatId++,
          nombre: String(p.nombre ?? 'Nueva categoría'),
          orden: Number(p.orden ?? categorias.length + 1),
          activa: true,
        }
        categorias.push(item)
        return jsonResponse(item, 201)
      }
    }

    const catParams = matchPath(path, '/api/v1/admin/inventario/categorias/:id')
    if (catParams && method === 'PATCH') {
      const id = parseIntParam(catParams.id)
      const cat = categorias.find((c) => c.id === id)
      if (!cat) {
        return errorResponse(404, 'NO_ENCONTRADO', 'Categoría no encontrada.')
      }
      const p = asRecord(body)
      if (typeof p.nombre === 'string') cat.nombre = p.nombre
      if (typeof p.orden === 'number') cat.orden = p.orden
      if (typeof p.activa === 'boolean') cat.activa = p.activa
      return jsonResponse(cat)
    }

    if (path === '/api/v1/admin/inventario/productos') {
      if (method === 'GET') {
        const catId = parseIntParam(url.searchParams.get('categoria_id') ?? undefined)
        const soloActivos = url.searchParams.get('solo_activos')
        const filtered = productos.filter((prod) => {
          if (catId !== null && prod.categoria_id !== catId) return false
          if (soloActivos === 'true' && !prod.activo) return false
          return true
        })
        return jsonResponse(paginate(filtered, url))
      }
      if (method === 'POST') {
        const p = asRecord(body)
        const item: ProductoAdminItem = {
          id: nextProdId++,
          categoria_id: Number(p.categoria_id ?? 1),
          nombre: String(p.nombre ?? 'Nuevo producto'),
          descripcion: typeof p.descripcion === 'string' ? p.descripcion : null,
          precio_centavos: Number(p.precio_centavos ?? 1000),
          costo_promedio_centavos: 0,
          stock_fisico: 0,
          stock_reservado: 0,
          stock_libre: 0,
          es_del_dia: Boolean(p.es_del_dia),
          permite_pedidos_demanda: Boolean(p.permite_pedidos_demanda),
          tope_demanda_diario:
            typeof p.tope_demanda_diario === 'number' ? p.tope_demanda_diario : null,
          elegible_puntos: Boolean(p.elegible_puntos),
          umbral_stock_bajo: Number(p.umbral_stock_bajo ?? 5),
          activo: true,
        }
        productos.push(item)
        return jsonResponse(item, 201)
      }
    }

    const prodParams = matchPath(path, '/api/v1/admin/inventario/productos/:id')
    if (prodParams && method === 'PATCH') {
      const id = parseIntParam(prodParams.id)
      const prod = productos.find((item) => item.id === id)
      if (!prod) {
        return errorResponse(404, 'NO_ENCONTRADO', 'Producto no encontrado.')
      }
      const p = asRecord(body)
      if (typeof p.categoria_id === 'number') prod.categoria_id = p.categoria_id
      if (typeof p.nombre === 'string') prod.nombre = p.nombre
      if (typeof p.descripcion === 'string' || p.descripcion === null)
        prod.descripcion = p.descripcion
      if (typeof p.precio_centavos === 'number') prod.precio_centavos = p.precio_centavos
      if (typeof p.es_del_dia === 'boolean') prod.es_del_dia = p.es_del_dia
      if (typeof p.permite_pedidos_demanda === 'boolean') {
        prod.permite_pedidos_demanda = p.permite_pedidos_demanda
      }
      if (typeof p.tope_demanda_diario === 'number' || p.tope_demanda_diario === null) {
        prod.tope_demanda_diario = p.tope_demanda_diario
      }
      if (typeof p.elegible_puntos === 'boolean') prod.elegible_puntos = p.elegible_puntos
      if (typeof p.umbral_stock_bajo === 'number') prod.umbral_stock_bajo = p.umbral_stock_bajo
      if (typeof p.activo === 'boolean') prod.activo = p.activo
      return jsonResponse(prod)
    }

    const imgParams = matchPath(path, '/api/v1/admin/inventario/productos/:id/imagen')
    if (imgParams && method === 'PUT') {
      const id = parseIntParam(imgParams.id) ?? 0
      return jsonResponse({ imagen_url: `/media/mock-producto-${id}.webp` })
    }

    const vincParams = matchPath(path, '/api/v1/admin/inventario/productos/:id/insumos')
    if (vincParams) {
      const id = parseIntParam(vincParams.id) ?? 0
      if (method === 'GET') {
        return jsonResponse(vinculos.get(id) ?? [])
      }
      if (method === 'PUT') {
        if (Array.isArray(body)) {
          vinculos.set(id, body as ProductoInsumoVinculoItem[])
        }
        return jsonResponse({ message: 'Vínculos actualizados (mock).' })
      }
    }

    if (path === '/api/v1/admin/inventario/insumos') {
      if (method === 'GET') {
        return jsonResponse(insumos)
      }
      if (method === 'POST') {
        const p = asRecord(body)
        const item: InsumoAdminItem = {
          id: nextInsumoId++,
          nombre: String(p.nombre ?? 'Nuevo insumo'),
          unidad: String(p.unidad ?? 'pz'),
          es_consumible_menor: Boolean(p.es_consumible_menor),
          stock_fisico: 0,
          costo_promedio_centavos: 0,
          umbral_stock_bajo: Number(p.umbral_stock_bajo ?? 10),
          activo: true,
        }
        insumos.push(item)
        return jsonResponse(item, 201)
      }
    }

    const insParams = matchPath(path, '/api/v1/admin/inventario/insumos/:id')
    if (insParams && method === 'PATCH') {
      const id = parseIntParam(insParams.id)
      const ins = insumos.find((item) => item.id === id)
      if (!ins) {
        return errorResponse(404, 'NO_ENCONTRADO', 'Insumo no encontrado.')
      }
      const p = asRecord(body)
      if (typeof p.nombre === 'string') ins.nombre = p.nombre
      if (typeof p.unidad === 'string') ins.unidad = p.unidad
      if (typeof p.es_consumible_menor === 'boolean')
        ins.es_consumible_menor = p.es_consumible_menor
      if (typeof p.umbral_stock_bajo === 'number') ins.umbral_stock_bajo = p.umbral_stock_bajo
      if (typeof p.activo === 'boolean') ins.activo = p.activo
      return jsonResponse(ins)
    }

    if (method === 'POST' && path === '/api/v1/admin/inventario/entradas') {
      return jsonResponse({ message: 'Entrada de surtido registrada (mock).' }, 201)
    }

    if (method === 'POST' && path === '/api/v1/admin/inventario/preparaciones') {
      const p = asRecord(body)
      const productoId = Number(p.producto_id ?? 104)
      const cantidad = Number(p.cantidad ?? 1)
      const prod = productos.find((item) => item.id === productoId)
      if (prod) {
        prod.stock_fisico += cantidad
        prod.stock_libre = Math.max(0, prod.stock_fisico - prod.stock_reservado)
      }
      return jsonResponse({
        producto_id: productoId,
        stock_fisico: prod?.stock_fisico ?? cantidad,
        costo_promedio_centavos: prod?.costo_promedio_centavos ?? 0,
        costo_sugerido_centavos: prod?.costo_promedio_centavos ?? 0,
        reservadas_bajo_demanda: 0,
        advertencias_insumos: [],
      })
    }

    if (method === 'POST' && path === '/api/v1/admin/inventario/ajustes') {
      const movId = nextMovId++
      movimientos.unshift({
        id: movId,
        tipo: 'AJUSTE_FISICO',
        sub_stock: 'REGULAR',
        cantidad_delta: 0,
        costo_unitario_centavos: 0,
        motivo: String(asRecord(body).motivo ?? 'Ajuste físico (mock)'),
        creado_en: nowIso(),
      })
      return jsonResponse({ movimiento_id: movId, advertencias: [] })
    }

    if (method === 'POST' && path === '/api/v1/admin/inventario/bajas') {
      const p = asRecord(body)
      const mov: MovimientoInventarioItem = {
        id: nextMovId++,
        tipo: p.tipo === 'BAJA_AUTOCONSUMO' ? 'BAJA_AUTOCONSUMO' : 'BAJA_MERMA',
        sub_stock: p.insumo_id ? 'INSUMO' : 'REGULAR',
        producto_id: typeof p.producto_id === 'number' ? p.producto_id : null,
        insumo_id: typeof p.insumo_id === 'number' ? p.insumo_id : null,
        cantidad_delta: -Math.abs(Number(p.cantidad ?? 1)),
        costo_unitario_centavos: 0,
        motivo: String(p.motivo ?? 'Baja (mock)'),
        creado_en: nowIso(),
      }
      movimientos.unshift(mov)
      return jsonResponse(mov, 201)
    }

    if (method === 'GET' && path === '/api/v1/admin/inventario/alertas-stock') {
      const alertas: AlertaStockItem[] = []
      for (const prod of productos) {
        if (prod.activo && prod.stock_libre <= prod.umbral_stock_bajo) {
          alertas.push({
            entidad: 'PRODUCTO',
            id: prod.id,
            nombre: prod.nombre,
            stock_actual: prod.stock_libre,
            umbral_stock_bajo: prod.umbral_stock_bajo,
          })
        }
      }
      for (const ins of insumos) {
        if (ins.activo && ins.stock_fisico <= ins.umbral_stock_bajo) {
          alertas.push({
            entidad: 'INSUMO',
            id: ins.id,
            nombre: ins.nombre,
            stock_actual: ins.stock_fisico,
            umbral_stock_bajo: ins.umbral_stock_bajo,
          })
        }
      }
      return jsonResponse(alertas)
    }

    if (method === 'GET' && path === '/api/v1/admin/inventario/movimientos') {
      const tipo = url.searchParams.get('tipo')
      const filtered = tipo ? movimientos.filter((m) => m.tipo === tipo) : movimientos
      return jsonResponse(paginate(filtered, url))
    }

    return null
  },
}
