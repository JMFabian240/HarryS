import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { resetCsrfCache } from '@/shared/api/client'
import type { CatalogoResponse, EstadoTiendaResponse, PerfilResponse } from '@/shared/api/types'
import { useAuthStore } from '@/shared/stores/auth'
import { useCatalogoStore } from '@/shared/stores/catalogo'

function jsonResponse(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'content-type': 'application/json' },
  })
}

const samplePerfil: PerfilResponse = {
  usuario: {
    id: 1,
    username: 'harrys_admin',
    nombre: 'Admin Harrys',
    rol: 'ADMIN',
    correo_verificado: true,
    totp_activo: true,
  },
  email: 'admin@harrys.edu.mx',
  telefono: '5512345678',
  strikes_compras: 0,
  strikes_apartados_pedidos: 0,
  bloqueo_compras: false,
  bloqueo_apartados_pedidos: false,
  fiado_activo: false,
  limite_fiado_centavos: 0,
  adeudo_fiado_centavos: 0,
  puntos_actuales: 120,
}

const sampleCatalogo: CatalogoResponse = {
  actualizado_en: '2026-03-10T18:30:00Z',
  categorias: [{ id: 1, nombre: 'Bebidas', orden: 1 }],
  productos: [
    {
      id: 10,
      categoria_id: 1,
      nombre: 'Café Americano',
      precio_centavos: 2500,
      stock_regular_libre: 8,
      elegible_puntos: true,
    },
  ],
}

const sampleEstado: EstadoTiendaResponse = {
  estado: 'Abierta',
  punto_fijo: 'Explanada Edificio B',
  pausa_activa: false,
  dia_inhabil: false,
  excepcion_viernes_activa: false,
  actualizado_en: '2026-03-10T18:30:00Z',
  horarios: [],
}

describe('auth store', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    resetCsrfCache()
  })

  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('loads profile and sets admin getters', async () => {
    vi.spyOn(globalThis, 'fetch').mockResolvedValueOnce(jsonResponse(samplePerfil))

    const store = useAuthStore()
    const result = await store.cargarPerfil()

    expect(result?.usuario.username).toBe('harrys_admin')
    expect(store.estaAutenticado).toBe(true)
    expect(store.esAdmin).toBe(true)
    expect(store.inicializado).toBe(true)
  })

  it('clears session on 401 when loading profile', async () => {
    vi.spyOn(globalThis, 'fetch').mockResolvedValueOnce(
      jsonResponse(
        { code: 'NO_AUTENTICADO', message: 'Sesión expirada.', details: null },
        401,
      ),
    )

    const store = useAuthStore()
    const result = await store.cargarPerfil()

    expect(result).toBeNull()
    expect(store.estaAutenticado).toBe(false)
    expect(store.esAdmin).toBe(false)
    expect(store.inicializado).toBe(true)
  })

  it('logs out, clears user state and resets CSRF cache', async () => {
    const fetchMock = vi
      .spyOn(globalThis, 'fetch')
      .mockResolvedValueOnce(jsonResponse({ token: 'csrf-1' }))
      .mockResolvedValueOnce(new Response(null, { status: 204 }))

    const store = useAuthStore()
    store.establecerUsuario(samplePerfil.usuario, { requiereCambioPassword: true, requiereTotp: true })
    await store.cerrarSesion()

    expect(fetchMock).toHaveBeenCalledTimes(2)
    expect(store.usuario).toBeNull()
    expect(store.requiereCambioPassword).toBe(false)
    expect(store.requiereTotp).toBe(false)
  })
})

describe('catalogo store', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
  })

  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('loads catalogo with optional filters', async () => {
    const fetchMock = vi
      .spyOn(globalThis, 'fetch')
      .mockResolvedValueOnce(jsonResponse(sampleCatalogo))

    const store = useCatalogoStore()
    await store.cargarCatalogo({ categoriaId: 1, soloRemate: true })

    expect(fetchMock.mock.calls[0]?.[0]).toBe('/api/v1/catalogo?categoria_id=1&solo_remate=true')
    expect(store.categorias).toHaveLength(1)
    expect(store.productos).toHaveLength(1)
    expect(store.actualizadoEn).toBe('2026-03-10T18:30:00Z')
    expect(store.error).toBeNull()
  })

  it('preserves cached data and records error on failure', async () => {
    vi.spyOn(globalThis, 'fetch')
      .mockResolvedValueOnce(jsonResponse(sampleCatalogo))
      .mockResolvedValueOnce(
        jsonResponse({ code: 'OFFLINE', message: 'Sin conexión.', details: null }, 503),
      )

    const store = useCatalogoStore()
    await store.cargarCatalogo()
    const failed = await store.cargarCatalogo()

    expect(failed).toBeNull()
    expect(store.productos).toHaveLength(1)
    expect(store.error).toBe('Sin conexión.')
  })

  it('loads estado tienda', async () => {
    vi.spyOn(globalThis, 'fetch').mockResolvedValueOnce(jsonResponse(sampleEstado))

    const store = useCatalogoStore()
    await store.cargarEstadoTienda()

    expect(store.estadoTienda?.estado).toBe('Abierta')
    expect(store.estadoTienda?.punto_fijo).toBe('Explanada Edificio B')
  })
})
