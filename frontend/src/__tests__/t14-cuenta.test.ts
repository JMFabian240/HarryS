import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import { createAppRouter } from '@/app/router'
import CuentaView from '@/features/auth/CuentaView.vue'
import { resetCsrfCache } from '@/shared/api/client'
import type { PerfilResponse } from '@/shared/api/types'
import { useAuthStore } from '@/shared/stores/auth'

function jsonResponse(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'content-type': 'application/json' },
  })
}

const clientePerfil: PerfilResponse = {
  usuario: {
    id: 10,
    username: 'maria_p',
    nombre: 'María Pérez',
    rol: 'CLIENTE',
    correo_verificado: true,
    totp_activo: true,
  },
  email: 'maria@uni.edu.mx',
  telefono: '5511223344',
  strikes_compras: 1,
  strikes_apartados_pedidos: 0,
  bloqueo_compras: false,
  bloqueo_apartados_pedidos: false,
  progreso_rehab_compras: 2,
  progreso_rehab_apartados: 0,
  fiado_activo: true,
  limite_fiado_centavos: 15000,
  adeudo_fiado_centavos: 4550,
  margen_fiado_centavos: 10450,
  adeudos_fiados: [
    {
      pago_id: 9,
      orden_id: 21,
      codigo_corto: 'H42K',
      fecha: '2026-03-10T16:00:00Z',
      monto_centavos: 4550,
      estado_pago: 'FIADO',
    },
  ],
  puntos_actuales: 35,
}

const adminPerfil: PerfilResponse = {
  ...clientePerfil,
  usuario: {
    id: 1,
    username: 'harrys_admin',
    nombre: 'Admin Harry´S',
    rol: 'ADMIN',
    correo_verificado: true,
    totp_activo: true,
  },
}

const dispositivosMock = [
  {
    id: 77,
    etiqueta: 'Laptop Biblioteca',
    creado_en: '2026-03-01T15:00:00Z',
    ultimo_uso_en: '2026-03-10T17:00:00Z',
    expira_en: '2026-04-01T15:00:00Z',
  },
]

const avisoPrivacidadMock = {
  version: 'v1.0',
  vigente_desde: '2026-01-15',
  contenido: 'Aviso de privacidad LFPDPPP de Harry´S.',
}

describe('T14 CuentaView', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    resetCsrfCache()
  })

  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('loads profile with MXN centavos (FE-02), strikes, devices and privacy notice', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/v1/auth/perfil') return jsonResponse(clientePerfil)
      if (url === '/api/v1/auth/dispositivos') return jsonResponse(dispositivosMock)
      if (url === '/api/v1/auth/aviso-privacidad') return jsonResponse(avisoPrivacidadMock)
      return jsonResponse({}, 404)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/cuenta')
    await router.isReady()

    const wrapper = mount(CuentaView, { global: { plugins: [router] } })
    await flushPromises()

    expect(wrapper.text()).toContain('maria_p')
    expect(wrapper.text()).toContain('maria@uni.edu.mx')
    expect(wrapper.text()).toContain('$150.00')
    expect(wrapper.text()).toContain('$45.50')
    expect(wrapper.text()).toContain('$104.50')
    expect(wrapper.text()).toContain('H42K')
    expect(wrapper.text()).toContain('Laptop Biblioteca')
    expect(wrapper.text()).toContain('LFPDPPP')
  })

  it('shows mandatory password change banner (PS-14) and enforces 16+ char minimum for ADMIN', async () => {
    const authStore = useAuthStore()
    authStore.establecerUsuario(adminPerfil.usuario, { requiereCambioPassword: true })

    const fetchMock = vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/v1/auth/csrf') return jsonResponse({ token: 'csrf-pw' })
      if (url === '/api/v1/auth/perfil') {
        return jsonResponse(
          { code: 'CAMBIO_PASSWORD_REQUERIDO', message: 'Debes cambiar tu contraseña.', details: null },
          403,
        )
      }
      if (url === '/api/v1/auth/aviso-privacidad') return jsonResponse(avisoPrivacidadMock)
      if (url === '/api/v1/auth/cambiar-password') return jsonResponse({ message: 'Contraseña actualizada.' })
      return jsonResponse({}, 404)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/cuenta')
    await router.isReady()

    const wrapper = mount(CuentaView, { global: { plugins: [router] } })
    await flushPromises()

    expect(wrapper.text()).toMatch(/obligatorio|cambiar tu contraseña/i)
    expect(wrapper.text()).toContain('16')

    // Too short for admin
    await wrapper.get('input[name="pw_actual"]').setValue('AdminClaveLarga1234')
    await wrapper.get('input[name="pw_nueva"]').setValue('SoloDoce1234')
    await wrapper.get('[data-testid="form-cambiar-password"]').trigger('submit.prevent')
    await flushPromises()
    expect(fetchMock.mock.calls.some(([url]) => String(url) === '/api/v1/auth/cambiar-password')).toBe(false)

    // Valid 16+ chars
    await wrapper.get('input[name="pw_nueva"]').setValue('NuevaClaveAdminSegura16!')
    await wrapper.get('[data-testid="form-cambiar-password"]').trigger('submit.prevent')
    await flushPromises()
    expect(fetchMock.mock.calls.some(([url]) => String(url) === '/api/v1/auth/cambiar-password')).toBe(true)
  })

  it('disables TOTP deactivation for ADMIN (PS-39)', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/v1/auth/perfil') return jsonResponse(adminPerfil)
      if (url === '/api/v1/auth/dispositivos') return jsonResponse(dispositivosMock)
      if (url === '/api/v1/auth/aviso-privacidad') return jsonResponse(avisoPrivacidadMock)
      return jsonResponse({}, 404)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/cuenta')
    await router.isReady()

    const wrapper = mount(CuentaView, { global: { plugins: [router] } })
    await flushPromises()

    const disableBtn = wrapper.find('[data-testid="btn-desactivar-totp"]')
    expect(disableBtn.exists()).toBe(true)
    expect(disableBtn.attributes('disabled')).toBeDefined()
    expect(wrapper.text()).toMatch(/obligatorio|no puede desactivarse/i)
  })

  it('supports email change + OTP confirmation, device revocation, and ARCO submission', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = String(input)
      if (url === '/api/v1/auth/csrf') return jsonResponse({ token: 'csrf-cta' })
      if (url === '/api/v1/auth/perfil') return jsonResponse(clientePerfil)
      if (url === '/api/v1/auth/dispositivos' && (!init?.method || init.method === 'GET')) {
        return jsonResponse(dispositivosMock)
      }
      if (url === '/api/v1/auth/dispositivos/77' && init?.method === 'DELETE') {
        return new Response(null, { status: 204 })
      }
      if (url === '/api/v1/auth/aviso-privacidad') return jsonResponse(avisoPrivacidadMock)
      if (url === '/api/v1/auth/cambiar-correo') return jsonResponse({ message: 'Solicitud procesada.' })
      if (url === '/api/v1/auth/confirmar-correo') return jsonResponse({ message: 'Correo actualizado.' })
      if (url === '/api/v1/auth/arco/solicitar') {
        return jsonResponse(
          {
            id: 501,
            cliente_id: 10,
            tipo: 'CANCELACION',
            estado: 'PENDIENTE',
            motivo: 'Egreso universitario',
            creado_en: '2026-03-10T18:00:00Z',
          },
          201,
        )
      }
      return jsonResponse({}, 404)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/cuenta')
    await router.isReady()

    const wrapper = mount(CuentaView, { global: { plugins: [router] } })
    await flushPromises()

    // Change email + confirm OTP
    await wrapper.get('input[name="correo_password_actual"]').setValue('claveSegura123')
    await wrapper.get('input[name="correo_nuevo"]').setValue('maria2@uni.edu.mx')
    await wrapper.get('[data-testid="form-cambiar-correo"]').trigger('submit.prevent')
    await flushPromises()

    await wrapper.get('input[name="correo_otp"]').setValue('987654')
    await wrapper.get('[data-testid="form-confirmar-correo"]').trigger('submit.prevent')
    await flushPromises()
    expect(wrapper.text()).toContain('Correo actualizado.')

    // Revoke device
    await wrapper.get('[data-testid="revocar-dispositivo-77"]').trigger('click')
    await flushPromises()
    expect(
      fetchMock.mock.calls.some(
        ([url, init]) => url === '/api/v1/auth/dispositivos/77' && init?.method === 'DELETE',
      ),
    ).toBe(true)

    // Submit ARCO request
    await wrapper.get('select[name="arco_tipo"]').setValue('CANCELACION')
    await wrapper.get('textarea[name="arco_motivo"]').setValue('Egreso universitario')
    await wrapper.get('[data-testid="form-arco"]').trigger('submit.prevent')
    await flushPromises()

    const arcoCall = fetchMock.mock.calls.find(([url]) => String(url) === '/api/v1/auth/arco/solicitar')
    expect(JSON.parse(String((arcoCall![1] as RequestInit).body))).toEqual({
      tipo: 'CANCELACION',
      motivo: 'Egreso universitario',
    })
    expect(wrapper.text()).toContain('501')
    expect(wrapper.text()).toContain('PENDIENTE')
  })

  it('displays 409 BAJA_ARCO_BLOQUEADA message clearly', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/v1/auth/csrf') return jsonResponse({ token: 'csrf-arco' })
      if (url === '/api/v1/auth/perfil') return jsonResponse(clientePerfil)
      if (url === '/api/v1/auth/dispositivos') return jsonResponse([])
      if (url === '/api/v1/auth/aviso-privacidad') return jsonResponse(avisoPrivacidadMock)
      if (url === '/api/v1/auth/arco/solicitar') {
        return jsonResponse(
          {
            code: 'BAJA_ARCO_BLOQUEADA',
            message: 'No puedes solicitar baja mientras tengas adeudo fiado pendiente.',
            details: null,
          },
          409,
        )
      }
      return jsonResponse({}, 404)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/cuenta')
    await router.isReady()

    const wrapper = mount(CuentaView, { global: { plugins: [router] } })
    await flushPromises()

    await wrapper.get('select[name="arco_tipo"]').setValue('CANCELACION')
    await wrapper.get('[data-testid="form-arco"]').trigger('submit.prevent')
    await flushPromises()

    expect(wrapper.text()).toContain('No puedes solicitar baja mientras tengas adeudo fiado pendiente.')
  })

  it('resets CSRF cache after cambiarPassword succeeds (PR9-M1)', async () => {
    const authStore = useAuthStore()
    authStore.establecerUsuario(clientePerfil.usuario)

    let csrfFetches = 0
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/v1/auth/csrf') {
        csrfFetches += 1
        return jsonResponse({ token: `csrf-${csrfFetches}` })
      }
      if (url === '/api/v1/auth/perfil') return jsonResponse(clientePerfil)
      if (url === '/api/v1/auth/dispositivos') return jsonResponse([])
      if (url === '/api/v1/auth/aviso-privacidad') return jsonResponse(avisoPrivacidadMock)
      if (url === '/api/v1/auth/cambiar-password') return jsonResponse({ message: 'Contraseña actualizada.' })
      if (url === '/api/v1/auth/cambiar-correo') return jsonResponse({ message: 'OTP enviado.' })
      return jsonResponse({}, 404)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/cuenta')
    await router.isReady()

    const wrapper = mount(CuentaView, { global: { plugins: [router] } })
    await flushPromises()

    await wrapper.get('input[name="pw_actual"]').setValue('claveAnterior123')
    await wrapper.get('input[name="pw_nueva"]').setValue('claveNuevaSegura123')
    await wrapper.get('[data-testid="form-cambiar-password"]').trigger('submit.prevent')
    await flushPromises()

    // Subsequent mutating request MUST re-fetch CSRF because password change rotated session
    await wrapper.get('input[name="correo_password_actual"]').setValue('claveNuevaSegura123')
    await wrapper.get('input[name="correo_nuevo"]').setValue('maria2@uni.edu.mx')
    await wrapper.get('[data-testid="form-cambiar-correo"]').trigger('submit.prevent')
    await flushPromises()

    expect(csrfFetches).toBeGreaterThanOrEqual(2)
  })

  it('shows progreso_rehab even while blocked (RN-18), guards otpauth:// scheme, and handles PS-14 reload without usuario', async () => {
    const blockedPerfil: PerfilResponse = {
      ...clientePerfil,
      bloqueo_compras: true,
      bloqueo_apartados_pedidos: true,
      progreso_rehab_compras: 2,
      progreso_rehab_apartados: 3,
      usuario: {
        ...clientePerfil.usuario,
        totp_activo: false,
      },
    }

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/v1/auth/csrf') return jsonResponse({ token: 'csrf-1' })
      if (url === '/api/v1/auth/perfil') return jsonResponse(blockedPerfil)
      if (url === '/api/v1/auth/dispositivos') return jsonResponse([])
      if (url === '/api/v1/auth/aviso-privacidad') return jsonResponse(avisoPrivacidadMock)
      if (url === '/api/v1/auth/totp/configurar') {
        return jsonResponse({
          secreto_base32: 'JBSWY3DPEHPK3PXP',
          otpauth_uri: 'javascript:alert(1)',
        })
      }
      return jsonResponse({}, 404)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/cuenta')
    await router.isReady()

    const wrapper = mount(CuentaView, { global: { plugins: [router] } })
    await flushPromises()

    expect(wrapper.text()).toContain('Rehab: 2')
    expect(wrapper.text()).toContain('Rehab: 3')

    // Invalid otpauth:// URI must not render anchor
    await wrapper.get('input[name="totp_pw_actual"]').setValue('claveSegura123')
    await wrapper.get('form[data-testid="form-totp-configurar"]').trigger('submit.prevent')
    await flushPromises()
    expect(wrapper.find('a[href^="javascript:"]').exists()).toBe(false)
    wrapper.unmount()

    // PS-14 reload with usuario === null
    const authStore = useAuthStore()
    authStore.limpiarSesion()
    authStore.requiereCambioPassword = true
    authStore.inicializado = true

    const fetchMock = vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/v1/auth/perfil') {
        return jsonResponse(
          { code: 'CAMBIO_PASSWORD_REQUERIDO', message: 'Debes cambiar tu contraseña.', details: null },
          403,
        )
      }
      if (url === '/api/v1/auth/aviso-privacidad') return jsonResponse(avisoPrivacidadMock)
      return jsonResponse({}, 404)
    })
    fetchMock.mockClear()

    const wrapperReload = mount(CuentaView, { global: { plugins: [router] } })
    await flushPromises()

    // Avoid duplicate cargarPerfil() call when already initialized under PS-14
    expect(fetchMock.mock.calls.filter(([url]) => String(url) === '/api/v1/auth/perfil').length).toBe(0)
    // Show guidance for both ADMIN (16) and CLIENTE (8) when role is unknown, never claiming CLIENTE
    expect(wrapperReload.text()).toContain('16')
    expect(wrapperReload.text()).toContain('ADMIN')
    expect(wrapperReload.text()).not.toContain('para tu cuenta de cliente')
    const headerBadges = wrapperReload.find('h2').element.closest('.space-y-5')?.textContent ?? ''
    expect(headerBadges).not.toContain('CLIENTE')
    // Secondary forms must be disabled while PS-14 is active
    expect((wrapperReload.get('input[name="correo_nuevo"]').element as HTMLInputElement).disabled).toBe(true)
    expect((wrapperReload.get('select[name="arco_tipo"]').element as HTMLSelectElement).disabled).toBe(true)
    expect(wrapperReload.get('input[name="totp_pw_actual"]').attributes('disabled')).toBeDefined()
  })

  it('shows Retry-After on 429 in CuentaView password change', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/v1/auth/csrf') return jsonResponse({ token: 'csrf-429' })
      if (url === '/api/v1/auth/perfil') return jsonResponse(clientePerfil)
      if (url === '/api/v1/auth/dispositivos') return jsonResponse([])
      if (url === '/api/v1/auth/aviso-privacidad') return jsonResponse(avisoPrivacidadMock)
      if (url === '/api/v1/auth/cambiar-password') {
        return new Response(
          JSON.stringify({ code: 'LIMITE_EXCEDIDO', message: 'Demasiados intentos.', details: null }),
          {
            status: 429,
            headers: { 'content-type': 'application/json', 'Retry-After': '30' },
          },
        )
      }
      return jsonResponse({}, 404)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/cuenta')
    await router.isReady()

    const wrapper = mount(CuentaView, { global: { plugins: [router] } })
    await flushPromises()

    await wrapper.get('input[name="pw_actual"]').setValue('claveAnterior123')
    await wrapper.get('input[name="pw_nueva"]').setValue('claveNuevaSegura123')
    await wrapper.get('[data-testid="form-cambiar-password"]').trigger('submit.prevent')
    await flushPromises()

    expect(wrapper.text()).toContain('30')
  })

  it('renders Rehab: 0 when blocked and progreso_rehab values are 0', async () => {
    const blockedZero: PerfilResponse = {
      ...clientePerfil,
      bloqueo_compras: true,
      bloqueo_apartados_pedidos: true,
      progreso_rehab_compras: 0,
      progreso_rehab_apartados: 0,
    }
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input)
      if (url === '/api/v1/auth/perfil') return jsonResponse(blockedZero)
      if (url === '/api/v1/auth/dispositivos') return jsonResponse([])
      if (url === '/api/v1/auth/aviso-privacidad') return jsonResponse(avisoPrivacidadMock)
      return jsonResponse({}, 404)
    })

    const router = createAppRouter(createMemoryHistory())
    await router.push('/cuenta')
    await router.isReady()

    const wrapper = mount(CuentaView, { global: { plugins: [router] } })
    await flushPromises()

    const matches = wrapper.text().match(/Rehab:\s*0/g) ?? []
    expect(matches).toHaveLength(2)
  })
})
