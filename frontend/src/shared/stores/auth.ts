import { defineStore } from 'pinia'
import { ApiError, apiRequest, resetCsrfCache } from '@/shared/api/client'
import type { PerfilResponse, UsuarioSesion } from '@/shared/api/types'

interface EstablecerUsuarioOpciones {
  requiereCambioPassword?: boolean
  requiereTotp?: boolean
}

export const useAuthStore = defineStore('auth', {
  state: () => ({
    usuario: null as UsuarioSesion | null,
    cargando: false,
    inicializado: false,
    requiereCambioPassword: false,
    requiereTotp: false,
  }),
  getters: {
    estaAutenticado: (state): boolean => state.usuario !== null,
    esAdmin: (state): boolean => state.usuario?.rol === 'ADMIN',
    tieneSesionRestringida: (state): boolean =>
      state.requiereCambioPassword || state.requiereTotp,
    puedeCerrarSesion: (state): boolean =>
      state.usuario !== null || state.requiereCambioPassword || state.requiereTotp,
  },
  actions: {
    async cargarPerfil(): Promise<PerfilResponse | null> {
      this.cargando = true
      try {
        const perfil = await apiRequest<PerfilResponse>('/api/v1/auth/perfil')
        if (this.usuario?.id !== perfil.usuario.id) {
          resetCsrfCache()
        }
        this.usuario = perfil.usuario
        this.requiereCambioPassword = false
        this.requiereTotp = false
        this.inicializado = true
        return perfil
      } catch (error) {
        if (error instanceof ApiError) {
          if (error.status === 401) {
            this.limpiarSesion()
            return null
          }
          if (error.status === 403 && error.code === 'CAMBIO_PASSWORD_REQUERIDO') {
            this.requiereCambioPassword = true
            this.requiereTotp = false
            this.inicializado = true
            return null
          }
          if (error.status === 403 && error.code === 'TOTP_REQUERIDO') {
            this.requiereTotp = true
            this.requiereCambioPassword = false
            this.inicializado = true
            return null
          }
        }
        throw error
      } finally {
        this.cargando = false
      }
    },

    async cerrarSesion(): Promise<void> {
      try {
        await apiRequest<void>('/api/v1/auth/logout', { method: 'POST' })
      } finally {
        this.limpiarSesion()
      }
    },

    establecerUsuario(
      usuario: UsuarioSesion | null,
      opciones: EstablecerUsuarioOpciones = {},
    ): void {
      resetCsrfCache()
      this.usuario = usuario
      this.inicializado = true
      this.requiereCambioPassword = opciones.requiereCambioPassword ?? false
      this.requiereTotp = opciones.requiereTotp ?? false
    },

    limpiarSesion(): void {
      resetCsrfCache()
      this.usuario = null
      this.requiereCambioPassword = false
      this.requiereTotp = false
      this.inicializado = true
    },
  },
})
