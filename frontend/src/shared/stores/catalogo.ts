import { defineStore } from 'pinia'
import { apiRequest } from '@/shared/api/client'
import type {
  CatalogoResponse,
  CategoriaPublica,
  EstadoTiendaResponse,
  ProductoPublico,
} from '@/shared/api/types'

export interface CargarCatalogoParams {
  categoriaId?: number
  soloRemate?: boolean
}

let catalogoRequestSeq = 0
let estadoRequestSeq = 0
let catalogoController: AbortController | null = null
let estadoController: AbortController | null = null

export const useCatalogoStore = defineStore('catalogo', {
  state: () => ({
    categorias: [] as CategoriaPublica[],
    productos: [] as ProductoPublico[],
    estadoTienda: null as EstadoTiendaResponse | null,
    actualizadoEn: null as string | null,
    cargando: false,
    errorCatalogo: null as string | null,
    errorEstadoTienda: null as string | null,
  }),
  getters: {
    error: (state): string | null => state.errorCatalogo ?? state.errorEstadoTienda,
  },
  actions: {
    async cargarCatalogo(params: CargarCatalogoParams = {}): Promise<CatalogoResponse | null> {
      catalogoController?.abort()
      const controller = new AbortController()
      catalogoController = controller
      const seq = ++catalogoRequestSeq

      this.cargando = true
      this.errorCatalogo = null
      const search = new URLSearchParams()
      if (params.categoriaId !== undefined) {
        search.set('categoria_id', String(params.categoriaId))
      }
      if (params.soloRemate) {
        search.set('solo_remate', 'true')
      }
      const query = search.toString()
      const path = query ? `/api/v1/catalogo?${query}` : '/api/v1/catalogo'

      try {
        const data = await apiRequest<CatalogoResponse>(path, { signal: controller.signal })
        if (seq !== catalogoRequestSeq) {
          return null
        }
        this.categorias = data.categorias
        this.productos = data.productos
        this.actualizadoEn = data.actualizado_en
        return data
      } catch (error) {
        if (error instanceof DOMException && error.name === 'AbortError') {
          return null
        }
        if (seq !== catalogoRequestSeq) {
          return null
        }
        this.errorCatalogo =
          error instanceof Error ? error.message : 'No se pudo cargar el catálogo de productos.'
        return null
      } finally {
        if (seq === catalogoRequestSeq) {
          this.cargando = false
          catalogoController = null
        }
      }
    },

    async cargarEstadoTienda(): Promise<EstadoTiendaResponse | null> {
      estadoController?.abort()
      const controller = new AbortController()
      estadoController = controller
      const seq = ++estadoRequestSeq

      this.errorEstadoTienda = null
      try {
        const data = await apiRequest<EstadoTiendaResponse>('/api/v1/catalogo/estado-tienda', {
          signal: controller.signal,
        })
        if (seq !== estadoRequestSeq) {
          return null
        }
        this.estadoTienda = data
        return data
      } catch (error) {
        if (error instanceof DOMException && error.name === 'AbortError') {
          return null
        }
        if (seq !== estadoRequestSeq) {
          return null
        }
        this.errorEstadoTienda =
          error instanceof Error ? error.message : 'No se pudo consultar el estado de la tienda.'
        return null
      } finally {
        if (seq === estadoRequestSeq) {
          estadoController = null
        }
      }
    },
  },
})
