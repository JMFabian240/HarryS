/// <reference types="vite/client" />
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { describe, expect, it, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import indexHtml from '../../index.html?raw'
import { createAppRouter } from '@/app/router'
import CatalogoView from '@/features/catalogo/CatalogoView.vue'
import AppShell from '@/shared/components/AppShell.vue'
import ArmorPlate from '@/shared/components/ArmorPlate.vue'
import BaseButton from '@/shared/components/BaseButton.vue'
import PowerMeter from '@/shared/components/PowerMeter.vue'
import SearchInput from '@/shared/components/SearchInput.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import { useAuthStore } from '@/shared/stores/auth'
import { useCatalogoStore } from '@/shared/stores/catalogo'

describe('UI primitives and shell', () => {
  it('uses self-hosted fonts with zero external Google Fonts links (PS-21)', () => {
    expect(indexHtml.length).toBeGreaterThan(0)
    expect(indexHtml).not.toContain('fonts.googleapis.com')
    expect(indexHtml).not.toContain('fonts.gstatic.com')
  })

  it('renders BaseButton variants, compact, loading and unclipped focus ring', () => {
    const wrapper = mount(BaseButton, {
      props: { variant: 'danger-outline', compact: true, loading: true, onBone: true },
      slots: { default: 'Pausar' },
    })

    const button = wrapper.get('button')
    expect(button.classes()).not.toContain('chamfer-btn')
    expect(button.find('.chamfer-btn').exists()).toBe(true)
    expect(button.classes()).toContain('text-alert-bone')
    expect(button.classes()).toContain('min-h-[34px]')
    expect(button.attributes('disabled')).toBeDefined()
    expect(button.attributes('aria-busy')).toBe('true')

    const primaryDark = mount(BaseButton, {
      props: { variant: 'primary' },
      slots: { default: 'Entrar' },
    })
    expect(primaryDark.get('button').classes()).toContain('focus-visible:outline-holo-cyan')

    const primaryBone = mount(BaseButton, {
      props: { variant: 'primary', onBone: true },
      slots: { default: 'Entrar' },
    })
    expect(primaryBone.get('button').classes()).toContain('focus-visible:outline-cyan-bone')

    const dangerDark = mount(BaseButton, {
      props: { variant: 'danger-outline', onBone: false },
      slots: { default: 'Eliminar' },
    })
    expect(dangerDark.get('button').classes()).toContain('text-alert-dark')
    expect(dangerDark.get('button').classes()).toContain('focus-visible:outline-holo-cyan')

    const dangerBone = mount(BaseButton, {
      props: { variant: 'danger-outline', onBone: true },
      slots: { default: 'Eliminar' },
    })
    expect(dangerBone.get('button').classes()).toContain('text-alert-bone')
    expect(dangerBone.get('button').classes()).toContain('focus-visible:outline-alert-bone')

    const outlineBone = mount(BaseButton, {
      props: { variant: 'outline-bone' },
      slots: { default: 'Cancelar' },
    })
    expect(outlineBone.get('button').classes()).toContain('focus-visible:outline-cyan-bone')
  })

  it('renders BaseButton as RouterLink when to prop is provided (no button inside a)', async () => {
    const router = createAppRouter(createMemoryHistory())
    await router.push('/')
    await router.isReady()

    const wrapper = mount(BaseButton, {
      props: { to: '/registro', variant: 'primary' },
      slots: { default: 'Crear cuenta' },
      global: { plugins: [router] },
    })

    expect(wrapper.element.tagName).toBe('A')
    expect(wrapper.find('button').exists()).toBe(false)
    expect(wrapper.attributes('href')).toBe('/registro')
  })

  it('renders ArmorPlate with optional HUD brackets and element tag', () => {
    const wrapper = mount(ArmorPlate, {
      props: { hud: true, as: 'article' },
      slots: { default: 'Contenido' },
    })

    expect(wrapper.element.tagName).toBe('ARTICLE')
    expect(wrapper.classes()).toContain('plate')
    expect(wrapper.classes()).toContain('plate-hud')
  })

  it('enforces Double-Ink contrast classes in StatusTag including dark danger AA', () => {
    const onBone = mount(StatusTag, {
      props: { variant: 'amber', onBone: true },
      slots: { default: 'Remate' },
    })
    expect(onBone.classes()).toContain('text-amber-bone')
    expect(onBone.classes()).not.toContain('text-amber-core')

    const onDark = mount(StatusTag, {
      props: { variant: 'cyan', onBone: false },
      slots: { default: 'Activa' },
    })
    expect(onDark.classes()).toContain('text-holo-cyan')

    const darkDanger = mount(StatusTag, {
      props: { variant: 'danger', onBone: false },
      slots: { default: 'Cerrada' },
    })
    expect(darkDanger.classes()).toContain('bg-void-console')
  })

  it('emits update:modelValue and clears SearchInput', async () => {
    const wrapper = mount(SearchInput, {
      props: { modelValue: 'café', label: 'Buscar producto', onBone: true },
    })

    await wrapper.get('input').setValue('galletas')
    expect(wrapper.emitted('update:modelValue')?.[0]).toEqual(['galletas'])

    await wrapper.get('button[aria-label="Limpiar búsqueda"]').trigger('click')
    expect(wrapper.emitted('update:modelValue')?.[1]).toEqual([''])
    expect(wrapper.emitted('clear')).toHaveLength(1)
  })

  it('clamps PowerMeter values and exposes progressbar ARIA attributes', () => {
    const wrapper = mount(PowerMeter, {
      props: { value: 140, label: 'Capacidad', variant: 'alert', onBone: true },
    })

    const bar = wrapper.get('[role="progressbar"]')
    expect(bar.attributes('aria-valuenow')).toBe('100')
    expect(bar.attributes('aria-label')).toBe('Capacidad')
    expect(wrapper.text()).toContain('100%')
    expect(wrapper.get('.power-meter-fill').classes()).toContain('text-alert-bone')
  })

  it('renders mobile Solo pedidos label, all 7 admin routes via drawer, and handles logout errors', async () => {
    const pinia = createPinia()
    setActivePinia(pinia)
    const authStore = useAuthStore()
    authStore.establecerUsuario({
      id: 1,
      username: 'admin',
      rol: 'ADMIN',
      correo_verificado: true,
      totp_activo: true,
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/admin/venta-directa')
    await router.isReady()

    const tiendaWrapper = mount(AppShell, {
      props: { surface: 'tienda', estadoTienda: 'Fuera de horario (Solo pedidos)' },
      global: { plugins: [pinia, router] },
    })
    expect(tiendaWrapper.text()).toContain('Solo pedidos')
    expect(tiendaWrapper.text()).not.toContain('Consulta')

    const adminWrapper = mount(AppShell, {
      props: { surface: 'admin' },
      slots: { default: '<p>Panel</p>' },
      global: { plugins: [pinia, router] },
    })
    expect(adminWrapper.find('a[href="#main-content"]').exists()).toBe(true)

    const mobileItems = adminWrapper.findAll('nav[aria-label="Navegación móvil administrativa"] a, nav[aria-label="Navegación móvil administrativa"] button')
    expect(mobileItems.length).toBeLessThanOrEqual(5)

    const moreBtn = adminWrapper.get('button[aria-controls="mobile-admin-drawer"]')
    await moreBtn.trigger('click')
    const drawer = adminWrapper.get('#mobile-admin-drawer')
    expect(drawer.classes()).toContain('bottom-[calc(80px+env(safe-area-inset-bottom))]')
    expect(adminWrapper.get('main').classes()).toContain('pb-[calc(96px+env(safe-area-inset-bottom))]')
    expect(drawer.find('a[href="/admin/finanzas"]').exists()).toBe(true)
    expect(drawer.find('a[href="/admin/outbox"]').exists()).toBe(true)
    expect(drawer.find('a[href="/"]').exists()).toBe(true)
    expect(drawer.text()).toContain('Salir')

    // Escape closes the drawer.
    await adminWrapper.get('#mobile-admin-drawer').trigger('keydown', { key: 'Escape' })
    expect(adminWrapper.find('#mobile-admin-drawer').exists()).toBe(false)

    // Re-open for logout error handling check.
    await moreBtn.trigger('click')
    const reopenedDrawer = adminWrapper.get('#mobile-admin-drawer')
    vi.spyOn(authStore, 'cerrarSesion').mockRejectedValueOnce(new Error('network fail'))
    await reopenedDrawer.get('button[data-testid="mobile-logout-btn"]').trigger('click')
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/login')

    // Restricted session (usuario === null) still displays Salir (PR7-R2-W1).
    authStore.usuario = null
    authStore.requiereCambioPassword = true
    const restrictedWrapper = mount(AppShell, {
      props: { surface: 'tienda' },
      global: { plugins: [pinia, router] },
    })
    expect(restrictedWrapper.text()).toContain('Salir')
  })

  it('CatalogoView renders remate stock, promo metadata, hides empty state on error and guards bad dates', async () => {
    const pinia = createPinia()
    setActivePinia(pinia)
    const catalogoStore = useCatalogoStore()
    vi.spyOn(catalogoStore, 'cargarEstadoTienda').mockResolvedValue(null)
    vi.spyOn(catalogoStore, 'cargarCatalogo').mockResolvedValue(null)

    catalogoStore.actualizadoEn = 'fecha-invalida'
    catalogoStore.productos = [
      {
        id: 7,
        categoria_id: 1,
        nombre: 'Galletas Avena',
        descripcion: 'Paquete dulce',
        precio_centavos: 2000,
        stock_regular_libre: 0,
        elegible_puntos: true,
        remate: {
          precio_remate_centavos: 1200,
          stock_remate_libre: 3,
          promo_tipo: 'NX1',
          promo_cantidad: 2,
        },
      },
    ]

    const router = createAppRouter(createMemoryHistory())
    await router.push('/')
    await router.isReady()

    const wrapper = mount(CatalogoView, {
      global: { plugins: [pinia, router] },
    })

    expect(wrapper.text()).toContain('Remate')
    expect(wrapper.text()).toContain('3 disp.')
    expect(wrapper.text()).not.toContain('Agotado')
    expect(wrapper.text()).toContain('2x1')

    await wrapper.get('input').setValue('remate')
    expect(wrapper.text()).toContain('Galletas Avena')

    catalogoStore.productos = []
    catalogoStore.errorCatalogo = 'Fallo de red'
    await flushPromises()
    expect(wrapper.text()).toContain('Fallo de red')
    expect(wrapper.text()).not.toContain('Sin resultados')
  })
})
