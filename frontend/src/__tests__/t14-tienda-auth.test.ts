import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import { createAppRouter } from '@/app/router'
import LoginView from '@/features/auth/LoginView.vue'
import RecuperarPasswordView from '@/features/auth/RecuperarPasswordView.vue'
import RegistroView from '@/features/auth/RegistroView.vue'
import Verificar2FaView from '@/features/auth/Verificar2FaView.vue'
import CatalogoView from '@/features/catalogo/CatalogoView.vue'
import { resetCsrfCache } from '@/shared/api/client'
import type {
  CatalogoResponse,
  DatosBancariosResponse,
  EstadoTiendaResponse,
  LoginResponse,
} from '@/shared/api/types'
import { useAuthStore } from '@/shared/stores/auth'

function jsonResponse(body: unknown, status = 200, headers: Record<string, string> = {}): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'content-type': 'application/json', ...headers },
  })
}

function emptyResponse(status = 204): Response {
  return new Response(null, { status })
}

const sampleEstado: EstadoTiendaResponse = {
  estado: 'Abierta',
  punto_fijo: 'Explanada Edificio B',
  pausa_activa: false,
  dia_inhabil: false,
  excepcion_viernes_activa: false,
  actualizado_en: '2026-03-10T18:30:00Z',
  horarios: [
    {
      dia_semana: 1,
      activo: true,
      hora_apertura: '08:00',
      hora_cierre: '18:00',
      ventanas: [
        {
          id: 1,
          dia_semana: 1,
          nombre: 'Matutina',
          hora_inicio: '09:00',
          hora_fin: '11:00',
          hora_corte: '08:30',
          cupo_restante: null,
          disponible: true,
        },
      ],
    },
    {
      dia_semana: 5,
      activo: false,
      hora_apertura: null,
      hora_cierre: null,
      ventanas: [],
    },
  ],
}

const sampleCatalogo: CatalogoResponse = {
  actualizado_en: '2026-03-10T18:30:00Z',
  categorias: [
    { id: 1, nombre: 'Bebidas', orden: 1 },
    { id: 2, nombre: 'Snacks', orden: 2 },
  ],
  productos: [
    {
      id: 1,
      categoria_id: 1,
      nombre: 'Café Americano',
      descripcion: 'Taza 12oz',
      precio_centavos: 2550,
      stock_regular_libre: 10,
      elegible_puntos: true,
    },
    {
      id: 2,
      categoria_id: 2,
      nombre: 'Papas Bravas',
      descripcion: 'Bolsa individual',
      precio_centavos: 1800,
      stock_regular_libre: 0,
      elegible_puntos: true,
      remate: {
        precio_remate_centavos: 1200,
        stock_remate_libre: 4,
        promo_tipo: 'N_POR_PRECIO',
        promo_cantidad: 2,
        promo_precio_total_centavos: 2000,
      },
    },
  ],
}

const sampleDatosBancarios: DatosBancariosResponse = {
  banco: 'BBVA',
  titular: 'Harry´S Tienda',
  clabe_o_cuenta: '012180001234567890',
  referencia_instruccion: 'Incluye tu username en el concepto.',
}

const avisoPrivacidadMock = {
  version: 'v1.0',
  vigente_desde: '2026-01-15',
  contenido: 'Tus datos se usan exclusivamente para operar Harry´S conforme a LFPDPPP.',
}

const recoveryCodes = Array.from({ length: 10 }, (_, idx) => `REC-${String(idx + 1).padStart(4, '0')}-AB`)

describe('T14 CatalogoView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    resetCsrfCache()
  })

  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('renders categories, schedule L-V, MXN centavos (FE-02), and hides bank details when unauthenticated', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url.startsWith('/api/v1/catalogo/estado-tienda')) {
        return jsonResponse(sampleEstado)
      }
      if (url.startsWith('/api/v1/catalogo/datos-bancarios')) {
        return jsonResponse({ code: 'NO_AUTH', message: 'Requiere sesión', details: null }, 401)
      }
      if (url.startsWith('/api/v1/catalogo')) {
        return jsonResponse(sampleCatalogo)
      }
      return jsonResponse({}, 404)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/')
    await router.isReady()

    const wrapper = mount(CatalogoView, {
      global: { plugins: [router] },
    })
    await flushPromises()

    expect(wrapper.text()).toContain('$25.50')
    expect(wrapper.text()).toContain('$12.00')
    expect(wrapper.text()).toContain('2 por $20.00')
    expect(wrapper.text()).toContain('Bebidas')
    expect(wrapper.text()).toContain('Snacks')
    expect(wrapper.text()).toContain('Explanada Edificio B')
    expect(wrapper.text()).toContain('Lunes')
    expect(wrapper.text()).toContain('08:00')
    expect(wrapper.text()).toContain('18:00')
    expect(wrapper.text()).toContain('Inicia sesión')
    expect(wrapper.text()).not.toContain('012180001234567890')
    expect(fetchMock.mock.calls.some(([url]) => String(url).includes('datos-bancarios'))).toBe(false)

    // Filter by category triggers API request with categoria_id
    const bebidasBtn = wrapper.findAll('button').find((b) => b.text().trim() === 'Bebidas')
    expect(bebidasBtn).toBeDefined()
    await bebidasBtn!.trigger('click')
    await flushPromises()
    expect(
      fetchMock.mock.calls.some(([url]) => String(url) === '/api/v1/catalogo?categoria_id=1'),
    ).toBe(true)

    // Filter solo remate triggers solo_remate=true
    const remateBtn = wrapper.findAll('button').find((b) => b.text().includes('Solo remate'))
    expect(remateBtn).toBeDefined()
    await remateBtn!.trigger('click')
    await flushPromises()
    expect(
      fetchMock.mock.calls.some(([url]) => String(url).includes('solo_remate=true')),
    ).toBe(true)
  })

  it('centers side products on click and scrolls infinitely in both directions in the semicircular fan', async () => {
    const threeProducts: CatalogoResponse = {
      ...sampleCatalogo,
      productos: [
        ...sampleCatalogo.productos,
        {
          id: 3,
          categoria_id: 1,
          nombre: 'Agua Mineral',
          descripcion: 'Botella 600 ml',
          precio_centavos: 1500,
          stock_regular_libre: 20,
          elegible_puntos: true,
        },
      ],
    }

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url.startsWith('/api/v1/catalogo/estado-tienda')) {
        return jsonResponse(sampleEstado)
      }
      return jsonResponse(threeProducts)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/')
    await router.isReady()

    const wrapper = mount(CatalogoView, {
      global: { plugins: [router] },
    })
    await flushPromises()

    // Initial center for 3 items is index 1 (Papas Bravas, id=2)
    const getSelectedId = () =>
      wrapper.find('[role="option"][aria-selected="true"]').attributes('data-product-id')
    expect(getSelectedId()).toBe('2')

    // Click side product (id=3) -> moves to center
    await wrapper.find('[role="option"][data-product-id="3"]').trigger('click')
    expect(getSelectedId()).toBe('3')

    // Infinite wrap forward: next from last (id=3) -> first (id=1)
    await wrapper.find('button[aria-label="Siguiente producto"]').trigger('click')
    expect(getSelectedId()).toBe('1')

    // Infinite wrap backward: prev from first (id=1) -> last (id=3)
    await wrapper.find('button[aria-label="Producto anterior"]').trigger('click')
    expect(getSelectedId()).toBe('3')

    // Keyboard ArrowRight wraps forward to id=1, ArrowLeft wraps backward to id=3
    const listbox = wrapper.find('[role="listbox"]')
    await listbox.trigger('keydown', { key: 'ArrowRight' })
    expect(getSelectedId()).toBe('1')
    await listbox.trigger('keydown', { key: 'ArrowLeft' })
    expect(getSelectedId()).toBe('3')

    // Wheel scroll forward wraps to id=1
    await listbox.trigger('wheel', { deltaY: 120 })
    expect(getSelectedId()).toBe('1')
  })

  it('loads and displays Datos Bancarios when authenticated and handles 401 gracefully', async () => {
    const authStore = useAuthStore()
    authStore.establecerUsuario({
      id: 4,
      username: 'ana_u',
      rol: 'CLIENTE',
      correo_verificado: true,
      totp_activo: false,
    })

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url.startsWith('/api/v1/catalogo/estado-tienda')) {
        return jsonResponse(sampleEstado)
      }
      if (url.startsWith('/api/v1/catalogo/datos-bancarios')) {
        return jsonResponse(sampleDatosBancarios)
      }
      return jsonResponse(sampleCatalogo)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/')
    await router.isReady()

    const wrapper = mount(CatalogoView, {
      global: { plugins: [router] },
    })
    await flushPromises()

    expect(wrapper.text()).toContain('Datos bancarios')
    expect(wrapper.text()).toContain('BBVA')
    expect(wrapper.text()).toContain('012180001234567890')
    expect(wrapper.text()).toContain('Incluye tu username en el concepto.')

    // Unmount and test 401 response
    wrapper.unmount()
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url.startsWith('/api/v1/catalogo/estado-tienda')) {
        return jsonResponse(sampleEstado)
      }
      if (url.startsWith('/api/v1/catalogo/datos-bancarios')) {
        return jsonResponse({ code: 'SESION_REQUERIDA', message: 'Sesión expirada.', details: null }, 401)
      }
      return jsonResponse(sampleCatalogo)
    })

    const wrapper401 = mount(CatalogoView, {
      global: { plugins: [router] },
    })
    await flushPromises()
    expect(wrapper401.text()).toContain('Inicia sesión')
    expect(wrapper401.text()).not.toContain('012180001234567890')
    expect(authStore.estaAutenticado).toBe(false)
  })

  it('distinguishes 403 on datos-bancarios from 401 and keeps datosBancarios visible when clipboard fails', async () => {
    const authStore = useAuthStore()
    authStore.establecerUsuario({
      id: 1,
      username: 'admin_h',
      rol: 'ADMIN',
      correo_verificado: true,
      totp_activo: true,
    })

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url.startsWith('/api/v1/catalogo/estado-tienda')) {
        return jsonResponse(sampleEstado)
      }
      if (url.startsWith('/api/v1/catalogo/datos-bancarios')) {
        return jsonResponse({ code: 'ROL_NO_PERMITIDO', message: 'Solo clientes.', details: null }, 403)
      }
      return jsonResponse(sampleCatalogo)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/')
    await router.isReady()

    const wrapper403 = mount(CatalogoView, {
      global: { plugins: [router] },
    })
    await flushPromises()

    expect(wrapper403.text()).not.toContain('Inicia sesión con tu cuenta verificada')
    expect(wrapper403.text()).toMatch(/no disponible|cliente|permiso/i)
    expect(authStore.estaAutenticado).toBe(true)
    wrapper403.unmount()

    // Clipboard failure must not hide datosBancarios
    authStore.establecerUsuario({
      id: 4,
      username: 'ana_u',
      rol: 'CLIENTE',
      correo_verificado: true,
      totp_activo: false,
    })

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url.startsWith('/api/v1/catalogo/estado-tienda')) {
        return jsonResponse(sampleEstado)
      }
      if (url.startsWith('/api/v1/catalogo/datos-bancarios')) {
        return jsonResponse(sampleDatosBancarios)
      }
      return jsonResponse(sampleCatalogo)
    })

    const originalClipboard = navigator.clipboard
    Object.defineProperty(navigator, 'clipboard', {
      configurable: true,
      value: { writeText: vi.fn().mockRejectedValue(new Error('denied')) },
    })

    try {
      const wrapperClip = mount(CatalogoView, {
        global: { plugins: [router] },
      })
      await flushPromises()

      expect(wrapperClip.text()).toContain('012180001234567890')
      const copyBtn = wrapperClip.findAll('button').find((b) => b.text().includes('Copiar'))
      expect(copyBtn).toBeDefined()
      await copyBtn!.trigger('click')
      await flushPromises()

      expect(wrapperClip.text()).toContain('012180001234567890')
      expect(wrapperClip.text()).toMatch(/no se pudo copiar/i)
    } finally {
      Object.defineProperty(navigator, 'clipboard', {
        configurable: true,
        value: originalClipboard,
      })
    }
  })

  it('does not display arbitrary percentage availability meter for product stock', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url.startsWith('/api/v1/catalogo/estado-tienda')) return jsonResponse(sampleEstado)
      return jsonResponse(sampleCatalogo)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/')
    await router.isReady()

    const wrapper = mount(CatalogoView, {
      global: { plugins: [router] },
    })
    await flushPromises()

    expect(wrapper.find('[role="progressbar"]').exists()).toBe(false)
    expect(wrapper.text()).toContain('10 disp.')
  })

  it('fetches datos-bancarios exactly once on cold authenticated mount', async () => {
    let bankFetches = 0
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/v1/auth/perfil') {
        return jsonResponse({
          usuario: { id: 4, username: 'ana_u', rol: 'CLIENTE', correo_verificado: true, totp_activo: false },
          email: 'ana@uni.mx',
          telefono: '5511223344',
          strikes_compras: 0,
          strikes_apartados_pedidos: 0,
          bloqueo_compras: false,
          bloqueo_apartados_pedidos: false,
          fiado_activo: false,
          limite_fiado_centavos: 0,
          adeudo_fiado_centavos: 0,
          puntos_actuales: 0,
        })
      }
      if (url.startsWith('/api/v1/catalogo/estado-tienda')) return jsonResponse(sampleEstado)
      if (url.startsWith('/api/v1/catalogo/datos-bancarios')) {
        bankFetches += 1
        return jsonResponse(sampleDatosBancarios)
      }
      return jsonResponse(sampleCatalogo)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/')
    await router.isReady()

    const wrapper = mount(CatalogoView, { global: { plugins: [router] } })
    await flushPromises()

    expect(bankFetches).toBe(1)
    expect(wrapper.text()).toContain('012180001234567890')
  })
})

describe('T14 LoginView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    resetCsrfCache()
  })

  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('handles full login 200 with sanitized redirect', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/v1/auth/csrf') {
        return jsonResponse({ token: 'csrf-1' })
      }
      if (url === '/api/v1/auth/login') {
        const res: LoginResponse = {
          requiere_segundo_factor: false,
          requiere_cambio_password: false,
          usuario: {
            id: 2,
            username: 'carlos_m',
            rol: 'CLIENTE',
            correo_verificado: true,
            totp_activo: false,
          },
        }
        return jsonResponse(res)
      }
      return jsonResponse({}, 404)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/login?redirect=//evil.example/phish')
    await router.isReady()

    const wrapper = mount(LoginView, {
      global: { plugins: [router] },
    })

    await wrapper.get('input[name="identificador"]').setValue('carlos_m')
    await wrapper.get('input[name="password"]').setValue('claveSegura123')
    await wrapper.get('form').trigger('submit.prevent')
    await flushPromises()

    const loginCall = fetchMock.mock.calls.find(([url]) => String(url) === '/api/v1/auth/login')
    expect(loginCall).toBeDefined()
    expect(JSON.parse(String((loginCall![1] as RequestInit).body))).toEqual({
      identificador: 'carlos_m',
      password: 'claveSegura123',
    })
    // Sanitized redirect must never leave origin
    expect(router.currentRoute.value.path).toBe('/')
  })

  it('routes to /verificar-2fa for requiere_segundo_factor and enrolar_totp, and /cuenta for requiere_cambio_password', async () => {
    const router = createAppRouter(createMemoryHistory())
    await router.push('/login')
    await router.isReady()

    // Case 1: requiere_segundo_factor
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      if (String(input) === '/api/v1/auth/csrf') return jsonResponse({ token: 'csrf-1' })
      return jsonResponse({
        requiere_segundo_factor: true,
        metodo: 'TOTP',
        requiere_cambio_password: false,
      })
    })
    const wrapper1 = mount(LoginView, { global: { plugins: [router] } })
    await wrapper1.get('input[name="identificador"]').setValue('ana')
    await wrapper1.get('input[name="password"]').setValue('claveSegura123')
    await wrapper1.get('form').trigger('submit.prevent')
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/verificar-2fa')
    expect(router.currentRoute.value.query.metodo).toBe('TOTP')

    // Case 2: enrolar_totp (PS-39)
    await router.push('/login')
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      if (String(input) === '/api/v1/auth/csrf') return jsonResponse({ token: 'csrf-2' })
      return jsonResponse({
        requiere_segundo_factor: false,
        requiere_cambio_password: false,
        enrolar_totp: true,
      })
    })
    const wrapper2 = mount(LoginView, { global: { plugins: [router] } })
    await wrapper2.get('input[name="identificador"]').setValue('admin')
    await wrapper2.get('input[name="password"]').setValue('AdminClaveLarga1234')
    await wrapper2.get('input[name="codigo_arranque"]').setValue('BOOT12345678')
    await wrapper2.get('form').trigger('submit.prevent')
    await flushPromises()
    expect(useAuthStore().requiereTotp).toBe(true)
    expect(router.currentRoute.value.path).toBe('/verificar-2fa')

    // Case 3: requiere_cambio_password (PS-14)
    useAuthStore().limpiarSesion()
    await router.push('/login')
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      if (String(input) === '/api/v1/auth/csrf') return jsonResponse({ token: 'csrf-3' })
      return jsonResponse({
        requiere_segundo_factor: false,
        requiere_cambio_password: true,
        usuario: {
          id: 1,
          username: 'admin',
          rol: 'ADMIN',
          correo_verificado: true,
          totp_activo: true,
        },
      })
    })
    const wrapper3 = mount(LoginView, { global: { plugins: [router] } })
    await wrapper3.get('input[name="identificador"]').setValue('admin')
    await wrapper3.get('input[name="password"]').setValue('AdminClaveLarga1234')
    await wrapper3.get('form').trigger('submit.prevent')
    await flushPromises()
    expect(useAuthStore().requiereCambioPassword).toBe(true)
    expect(router.currentRoute.value.path).toBe('/cuenta')
  })

  it('shows link to /registro on 403 CUENTA_NO_VERIFICADA and Retry-After on 429', async () => {
    const router = createAppRouter(createMemoryHistory())
    await router.push('/login')
    await router.isReady()

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      if (String(input) === '/api/v1/auth/csrf') return jsonResponse({ token: 'csrf-1' })
      return jsonResponse(
        { code: 'CUENTA_NO_VERIFICADA', message: 'Verifica tu correo.', details: null },
        403,
      )
    })

    const wrapper = mount(LoginView, { global: { plugins: [router] } })
    await wrapper.get('input[name="identificador"]').setValue('pendiente')
    await wrapper.get('input[name="password"]').setValue('claveSegura123')
    await wrapper.get('form').trigger('submit.prevent')
    await flushPromises()

    expect(wrapper.text()).toContain('Verifica tu correo.')
    expect(wrapper.find('a[href="/registro"]').exists()).toBe(true)

    // 429 Retry-After
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      if (String(input) === '/api/v1/auth/csrf') return jsonResponse({ token: 'csrf-1' })
      return jsonResponse(
        { code: 'LIMITE_EXCEDIDO', message: 'Demasiados intentos.', details: null },
        429,
        { 'Retry-After': '45' },
      )
    })
    await wrapper.get('form').trigger('submit.prevent')
    await flushPromises()
    expect(wrapper.text()).toContain('45')
  })

  it('clears prior restricted enrolar_totp state and resets CSRF when login returns requiere_segundo_factor (PR9-C1)', async () => {
    const authStore = useAuthStore()
    authStore.establecerUsuario(null, { requiereTotp: true })
    const clearSpy = vi.spyOn(authStore, 'limpiarSesion')

    const router = createAppRouter(createMemoryHistory())
    await router.push('/login')
    await router.isReady()

    const fetchMock = vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/v1/auth/csrf') {
        csrfFetches += 1
        return jsonResponse({ token: `csrf-pr9c1-${csrfFetches}` })
      }
      return jsonResponse({
        requiere_segundo_factor: true,
        metodo: 'TOTP',
        requiere_cambio_password: false,
      })
    })
    let csrfFetches = 0

    const wrapper = mount(LoginView, { global: { plugins: [router] } })
    await wrapper.get('input[name="identificador"]').setValue('carlos_m')
    await wrapper.get('input[name="password"]').setValue('claveSegura123')
    await wrapper.get('form').trigger('submit.prevent')
    await flushPromises()

    expect(clearSpy).toHaveBeenCalledTimes(1)
    expect(authStore.requiereTotp).toBe(false)
    expect(authStore.requiereCambioPassword).toBe(false)
    expect(authStore.usuario).toBeNull()
    expect(router.currentRoute.value.path).toBe('/verificar-2fa')
    expect(csrfFetches).toBe(1)
    expect(fetchMock.mock.calls.some(([url]) => String(url) === '/api/v1/auth/login')).toBe(true)

    // Subsequent mutating request must re-fetch /api/v1/auth/csrf because limpiarSesion() cleared cache
    const { apiRequest } = await import('@/shared/api/client')
    await apiRequest('/api/v1/auth/segundo-factor', {
      method: 'POST',
      body: JSON.stringify({ codigo: '123456', recordar_dispositivo: true }),
    })
    expect(csrfFetches).toBe(2)
  })

  it('uppercases codigo_arranque on submit and clears it when collapsed', async () => {
    const router = createAppRouter(createMemoryHistory())
    await router.push('/login')
    await router.isReady()

    const fetchMock = vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      if (String(input) === '/api/v1/auth/csrf') return jsonResponse({ token: 'csrf-boot' })
      return jsonResponse({
        requiere_segundo_factor: false,
        requiere_cambio_password: false,
        enrolar_totp: true,
      })
    })

    const wrapper = mount(LoginView, { global: { plugins: [router] } })
    const toggleBtn = wrapper.findAll('button').find((b) => b.text().includes('arranque'))
    await toggleBtn!.trigger('click')
    await wrapper.get('input[name="codigo_arranque"]').setValue('boot12345678')

    // Collapse clears input
    await toggleBtn!.trigger('click')
    expect((wrapper.get('input[name="codigo_arranque"]').element as HTMLInputElement).value).toBe('')

    // Expand again and submit lowercase -> sent uppercased
    await toggleBtn!.trigger('click')
    await wrapper.get('input[name="identificador"]').setValue('admin')
    await wrapper.get('input[name="password"]').setValue('AdminClaveLarga1234')
    await wrapper.get('input[name="codigo_arranque"]').setValue('boot12345678')
    await wrapper.get('form').trigger('submit.prevent')
    await flushPromises()

    const loginCall = fetchMock.mock.calls.find(([url]) => String(url) === '/api/v1/auth/login')
    expect(JSON.parse(String((loginCall![1] as RequestInit).body)).codigo_arranque).toBe('BOOT12345678')
  })
})

describe('T14 RegistroView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    resetCsrfCache()
  })

  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('loads aviso de privacidad, requires acceptance, registers with OpenAPI schema fields, and supports OTP lifecycle', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = String(input)
      if (url === '/api/v1/auth/csrf') return jsonResponse({ token: 'csrf-reg' })
      if (url === '/api/v1/auth/aviso-privacidad') return jsonResponse(avisoPrivacidadMock)
      if (url === '/api/v1/auth/registro') return jsonResponse({ message: 'Revisa tu correo.' }, 202)
      if (url === '/api/v1/auth/registro/reenviar-otp') return jsonResponse({ message: 'Código reenviado.' }, 200)
      if (url === '/api/v1/auth/registro/corregir-correo') return jsonResponse({ message: 'Correo actualizado.' }, 200)
      if (url === '/api/v1/auth/verificar-otp') return jsonResponse({ correo_verificado: true, message: 'Verificado.' }, 200)
      if (url === '/api/v1/auth/registro/cancelar' && init?.method === 'DELETE') return emptyResponse(204)
      return jsonResponse({}, 404)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/registro')
    await router.isReady()

    const wrapper = mount(RegistroView, { global: { plugins: [router] } })
    await flushPromises()

    expect(wrapper.text()).toContain('v1.0')
    expect(wrapper.text()).toContain('LFPDPPP')

    await wrapper.get('input[name="username"]').setValue('luis_g')
    await wrapper.get('input[name="nombre"]').setValue('Luis Gómez')
    await wrapper.get('input[name="email"]').setValue('luis@uni.edu.mx')
    await wrapper.get('input[name="telefono"]').setValue('5512345678')
    await wrapper.get('input[name="password"]').setValue('claveSegura123')

    // Submit without accepting privacy notice must NOT call /registro
    await wrapper.get('form').trigger('submit.prevent')
    await flushPromises()
    expect(fetchMock.mock.calls.some(([url]) => String(url) === '/api/v1/auth/registro')).toBe(false)
    expect(wrapper.text()).toContain('aviso de privacidad')

    // Accept privacy and submit
    await wrapper.get('input[name="acepta_privacidad"]').setValue(true)
    await wrapper.get('form').trigger('submit.prevent')
    await flushPromises()

    const regCall = fetchMock.mock.calls.find(([url]) => String(url) === '/api/v1/auth/registro')
    expect(regCall).toBeDefined()
    expect(JSON.parse(String((regCall![1] as RequestInit).body))).toEqual({
      username: 'luis_g',
      nombre: 'Luis Gómez',
      email: 'luis@uni.edu.mx',
      telefono: '5512345678',
      password: 'claveSegura123',
      acepta_privacidad: true,
    })

    // OTP step: verify resend cooldown
    const resendBtn = wrapper.findAll('button').find((b) => b.text().includes('Reenviar'))
    expect(resendBtn).toBeDefined()
    await resendBtn!.trigger('click')
    await flushPromises()
    expect(wrapper.text()).toContain('Código reenviado.')
    expect(wrapper.text()).toMatch(/\d+\s*s/)

    // Corregir correo
    await wrapper.get('[data-testid="toggle-corregir-correo"]').trigger('click')
    await wrapper.get('input[name="corregir_password"]').setValue('claveSegura123')
    await wrapper.get('input[name="nuevo_email"]').setValue('luis2@uni.edu.mx')
    await wrapper.get('[data-testid="form-corregir-correo"]').trigger('submit.prevent')
    await flushPromises()
    const corregirCall = fetchMock.mock.calls.find(([url]) => String(url) === '/api/v1/auth/registro/corregir-correo')
    expect(JSON.parse(String((corregirCall![1] as RequestInit).body))).toEqual({
      username: 'luis_g',
      password: 'claveSegura123',
      nuevo_email: 'luis2@uni.edu.mx',
    })

    // Verify OTP
    await wrapper.get('input[name="codigo"]').setValue('123456')
    await wrapper.get('[data-testid="form-verificar-otp"]').trigger('submit.prevent')
    await flushPromises()
    expect(wrapper.text()).toContain('Verificado.')
  })

  it('supports DELETE /registro/cancelar with explicit confirmation', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = String(input)
      if (url === '/api/v1/auth/csrf') return jsonResponse({ token: 'csrf-c' })
      if (url === '/api/v1/auth/aviso-privacidad') return jsonResponse(avisoPrivacidadMock)
      if (url === '/api/v1/auth/registro/cancelar' && init?.method === 'DELETE') return emptyResponse(204)
      return jsonResponse({}, 404)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/registro')
    await router.isReady()

    const wrapper = mount(RegistroView, { global: { plugins: [router] } })
    await flushPromises()

    await wrapper.get('[data-testid="btn-ir-otp"]').trigger('click')
    await wrapper.get('[data-testid="toggle-cancelar-registro"]').trigger('click')
    await wrapper.get('input[name="cancelar_username"]').setValue('luis_g')
    await wrapper.get('input[name="cancelar_email"]').setValue('luis@uni.edu.mx')
    await wrapper.get('input[name="cancelar_password"]').setValue('claveSegura123')
    await wrapper.get('input[name="confirmar_cancelacion"]').setValue(true)
    await wrapper.get('[data-testid="form-cancelar-registro"]').trigger('submit.prevent')
    await flushPromises()

    const cancelCall = fetchMock.mock.calls.find(([url]) => String(url) === '/api/v1/auth/registro/cancelar')
    expect(cancelCall).toBeDefined()
    expect((cancelCall![1] as RequestInit).method).toBe('DELETE')
    expect(JSON.parse(String((cancelCall![1] as RequestInit).body))).toEqual({
      username: 'luis_g',
      email: 'luis@uni.edu.mx',
      password: 'claveSegura123',
    })
  })

  it('disables acepta_privacidad until aviso is loaded and validates OTP format before sending', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/v1/auth/aviso-privacidad') {
        return jsonResponse({ code: 'ERROR', message: 'No disponible', details: null }, 503)
      }
      return jsonResponse({}, 404)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/registro')
    await router.isReady()

    const wrapper = mount(RegistroView, { global: { plugins: [router] } })
    await flushPromises()

    const checkbox = wrapper.get('input[name="acepta_privacidad"]')
    expect(checkbox.attributes('disabled')).toBeDefined()

    // OTP validation prevents hitting rate-limited endpoint with invalid code
    await wrapper.get('[data-testid="btn-ir-otp"]').trigger('click')
    await wrapper.get('input[name="otp_email"]').setValue('luis@uni.edu.mx')
    await wrapper.get('input[name="codigo"]').setValue('12AB')
    await wrapper.get('[data-testid="form-verificar-otp"]').trigger('submit.prevent')
    await flushPromises()

    expect(fetchMock.mock.calls.some(([url]) => String(url) === '/api/v1/auth/verificar-otp')).toBe(false)
    expect(wrapper.text()).toMatch(/6 d[ií]gitos/i)
  })
})

describe('T14 Verificar2FaView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    resetCsrfCache()
  })

  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('defaults remember device checked with shared-computer warning (FE-03 / PS-42)', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      if (String(input) === '/api/v1/auth/csrf') return jsonResponse({ token: 'csrf-2fa' })
      if (String(input) === '/api/v1/auth/segundo-factor') {
        return jsonResponse({
          usuario: {
            id: 2,
            username: 'carlos_m',
            rol: 'CLIENTE',
            correo_verificado: true,
            totp_activo: true,
          },
          requiere_cambio_password: false,
          dispositivo_recordado: true,
        })
      }
      return jsonResponse({}, 404)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/verificar-2fa?metodo=TOTP')
    await router.isReady()

    const wrapper = mount(Verificar2FaView, { global: { plugins: [router] } })
    const checkbox = wrapper.get('input[name="recordar_dispositivo"]')
    expect((checkbox.element as HTMLInputElement).checked).toBe(true)
    expect(wrapper.text()).toMatch(/p[uú]blic|compartid/i)

    await wrapper.get('input[name="codigo"]').setValue('654321')
    await wrapper.get('form').trigger('submit.prevent')
    await flushPromises()

    const sfCall = fetchMock.mock.calls.find(([url]) => String(url) === '/api/v1/auth/segundo-factor')
    expect(JSON.parse(String((sfCall![1] as RequestInit).body))).toEqual({
      codigo: '654321',
      recordar_dispositivo: true,
    })
    expect(router.currentRoute.value.path).toBe('/')
  })

  it('supports mandatory TOTP enrollment mode (PS-39) without QR code and displays 10 recovery codes once', async () => {
    const authStore = useAuthStore()
    authStore.establecerUsuario(null, { requiereTotp: true })

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/v1/auth/csrf') return jsonResponse({ token: 'csrf-enrol' })
      if (url === '/api/v1/auth/totp/configurar') {
        return jsonResponse({
          secreto_base32: 'JBSWY3DPEHPK3PXP',
          otpauth_uri: 'otpauth://totp/Harrys:admin?secret=JBSWY3DPEHPK3PXP&issuer=Harrys',
        })
      }
      if (url === '/api/v1/auth/totp/activar') {
        return jsonResponse({
          totp_activo: true,
          codigos_recuperacion: recoveryCodes,
        })
      }
      return jsonResponse({}, 404)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/verificar-2fa?modo=enrolar')
    await router.isReady()

    const wrapper = mount(Verificar2FaView, { global: { plugins: [router] } })
    await wrapper.get('input[name="password_actual"]').setValue('AdminClaveLarga1234')
    await wrapper.get('[data-testid="form-totp-configurar"]').trigger('submit.prevent')
    await flushPromises()

    expect(wrapper.text()).toContain('JBSWY3DPEHPK3PXP')
    expect(wrapper.find('a[href^="otpauth://"]').exists()).toBe(true)
    expect(wrapper.find('img').exists()).toBe(false)
    expect(wrapper.find('canvas').exists()).toBe(false)

    await wrapper.get('input[name="codigo_totp"]').setValue('112233')
    await wrapper.get('[data-testid="form-totp-activar"]').trigger('submit.prevent')
    await flushPromises()

    for (const code of recoveryCodes) {
      expect(wrapper.text()).toContain(code)
    }
    expect(wrapper.find('[data-testid="btn-confirmar-codigos"]').exists()).toBe(true)
  })

  it('resets CSRF after activarTotp and surfaces profile error on continue without swallowing (PR9-M2)', async () => {
    const authStore = useAuthStore()
    authStore.establecerUsuario(null, { requiereTotp: true })

    let csrfFetches = 0
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/v1/auth/csrf') {
        csrfFetches += 1
        return jsonResponse({ token: `csrf-${csrfFetches}` })
      }
      if (url === '/api/v1/auth/totp/configurar') {
        return jsonResponse({
          secreto_base32: 'JBSWY3DPEHPK3PXP',
          otpauth_uri: 'javascript:alert(1)',
        })
      }
      if (url === '/api/v1/auth/totp/activar') {
        return jsonResponse({
          totp_activo: true,
          codigos_recuperacion: recoveryCodes,
        })
      }
      if (url === '/api/v1/auth/perfil') {
        return jsonResponse({ code: 'SERVIDOR', message: 'Fallo al consultar perfil.', details: null }, 500)
      }
      if (url === '/api/v1/auth/logout') {
        return emptyResponse(204)
      }
      return jsonResponse({}, 404)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/verificar-2fa?modo=enrolar')
    await router.isReady()

    const wrapper = mount(Verificar2FaView, { global: { plugins: [router] } })
    await wrapper.get('input[name="password_actual"]').setValue('AdminClaveLarga1234')
    await wrapper.get('[data-testid="form-totp-configurar"]').trigger('submit.prevent')
    await flushPromises()

    // Invalid otpauth:// scheme must NOT be rendered as an anchor href
    expect(wrapper.find('a[href^="javascript:"]').exists()).toBe(false)

    await wrapper.get('input[name="codigo_totp"]').setValue('112233')
    await wrapper.get('[data-testid="form-totp-activar"]').trigger('submit.prevent')
    await flushPromises()
    expect(csrfFetches).toBe(1)

    // Verify CSRF cache was invalidated by activarTotp()
    const { apiRequest } = await import('@/shared/api/client')
    await apiRequest('/api/v1/auth/logout', { method: 'POST' })
    expect(csrfFetches).toBe(2)

    // Confirm codes saved and attempt continue -> error surfaced and user stays on /verificar-2fa
    await wrapper.get('input[type="checkbox"]').setValue(true)
    await wrapper.get('[data-testid="btn-confirmar-codigos"]').trigger('click')
    await flushPromises()

    expect(router.currentRoute.value.path).toBe('/verificar-2fa')
    expect(wrapper.text()).toContain('Fallo al consultar perfil.')
    expect(wrapper.find('[data-testid="btn-reintentar-perfil"]').exists()).toBe(true)
  })

  it('stays on /verificar-2fa with retry button when cargarPerfil returns null (403 TOTP_REQUERIDO)', async () => {
    const authStore = useAuthStore()
    authStore.establecerUsuario(null, { requiereTotp: true })

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/v1/auth/csrf') return jsonResponse({ token: 'csrf-null' })
      if (url === '/api/v1/auth/totp/configurar') {
        return jsonResponse({
          secreto_base32: 'JBSWY3DPEHPK3PXP',
          otpauth_uri: 'otpauth://totp/Harrys:admin?secret=JBSWY3DPEHPK3PXP&issuer=Harrys',
        })
      }
      if (url === '/api/v1/auth/totp/activar') {
        return jsonResponse({ totp_activo: true, codigos_recuperacion: recoveryCodes })
      }
      if (url === '/api/v1/auth/perfil') {
        return jsonResponse({ code: 'TOTP_REQUERIDO', message: 'Debes completar TOTP.', details: null }, 403)
      }
      return jsonResponse({}, 404)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/verificar-2fa?modo=enrolar')
    await router.isReady()

    const wrapper = mount(Verificar2FaView, { global: { plugins: [router] } })
    await wrapper.get('input[name="password_actual"]').setValue('AdminClaveLarga1234')
    await wrapper.get('[data-testid="form-totp-configurar"]').trigger('submit.prevent')
    await flushPromises()
    await wrapper.get('input[name="codigo_totp"]').setValue('112233')
    await wrapper.get('[data-testid="form-totp-activar"]').trigger('submit.prevent')
    await flushPromises()

    await wrapper.get('input[type="checkbox"]').setValue(true)
    await wrapper.get('[data-testid="btn-confirmar-codigos"]').trigger('click')
    await flushPromises()

    expect(router.currentRoute.value.path).toBe('/verificar-2fa')
    expect(wrapper.find('[role="alert"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="btn-reintentar-perfil"]').exists()).toBe(true)
  })
})

describe('T14 RecuperarPasswordView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    resetCsrfCache()
  })

  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('completes two-step password recovery with anti-enumeration feedback', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/v1/auth/csrf') return jsonResponse({ token: 'csrf-rec' })
      if (url === '/api/v1/auth/recuperar-password') {
        return jsonResponse({ message: 'Si la cuenta existe, enviamos instrucciones a tu correo.' })
      }
      if (url === '/api/v1/auth/restablecer-password') {
        return jsonResponse({ message: 'Contraseña actualizada correctamente.' })
      }
      return jsonResponse({}, 404)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/recuperar-password')
    await router.isReady()

    const wrapper = mount(RecuperarPasswordView, { global: { plugins: [router] } })
    await wrapper.get('input[name="email"]').setValue('alguien@uni.edu.mx')
    await wrapper.get('[data-testid="form-recuperar"]').trigger('submit.prevent')
    await flushPromises()

    expect(wrapper.text()).toContain('Si la cuenta existe')

    await wrapper.get('input[name="token"]').setValue('TOKEN-DE-RECUPERACION-256BITS')
    await wrapper.get('input[name="password_nueva"]').setValue('NuevaClaveSegura123')
    await wrapper.get('[data-testid="form-restablecer"]').trigger('submit.prevent')
    await flushPromises()

    const resetCall = fetchMock.mock.calls.find(([url]) => String(url) === '/api/v1/auth/restablecer-password')
    expect(JSON.parse(String((resetCall![1] as RequestInit).body))).toEqual({
      token: 'TOKEN-DE-RECUPERACION-256BITS',
      password_nueva: 'NuevaClaveSegura123',
    })
    expect(wrapper.text()).toContain('Contraseña actualizada correctamente.')
  })

  it('clears active session after restablecerPassword succeeds and validates email before sending', async () => {
    const authStore = useAuthStore()
    authStore.establecerUsuario({
      id: 2,
      username: 'carlos_m',
      rol: 'CLIENTE',
      correo_verificado: true,
      totp_activo: false,
    })

    const fetchMock = vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/v1/auth/csrf') return jsonResponse({ token: 'csrf-rec2' })
      if (url === '/api/v1/auth/recuperar-password') {
        return jsonResponse({ message: 'Si la cuenta existe, enviamos instrucciones.' })
      }
      if (url === '/api/v1/auth/restablecer-password') {
        return jsonResponse({ message: 'Contraseña actualizada.' })
      }
      return jsonResponse({}, 404)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/recuperar-password')
    await router.isReady()

    const wrapper = mount(RecuperarPasswordView, { global: { plugins: [router] } })

    // Invalid email must not hit endpoint
    await wrapper.get('input[name="email"]').setValue('no-es-correo')
    await wrapper.get('[data-testid="form-recuperar"]').trigger('submit.prevent')
    await flushPromises()
    expect(fetchMock.mock.calls.some(([url]) => String(url) === '/api/v1/auth/recuperar-password')).toBe(false)

    // Valid email -> reset -> clears authStore
    await wrapper.get('input[name="email"]').setValue('carlos@uni.edu.mx')
    await wrapper.get('[data-testid="form-recuperar"]').trigger('submit.prevent')
    await flushPromises()
    await wrapper.get('input[name="token"]').setValue('TOKEN-DE-RECUPERACION-256BITS')
    await wrapper.get('input[name="password_nueva"]').setValue('NuevaClaveSegura123')
    await wrapper.get('[data-testid="form-restablecer"]').trigger('submit.prevent')
    await flushPromises()

    expect(authStore.estaAutenticado).toBe(false)
    expect(authStore.usuario).toBeNull()
  })

  it('rejects recovery token shorter than 16 characters before hitting API', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockImplementation(async () => jsonResponse({ message: 'ok' }))
    const router = createAppRouter(createMemoryHistory())
    await router.push('/recuperar-password')
    await router.isReady()

    const wrapper = mount(RecuperarPasswordView, { global: { plugins: [router] } })
    const alreadyBtn = wrapper.findAll('button').find((b) => b.text().includes('Ya tengo un token'))
    expect(alreadyBtn).toBeDefined()
    await alreadyBtn!.trigger('click')
    await wrapper.get('input[name="token"]').setValue('short-tok')
    await wrapper.get('input[name="password_nueva"]').setValue('NuevaClaveSegura123')
    await wrapper.get('[data-testid="form-restablecer"]').trigger('submit.prevent')
    await flushPromises()

    expect(fetchMock.mock.calls.some(([url]) => String(url) === '/api/v1/auth/restablecer-password')).toBe(false)
    expect(wrapper.get('[role="alert"]').text()).toMatch(/16/)
  })
})
