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
    if (disableBtn.exists()) {
      expect(disableBtn.attributes('disabled')).toBeDefined()
    }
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
})
