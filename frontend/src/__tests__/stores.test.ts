import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { apiRequest, resetCsrfCache } from '@/shared/api/client'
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
        { code: 'SESION_REQUERIDA', message: 'Sesión expirada.', details: null },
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

  it('preserves restricted flags on 403 CAMBIO_PASSWORD_REQUERIDO and TOTP_REQUERIDO', async () => {
    vi.spyOn(globalThis, 'fetch')
      .mockResolvedValueOnce(
        jsonResponse(
          { code: 'CAMBIO_PASSWORD_REQUERIDO', message: 'Debes cambiar tu contraseña.', details: null },
          403,
        ),
      )
      .mockResolvedValueOnce(
        jsonResponse(
          { code: 'TOTP_REQUERIDO', message: 'Debes activar TOTP.', details: null },
          403,
        ),
      )

    const store = useAuthStore()
    const r1 = await store.cargarPerfil()
    expect(r1).toBeNull()
    expect(store.requiereCambioPassword).toBe(true)
    expect(store.inicializado).toBe(true)

    const r2 = await store.cargarPerfil()
    expect(r2).toBeNull()
    expect(store.requiereTotp).toBe(true)
    expect(store.requiereCambioPassword).toBe(false)
    expect(store.puedeCerrarSesion).toBe(true)
    expect(store.inicializado).toBe(true)

    vi.spyOn(globalThis, 'fetch').mockResolvedValueOnce(
      jsonResponse(
        { code: 'CAMBIO_PASSWORD_REQUERIDO', message: 'Debes cambiar tu contraseña.', details: null },
        403,
      ),
    )
    const r3 = await store.cargarPerfil()
    expect(r3).toBeNull()
    expect(store.requiereCambioPassword).toBe(true)
    expect(store.requiereTotp).toBe(false)
  })

  it('resets CSRF cache when cargarPerfil 200 changes usuario.id (PR7-R2-W1)', async () => {
    const fetchMock = vi
      .spyOn(globalThis, 'fetch')
      .mockResolvedValueOnce(jsonResponse({ token: 'csrf-user-1' }))
      .mockResolvedValueOnce(new Response(null, { status: 204 }))
      .mockResolvedValueOnce(jsonResponse(samplePerfil))
      .mockResolvedValueOnce(jsonResponse({ token: 'csrf-user-2' }))
      .mockResolvedValueOnce(new Response(null, { status: 204 }))

    await apiRequest<void>('/api/v1/auth/logout', { method: 'POST' })

    const store = useAuthStore()
    await store.cargarPerfil()
    await apiRequest<void>('/api/v1/auth/logout', { method: 'POST' })

    expect(fetchMock).toHaveBeenCalledTimes(5)
    const headers = new Headers((fetchMock.mock.calls[4]?.[1] as RequestInit).headers)
    expect(headers.get('X-CSRF-TOKEN')).toBe('csrf-user-2')
  })

  it('keeps inicializado = false on transient 503 so retries work', async () => {
    vi.spyOn(globalThis, 'fetch').mockResolvedValueOnce(
      jsonResponse(
        { code: 'SERVICIO_NO_DISPONIBLE', message: 'Sin DB.', details: null },
        503,
      ),
    )

    const store = useAuthStore()
    await expect(store.cargarPerfil()).rejects.toMatchObject({ status: 503 })
    expect(store.inicializado).toBe(false)
  })

  it('resets CSRF cache on establecerUsuario and limpiarSesion', async () => {
    const fetchMock = vi
      .spyOn(globalThis, 'fetch')
      .mockResolvedValueOnce(jsonResponse({ token: 'csrf-old' }))
      .mockResolvedValueOnce(new Response(null, { status: 204 }))
      .mockResolvedValueOnce(jsonResponse({ token: 'csrf-new' }))
      .mockResolvedValueOnce(new Response(null, { status: 204 }))
      .mockResolvedValueOnce(jsonResponse({ token: 'csrf-after-clear' }))
      .mockResolvedValueOnce(new Response(null, { status: 204 }))

    await apiRequest<void>('/api/v1/auth/logout', { method: 'POST' })

    const store = useAuthStore()
    store.establecerUsuario(samplePerfil.usuario)
    await apiRequest<void>('/api/v1/auth/logout', { method: 'POST' })

    store.limpiarSesion()
    await apiRequest<void>('/api/v1/auth/logout', { method: 'POST' })

    expect(fetchMock).toHaveBeenCalledTimes(6)
    const secondHeaders = new Headers((fetchMock.mock.calls[3]?.[1] as RequestInit).headers)
    const thirdHeaders = new Headers((fetchMock.mock.calls[5]?.[1] as RequestInit).headers)
    expect(secondHeaders.get('X-CSRF-TOKEN')).toBe('csrf-new')
    expect(thirdHeaders.get('X-CSRF-TOKEN')).toBe('csrf-after-clear')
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
    expect(store.errorCatalogo).toBeNull()
    expect(store.error).toBeNull()
  })

  it('separates errorCatalogo and errorEstadoTienda and preserves cached data', async () => {
    vi.spyOn(globalThis, 'fetch')
      .mockResolvedValueOnce(jsonResponse(sampleCatalogo))
      .mockResolvedValueOnce(
        jsonResponse({ code: 'OFFLINE', message: 'Sin conexión.', details: null }, 503),
      )
      .mockResolvedValueOnce(jsonResponse(sampleEstado))

    const store = useCatalogoStore()
    await store.cargarCatalogo()
    const failed = await store.cargarCatalogo()
    await store.cargarEstadoTienda()

    expect(failed).toBeNull()
    expect(store.productos).toHaveLength(1)
    expect(store.errorCatalogo).toBe('Sin conexión.')
    expect(store.errorEstadoTienda).toBeNull()
    expect(store.error).toBe('Sin conexión.')
  })

  it('discards out-of-order catalogo responses', async () => {
    let resolveSlow!: (res: Response) => void
    const slowPromise = new Promise<Response>((resolve) => {
      resolveSlow = resolve
    })

    const newerCatalogo: CatalogoResponse = {
      actualizado_en: '2026-03-10T19:00:00Z',
      categorias: [],
      productos: [
        {
          id: 99,
          categoria_id: 1,
          nombre: 'Más Reciente',
          precio_centavos: 1500,
          stock_regular_libre: 5,
          elegible_puntos: false,
        },
      ],
    }

    vi.spyOn(globalThis, 'fetch')
      .mockReturnValueOnce(slowPromise)
      .mockResolvedValueOnce(jsonResponse(newerCatalogo))

    const store = useCatalogoStore()
    const p1 = store.cargarCatalogo({ categoriaId: 1 })
    const p2 = store.cargarCatalogo({ categoriaId: 2 })
    await p2
    resolveSlow(jsonResponse(sampleCatalogo))
    await p1

    expect(store.productos[0]?.id).toBe(99)
  })

  it('loads estado tienda', async () => {
    vi.spyOn(globalThis, 'fetch').mockResolvedValueOnce(jsonResponse(sampleEstado))

    const store = useCatalogoStore()
    await store.cargarEstadoTienda()

    expect(store.estadoTienda?.estado).toBe('Abierta')
    expect(store.estadoTienda?.punto_fijo).toBe('Explanada Edificio B')
  })
})
