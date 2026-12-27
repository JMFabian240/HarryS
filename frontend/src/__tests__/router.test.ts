import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import { ApiError } from '@/shared/api/client'
import { createAppRouter, sanitizeRedirectPath } from '@/app/router'
import { useAuthStore } from '@/shared/stores/auth'

describe('router guards', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
  })

  it('sanitizes redirect paths against open redirects and ASCII controls (PS-48)', () => {
    expect(sanitizeRedirectPath('/cuenta?tab=1')).toBe('/cuenta?tab=1')
    expect(sanitizeRedirectPath('//evil.com')).toBe('/')
    expect(sanitizeRedirectPath('https://evil.com')).toBe('/')
    expect(sanitizeRedirectPath('/\\evil.com')).toBe('/')
    expect(sanitizeRedirectPath('/\t/evil.com')).toBe('/')
    expect(sanitizeRedirectPath('/\n/evil.com')).toBe('/')
    expect(sanitizeRedirectPath('/cuenta\r\n')).toBe('/')
    expect(sanitizeRedirectPath('')).toBe('/')
  })

  it('redirects unauthenticated users from /cuenta to /login', async () => {
    const authStore = useAuthStore()
    authStore.limpiarSesion()

    const router = createAppRouter(createMemoryHistory())
    await router.push('/cuenta')
    await router.isReady()

    expect(router.currentRoute.value.name).toBe('login')
    expect(router.currentRoute.value.query.redirect).toBe('/cuenta')
  })

  it('loads profile once when auth store is uninitialized on protected route', async () => {
    const authStore = useAuthStore()
    const spy = vi.spyOn(authStore, 'cargarPerfil').mockImplementation(async () => {
      authStore.establecerUsuario({
        id: 2,
        username: 'estudiante',
        rol: 'CLIENTE',
        correo_verificado: true,
        totp_activo: false,
      })
      return null
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/cuenta')
    await router.isReady()

    expect(spy).toHaveBeenCalledTimes(1)
    expect(router.currentRoute.value.name).toBe('cuenta')
  })

  it('redirects restricted requiereTotp session to verificar-2fa (PS-39)', async () => {
    const authStore = useAuthStore()
    authStore.establecerUsuario(
      {
        id: 1,
        username: 'admin_arranque',
        rol: 'ADMIN',
        correo_verificado: true,
        totp_activo: false,
      },
      { requiereTotp: true, requiereCambioPassword: true },
    )

    const router = createAppRouter(createMemoryHistory())
    await router.push('/admin/venta-directa')
    await router.isReady()

    expect(router.currentRoute.value.name).toBe('verificar-2fa')
  })

  it('redirects restricted requiereCambioPassword session away from /admin/* to /cuenta (PS-14)', async () => {
    const authStore = useAuthStore()
    authStore.establecerUsuario(
      {
        id: 1,
        username: 'admin_clave',
        rol: 'ADMIN',
        correo_verificado: true,
        totp_activo: true,
      },
      { requiereCambioPassword: true },
    )

    const router = createAppRouter(createMemoryHistory())
    await router.push('/admin/inventario')
    await router.isReady()

    expect(router.currentRoute.value.name).toBe('cuenta')
  })

  it('allows restricted 403 CAMBIO_PASSWORD_REQUERIDO session (usuario=null) to stay on /cuenta (PR7-R2-C1)', async () => {
    const authStore = useAuthStore()
    vi.spyOn(authStore, 'cargarPerfil').mockImplementationOnce(async () => {
      authStore.usuario = null
      authStore.requiereCambioPassword = true
      authStore.requiereTotp = false
      authStore.inicializado = true
      return null
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/admin/inventario')
    await router.isReady()

    expect(router.currentRoute.value.name).toBe('cuenta')
    expect(router.currentRoute.value.path).toBe('/cuenta')
  })

  it('allows restricted 403 TOTP_REQUERIDO session (usuario=null) to reach /verificar-2fa (PR7-R2-C1)', async () => {
    const authStore = useAuthStore()
    vi.spyOn(authStore, 'cargarPerfil').mockImplementationOnce(async () => {
      authStore.usuario = null
      authStore.requiereTotp = true
      authStore.requiereCambioPassword = false
      authStore.inicializado = true
      return null
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/admin/venta-directa')
    await router.isReady()

    expect(router.currentRoute.value.name).toBe('verificar-2fa')
  })

  it('keeps inicializado = false on transient 503 during guard profile check so retry works', async () => {
    const authStore = useAuthStore()
    vi.spyOn(authStore, 'cargarPerfil').mockRejectedValueOnce(
      new ApiError(503, 'SERVICIO_NO_DISPONIBLE', 'DB down'),
    )

    const router = createAppRouter(createMemoryHistory())
    await router.push('/cuenta')
    await router.isReady()

    expect(authStore.inicializado).toBe(false)
    expect(router.currentRoute.value.name).toBe('login')
  })

  it('resolves unknown paths to not-found catch-all route', async () => {
    const router = createAppRouter(createMemoryHistory())
    await router.push('/no-existe')
    await router.isReady()

    expect(router.currentRoute.value.name).toBe('not-found')
  })

  it('redirects non-admin CLIENTE away from /admin/* to /', async () => {
    const authStore = useAuthStore()
    authStore.establecerUsuario({
      id: 3,
      username: 'cliente_normal',
      rol: 'CLIENTE',
      correo_verificado: true,
      totp_activo: false,
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/admin/venta-directa')
    await router.isReady()

    expect(router.currentRoute.value.name).toBe('catalogo')
  })

  it('allows ADMIN into /admin child routes', async () => {
    const authStore = useAuthStore()
    authStore.establecerUsuario({
      id: 1,
      username: 'admin_harrys',
      rol: 'ADMIN',
      correo_verificado: true,
      totp_activo: true,
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/admin/inventario')
    await router.isReady()

    expect(router.currentRoute.value.name).toBe('admin-inventario')
    expect(router.currentRoute.value.path).toBe('/admin/inventario')
  })
})
