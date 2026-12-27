import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import { createAppRouter } from '@/app/router'
import { useAuthStore } from '@/shared/stores/auth'

describe('router guards', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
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
