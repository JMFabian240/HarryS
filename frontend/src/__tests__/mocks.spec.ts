import { afterEach, describe, expect, it, vi } from 'vitest'
import { installMocks, uninstallMocks } from '@/mocks'

describe('mocks aislados', () => {
  afterEach(() => {
    uninstallMocks()
    vi.restoreAllMocks()
  })

  it('intercepta rutas de módulos activos y deja pasar las no activadas', async () => {
    const realFetch = vi.fn(
      async () =>
        new Response(JSON.stringify({ source: 'real' }), {
          status: 200,
          headers: { 'Content-Type': 'application/json' },
        }),
    )
    vi.stubGlobal('fetch', realFetch)

    installMocks('catalogo')

    const catalogoRes = await fetch('/api/v1/catalogo')
    expect(catalogoRes.status).toBe(200)
    const catalogoJson = (await catalogoRes.json()) as {
      categorias: unknown[]
      productos: unknown[]
    }
    expect(catalogoJson.categorias.length).toBeGreaterThan(0)
    expect(catalogoJson.productos.length).toBeGreaterThan(0)
    expect(realFetch).not.toHaveBeenCalled()

    const configRes = await fetch('/api/v1/admin/configuracion')
    const configJson = (await configRes.json()) as { source: string }
    expect(configJson.source).toBe('real')
    expect(realFetch).toHaveBeenCalledTimes(1)
  })

  it('restaura fetch al desinstalar los mocks', async () => {
    const realFetch = vi.fn(async () => new Response('ok', { status: 200 }))
    vi.stubGlobal('fetch', realFetch)

    installMocks('auth')
    uninstallMocks()

    const res = await fetch('/api/v1/auth/csrf')
    expect(await res.text()).toBe('ok')
    expect(realFetch).toHaveBeenCalledTimes(1)
  })

  it('permite login simulado como admin y cliente y logout', async () => {
    installMocks('auth')

    const loginRes = await fetch('/api/v1/auth/login', {
      method: 'POST',
      body: JSON.stringify({ identificador: 'admin' }),
    })
    const loginData = (await loginRes.json()) as { usuario: { rol: string } }
    expect(loginData.usuario.rol).toBe('ADMIN')

    const perfilRes = await fetch('/api/v1/auth/perfil')
    expect(perfilRes.status).toBe(200)

    const logoutRes = await fetch('/api/v1/auth/logout', { method: 'POST' })
    expect(logoutRes.status).toBe(204)

    const perfilAfter = await fetch('/api/v1/auth/perfil')
    expect(perfilAfter.status).toBe(401)
  })
})
