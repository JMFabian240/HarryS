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

export const useCatalogoStore = defineStore('catalogo', {
  state: () => ({
    categorias: [] as CategoriaPublica[],
    productos: [] as ProductoPublico[],
    estadoTienda: null as EstadoTiendaResponse | null,
    actualizadoEn: null as string | null,
    cargando: false,
    error: null as string | null,
  }),
  actions: {
    async cargarCatalogo(params: CargarCatalogoParams = {}): Promise<CatalogoResponse | null> {
      this.cargando = true
      this.error = null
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
        const data = await apiRequest<CatalogoResponse>(path)
        this.categorias = data.categorias
        this.productos = data.productos
        this.actualizadoEn = data.actualizado_en
        return data
      } catch (error) {
        this.error =
          error instanceof Error ? error.message : 'No se pudo cargar el catálogo de productos.'
        return null
      } finally {
        this.cargando = false
      }
    },

    async cargarEstadoTienda(): Promise<EstadoTiendaResponse | null> {
      this.error = null
      try {
        const data = await apiRequest<EstadoTiendaResponse>('/api/v1/catalogo/estado-tienda')
        this.estadoTienda = data
        return data
      } catch (error) {
        this.error =
          error instanceof Error ? error.message : 'No se pudo consultar el estado de la tienda.'
        return null
      }
    },
  },
})
