import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { resetCsrfCache } from '@/shared/api/client'
import CuentasView from '@/features/admin/CuentasView.vue'
import FinanzasView from '@/features/admin/FinanzasView.vue'
import OutboxView from '@/features/admin/OutboxView.vue'
import { generateIdempotencyKey, lineTotalCentavos, parsePesosToCentavos } from '@/features/admin/helpers'

function jsonResponse(body: unknown, init: ResponseInit = {}): Response {
  return new Response(JSON.stringify(body), {
    status: init.status ?? 200,
    headers: {
      'content-type': 'application/json',
      ...init.headers,
    },
  })
}

function parseJsonBody(init?: RequestInit): Record<string, unknown> {
  if (typeof init?.body !== 'string') {
    return {}
  }
  return JSON.parse(init.body) as Record<string, unknown>
}

describe('T15 Admin Helpers & Views - Cuentas, Finanzas, Outbox', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    resetCsrfCache()
  })

  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('parses pesos strings into exact integer centavos without floating point drift', () => {
    expect(parsePesosToCentavos('19.99')).toBe(1999)
    expect(parsePesosToCentavos('0.1')).toBe(10)
    expect(parsePesosToCentavos('120')).toBe(12000)
    expect(parsePesosToCentavos('0')).toBe(0)
    expect(parsePesosToCentavos('12.345')).toBeNull()
    expect(parsePesosToCentavos('-5')).toBeNull()
    expect(parsePesosToCentavos('abc')).toBeNull()
    expect(lineTotalCentavos(1999, 3)).toBe(5997)
  })

  it('CuentasView enforces 3 PS-46 proofs, clears totp_admin after submit, handles pending & ARCO actions', async () => {
    let resetPasswordPayload: Record<string, unknown> | null = null
    let resolveArcoPayload: Record<string, unknown> | null = null
    let correoCorregido = false
    let pendienteEliminada = false

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = typeof input === 'string' ? input : input.toString()
      const method = init?.method ?? 'GET'
      if (url === '/api/v1/auth/csrf') {
        return jsonResponse({ token: 'csrf-cta' })
      }
      if (url.startsWith('/api/v1/admin/cuentas/arco/') && url.endsWith('/resolver')) {
        resolveArcoPayload = parseJsonBody(init)
        return jsonResponse({
          id: 30,
          cliente_id: 2,
          tipo: 'CANCELACION',
          estado: 'APROBADA',
          motivo: 'Solicitud válida',
          tiene_strikes_activos: false,
          creado_en: '2026-12-27T12:00:00Z',
        })
      }
      if (url.startsWith('/api/v1/admin/cuentas/arco')) {
        return jsonResponse({
          total: 1,
          page: 1,
          page_size: 20,
          items: [
            {
              id: 30,
              cliente_id: 2,
              tipo: 'CANCELACION',
              estado: 'PENDIENTE',
              motivo: 'Ya no usaré la app',
              tiene_strikes_activos: true,
              creado_en: '2026-12-27T12:00:00Z',
            },
          ],
        })
      }
      if (url === '/api/v1/admin/cuentas/20/restablecer-password' && method === 'POST') {
        resetPasswordPayload = parseJsonBody(init)
        return jsonResponse({ password_temporal: 'Tmp#987654', debe_cambiar_password: true })
      }
      if (url === '/api/v1/admin/cuentas/21/corregir-correo' && method === 'PATCH') {
        correoCorregido = true
        return jsonResponse({ message: 'Correo actualizado.' })
      }
      if (url === '/api/v1/admin/cuentas/21/pendiente' && method === 'DELETE') {
        pendienteEliminada = true
        return new Response(null, { status: 204 })
      }
      if (url.startsWith('/api/v1/admin/cuentas') && method === 'GET') {
        return jsonResponse({
          total: 2,
          page: 1,
          page_size: 20,
          items: [
            {
              cuenta_id: 20,
              usuario_id: 200,
              cliente_id: 2,
              username: 'ana.lopez',
              nombre: 'Ana López',
              email: 'ana@uni.mx',
              rol: 'CLIENTE',
              correo_verificado: true,
              totp_activo: true,
              activo: true,
              strikes_compras: 0,
              strikes_apartados_pedidos: 0,
              bloqueo_compras: false,
              bloqueo_apartados_pedidos: false,
              adeudo_fiado_centavos: 0,
              puntos_disponibles: 10,
            },
            {
              cuenta_id: 21,
              usuario_id: 201,
              cliente_id: 3,
              username: 'luis.p',
              nombre: 'Luis Pérez',
              email: 'luis@typo.mx',
              rol: 'CLIENTE',
              correo_verificado: false,
              verificacion_expira_en: '2026-12-28T12:00:00Z',
              totp_activo: false,
              activo: true,
              strikes_compras: 0,
              strikes_apartados_pedidos: 0,
              bloqueo_compras: false,
              bloqueo_apartados_pedidos: false,
              adeudo_fiado_centavos: 0,
              puntos_disponibles: 0,
            },
          ],
        })
      }
      return jsonResponse({ code: 'NOT_FOUND', message: url, details: null }, { status: 404 })
    })

    const wrapper = mount(CuentasView)
    await flushPromises()

    expect(wrapper.text()).toContain('Ana López')
    expect(wrapper.text()).toContain('Luis Pérez')

    // Pending actions
    await wrapper.get('[data-testid="cta-fix-email-21"]').trigger('click')
    await wrapper.get('[data-testid="cta-new-email"]').setValue('luis@uni.mx')
    await wrapper.get('[data-testid="cta-fix-email-submit"]').trigger('click')
    await flushPromises()
    expect(correoCorregido).toBe(true)

    await wrapper.get('[data-testid="cta-del-pendiente-21"]').trigger('click')
    await wrapper.get('[data-testid="cta-del-confirm"]').trigger('click')
    await flushPromises()
    expect(pendienteEliminada).toBe(true)

    // PS-46 manual password recovery modal
    await wrapper.get('[data-testid="cta-reset-pwd-20"]').trigger('click')
    const submitBtn = wrapper.get('[data-testid="cta-rec-submit"]')
    expect(submitBtn.attributes('disabled')).toBeDefined()

    await wrapper.get('[data-testid="cta-rec-presencial"]').setValue(true)
    await wrapper.get('[data-testid="cta-rec-motivo"]').setValue('Identidad verificada con credencial')
    await wrapper.get('[data-testid="cta-rec-totp"]').setValue('123456')
    expect(submitBtn.attributes('disabled')).toBeUndefined()

    await wrapper.get('form').trigger('submit')
    await flushPromises()

    expect(resetPasswordPayload).toEqual({
      identidad_verificada_presencial: true,
      motivo: 'Identidad verificada con credencial',
      codigo_totp_admin: '123456',
    })
    expect(wrapper.text()).toContain('Tmp#987654')

    // Reopen modal and assert totp_admin input is cleared from memory
    await wrapper.get('[data-testid="cta-rec-close"]').trigger('click')
    await wrapper.get('[data-testid="cta-reset-pwd-20"]').trigger('click')
    expect((wrapper.get('[data-testid="cta-rec-totp"]').element as HTMLInputElement).value).toBe('')
    await wrapper.get('[data-testid="cta-rec-close"]').trigger('click')

    // ARCO tab
    await wrapper.get('[data-testid="cta-tab-arco"]').trigger('click')
    await flushPromises()
    expect(wrapper.text()).toContain('CANCELACION')
    await wrapper.get('[data-testid="arco-open-30"]').trigger('click')
    await wrapper.get('[data-testid="arco-decision"]').setValue('APROBAR')
    await wrapper.get('[data-testid="arco-motivo"]').setValue('Solicitud válida')
    await wrapper.get('[data-testid="arco-submit"]').trigger('click')
    await flushPromises()
    expect(resolveArcoPayload).toEqual({
      decision: 'APROBAR',
      motivo: 'Solicitud válida',
    })
  })

  it('FinanzasView separates Pérdida por merma from Ganancia neta base and loads all 4 tabs', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = typeof input === 'string' ? input : input.toString()
      if (url.startsWith('/api/v1/admin/reportes/diario')) {
        return jsonResponse({
          fecha: '2026-12-27',
          total_recaudado_centavos: 50000,
          efectivo_centavos: 30000,
          tarjeta_terminal_centavos: 12000,
          transferencia_centavos: 8000,
          fiado_por_cobrar_centavos: 0,
          ordenes_entregadas: 12,
          anulaciones: 1,
        })
      }
      if (url.startsWith('/api/v1/admin/reportes/periodo')) {
        return jsonResponse({
          desde: '2026-12-21',
          hasta: '2026-12-27',
          total_recaudado_centavos: 200000,
          cogs_centavos: 90000,
          costo_recompensas_canjeadas_centavos: 0,
          perdida_incobrables_centavos: 0,
          ganancia_neta_centavos: 110000,
          perdida_merma_informativa_centavos: 4500,
          autoconsumo_informativo_centavos: 1500,
        })
      }
      if (url.startsWith('/api/v1/admin/reportes/rotacion')) {
        return jsonResponse([
          {
            producto_id: 10,
            nombre: 'Café Americano',
            unidades_vendidas: 40,
            ingresos_centavos: 80000,
          },
        ])
      }
      if (url.startsWith('/api/v1/admin/reportes/auditoria')) {
        return jsonResponse({
          total: 1,
          page: 1,
          page_size: 20,
          items: [
            {
              id: 500,
              actor_id: 1,
              actor_sistema: null,
              accion: 'CONFIG_UPDATE',
              entidad: 'configuracion_sistema',
              entidad_id: 1,
              motivo: 'Cambio de punto',
              creado_en: '2026-12-27T14:00:00Z',
            },
          ],
        })
      }
      return jsonResponse({ code: 'NOT_FOUND', message: url, details: null }, { status: 404 })
    })

    const wrapper = mount(FinanzasView)
    await flushPromises()
    expect(wrapper.text()).toContain('$500.00')
    expect(wrapper.text()).toContain('$300.00')

    await wrapper.get('[data-testid="fin-tab-periodo"]').trigger('click')
    await flushPromises()
    expect(wrapper.text()).toContain('$2,000.00')
    expect(wrapper.text()).toContain('$900.00')
    expect(wrapper.text()).toContain('$1,100.00')
    expect(wrapper.text()).toContain('Pérdida por merma')
    expect(wrapper.text()).toContain('$45.00')

    await wrapper.get('[data-testid="fin-tab-rotacion"]').trigger('click')
    await flushPromises()
    expect(wrapper.text()).toContain('Café Americano')

    await wrapper.get('[data-testid="fin-tab-auditoria"]').trigger('click')
    await flushPromises()
    expect(wrapper.text()).toContain('CONFIG_UPDATE')
  })

  it('OutboxView renders provider quotas, P1/P2 messages, filters by estado and refreshes', async () => {
    const requestedUrls: string[] = []
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = typeof input === 'string' ? input : input.toString()
      requestedUrls.push(url)
      return jsonResponse({
        total: 1,
        page: 1,
        page_size: 20,
        proveedores: [
          {
            proveedor: 'Brevo',
            enviados_hoy: 12,
            limite_diario: 300,
            enviados_mes: 120,
            limite_mensual: 9000,
            cuota_agotada_hasta: null,
          },
        ],
        items: [
          {
            id: 91,
            plantilla: 'OTP_REGISTRO',
            prioridad: 'P1',
            estado: 'FALLIDO',
            intentos: 3,
            ultimo_error: 'Timeout SMTP',
            creado_en: '2026-12-27T13:00:00Z',
            enviado_en: null,
          },
        ],
      })
    })

    const wrapper = mount(OutboxView)
    await flushPromises()

    expect(wrapper.text()).toContain('Brevo')
    expect(wrapper.text()).toContain('12 / 300')
    expect(wrapper.text()).toContain('OTP_REGISTRO')
    expect(wrapper.text()).toContain('P1')
    expect(wrapper.text()).toContain('FALLIDO')
    expect(wrapper.text()).toContain('Timeout SMTP')

    await wrapper.get('[data-testid="outbox-filter-estado"]').setValue('FALLIDO')
    await flushPromises()
    expect(requestedUrls.some((u) => u.includes('estado=FALLIDO'))).toBe(true)

    const countBefore = requestedUrls.length
    await wrapper.get('[data-testid="outbox-refresh"]').trigger('click')
    await flushPromises()
    expect(requestedUrls.length).toBe(countBefore + 1)
  })

  it('generateIdempotencyKey fallback returns strict RFC 4122 UUID v4 when randomUUID is unavailable', () => {
    const originalCrypto = globalThis.crypto
    const stubCrypto = {
      getRandomValues: (arr: Uint8Array) => {
        for (let i = 0; i < arr.length; i += 1) {
          arr[i] = (i * 17 + 0xff) & 0xff
        }
        return arr
      },
    }
    Object.defineProperty(globalThis, 'crypto', { value: stubCrypto, configurable: true })
    try {
      const key = generateIdempotencyKey()
      expect(key).toMatch(/^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/)
    } finally {
      Object.defineProperty(globalThis, 'crypto', { value: originalCrypto, configurable: true })
    }
  })

  it('CuentasView reloads accounts after reiniciar-totp and renders modal errors inside dialog', async () => {
    let getCuentasCount = 0
    let totpResetDone = false

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = typeof input === 'string' ? input : input.toString()
      const method = init?.method ?? 'GET'
      if (url === '/api/v1/auth/csrf') {
        return jsonResponse({ token: 'csrf-cta2' })
      }
      if (url === '/api/v1/admin/cuentas/20/reiniciar-totp' && method === 'POST') {
        totpResetDone = true
        return new Response(null, { status: 204 })
      }
      if (url === '/api/v1/admin/cuentas/21/corregir-correo' && method === 'PATCH') {
        return jsonResponse(
          { code: 'EMAIL_INVALIDO', message: 'El correo ya está registrado', details: null },
          { status: 409 },
        )
      }
      if (url.startsWith('/api/v1/admin/cuentas') && method === 'GET') {
        getCuentasCount += 1
        return jsonResponse({
          total: 2,
          page: 1,
          page_size: 20,
          items: [
            {
              cuenta_id: 20, usuario_id: 200, cliente_id: 2, username: 'ana.lopez',
              nombre: 'Ana López', email: 'ana@uni.mx', rol: 'CLIENTE',
              correo_verificado: true, totp_activo: !totpResetDone, activo: true,
              strikes_compras: 0, strikes_apartados_pedidos: 0,
              bloqueo_compras: false, bloqueo_apartados_pedidos: false,
              adeudo_fiado_centavos: 0, puntos_disponibles: 10,
            },
            {
              cuenta_id: 21, usuario_id: 201, cliente_id: 3, username: 'luis.p',
              nombre: 'Luis Pérez', email: 'luis@typo.mx', rol: 'CLIENTE',
              correo_verificado: false, totp_activo: false, activo: false,
              strikes_compras: 0, strikes_apartados_pedidos: 0,
              bloqueo_compras: false, bloqueo_apartados_pedidos: false,
              adeudo_fiado_centavos: 0, puntos_disponibles: 0,
            },
          ],
        })
      }
      return jsonResponse({ code: 'NOT_FOUND', message: url, details: null }, { status: 404 })
    })

    const wrapper = mount(CuentasView)
    await flushPromises()
    expect(getCuentasCount).toBe(1)
    expect(wrapper.text()).toContain('Inactiva')

    // Error on pending email fix must render INSIDE the modal dialog
    await wrapper.get('[data-testid="cta-fix-email-21"]').trigger('click')
    await wrapper.get('[data-testid="cta-new-email"]').setValue('ocupado@uni.mx')
    await wrapper.get('[data-testid="cta-fix-email-submit"]').trigger('click')
    await flushPromises()
    const dialog = wrapper.get('[role="dialog"]')
    expect(dialog.get('[role="alert"]').text()).toContain('El correo ya está registrado')
    await dialog.find('button').trigger('click')

    // reiniciar-totp must reload accounts so TOTP badge updates immediately
    await wrapper.get('[data-testid="cta-reset-totp-20"]').trigger('click')
    await wrapper.get('[data-testid="cta-rec-presencial"]').setValue(true)
    await wrapper.get('[data-testid="cta-rec-motivo"]').setValue('Perdió su dispositivo')
    await wrapper.get('[data-testid="cta-rec-totp"]').setValue('654321')
    await wrapper.get('form').trigger('submit')
    await flushPromises()

    expect(totpResetDone).toBe(true)
    expect(getCuentasCount).toBe(2)
  })

  it('FinanzasView does not render Auditoria pagination inside Rotacion tab after loading Auditoria > 20', async () => {
    const requestedUrls: string[] = []
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = typeof input === 'string' ? input : input.toString()
      requestedUrls.push(url)
      if (url.startsWith('/api/v1/admin/reportes/diario')) {
        return jsonResponse({
          fecha: '2026-12-27', total_recaudado_centavos: 1000, efectivo_centavos: 1000,
          tarjeta_terminal_centavos: 0, transferencia_centavos: 0, fiado_por_cobrar_centavos: 0,
          ordenes_entregadas: 1, anulaciones: 0,
        })
      }
      if (url.startsWith('/api/v1/admin/reportes/auditoria')) {
        return jsonResponse({
          total: 45, page: 1, page_size: 20,
          items: [
            { id: 1, actor_id: 1, actor_sistema: null, accion: 'TEST', entidad: 'cfg', entidad_id: 1, motivo: 'm', creado_en: '2026-12-27T12:00:00Z' },
          ],
        })
      }
      if (url.startsWith('/api/v1/admin/reportes/rotacion')) {
        return jsonResponse([
          { producto_id: 10, nombre: 'Café Americano', unidades_vendidas: 40, ingresos_centavos: 80000 },
        ])
      }
      return jsonResponse({ code: 'NOT_FOUND', message: url, details: null }, { status: 404 })
    })

    const wrapper = mount(FinanzasView)
    await flushPromises()

    await wrapper.get('[data-testid="fin-tab-auditoria"]').trigger('click')
    await flushPromises()
    expect(wrapper.text()).toContain('Página 1 de 3')

    const audCallsBefore = requestedUrls.filter((u) => u.startsWith('/api/v1/admin/reportes/auditoria')).length
    await wrapper.get('[data-testid="fin-tab-rotacion"]').trigger('click')
    await flushPromises()

    const rotacionSection = wrapper.get('[data-testid="fin-sec-rotacion"]')
    expect(rotacionSection.text()).toContain('Café Americano')
    expect(rotacionSection.text()).not.toContain('Página')
    expect(rotacionSection.text()).not.toContain('Siguiente')
    expect(rotacionSection.text()).not.toContain('Anterior')
    expect(requestedUrls.filter((u) => u.startsWith('/api/v1/admin/reportes/auditoria')).length).toBe(audCallsBefore)
  })

  it('FinanzasView resets loading and invalidates in-flight request when validation fails on tab switch', async () => {
    let rejectDiario: ((reason?: unknown) => void) | null = null
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString()
      if (url.startsWith('/api/v1/admin/reportes/diario')) {
        return new Promise<Response>((_resolve, reject) => {
          rejectDiario = reject
        })
      }
      return Promise.resolve(jsonResponse({ code: 'NOT_FOUND', message: url, details: null }, { status: 404 }))
    })

    const wrapper = mount(FinanzasView)
    await flushPromises()

    // Trigger validation error on Periodo while Diario is still in-flight
    await wrapper.get('#fin-per-desde').setValue('2026-12-27')
    await wrapper.get('#fin-per-hasta').setValue('2026-12-20')
    await wrapper.get('[data-testid="fin-tab-periodo"]').trigger('click')
    await flushPromises()

    const alertText = wrapper.get('[role="alert"]').text()
    expect(alertText).toMatch(/posterior/i)
    const refreshBtn = wrapper.findAll('button').find((b) => b.text().includes('Actualizar'))
    expect(refreshBtn?.attributes('disabled')).toBeUndefined()

    // Late rejection from Diario must NOT overwrite Periodo validation error
    expect(rejectDiario).not.toBeNull()
    rejectDiario!(new Error('Fallo tardío diario'))
    await flushPromises()
    expect(wrapper.get('[role="alert"]').text()).toBe(alertText)
  })

  it('CuentasView resets to page 1 on search clear, avoids stale page error after modal close, and traps/restores modal focus on Escape', async () => {
    const requestedUrls: string[] = []
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = typeof input === 'string' ? input : input.toString()
      const method = init?.method ?? 'GET'
      requestedUrls.push(url)
      if (url === '/api/v1/auth/csrf') {
        return jsonResponse({ token: 'csrf-cta3' })
      }
      if (url === '/api/v1/admin/cuentas/21/corregir-correo' && method === 'PATCH') {
        return jsonResponse(
          { code: 'EMAIL_INVALIDO', message: 'Correo duplicado en modal', details: null },
          { status: 409 },
        )
      }
      if (url.startsWith('/api/v1/admin/cuentas') && method === 'GET') {
        const parsed = new URL(url, 'http://localhost')
        const page = Number(parsed.searchParams.get('page') ?? '1')
        return jsonResponse({
          total: 40,
          page,
          page_size: 20,
          items: [
            {
              cuenta_id: 21, usuario_id: 201, cliente_id: 3, username: 'luis.p',
              nombre: 'Luis Pérez', email: 'luis@typo.mx', rol: 'CLIENTE',
              correo_verificado: false, totp_activo: false, activo: true,
              strikes_compras: 0, strikes_apartados_pedidos: 0,
              bloqueo_compras: false, bloqueo_apartados_pedidos: false,
              adeudo_fiado_centavos: 0, puntos_disponibles: 0,
            },
          ],
        })
      }
      return jsonResponse({ code: 'NOT_FOUND', message: url, details: null }, { status: 404 })
    })

    const wrapper = mount(CuentasView, { attachTo: document.body })
    try {
      await flushPromises()

      // Go to page 2 then clear search -> must request page=1
      const nextBtn = wrapper.findAll('button').find((b) => b.text().trim() === 'Siguiente')
      expect(nextBtn).toBeDefined()
      await nextBtn!.trigger('click')
      await flushPromises()
      expect(wrapper.text()).toContain('Página 2 de 2')

      const searchInput = wrapper.get('input[type="search"]')
      await searchInput.setValue('luis')
      const clearBtn = wrapper.findAll('button').find((b) => (b.attributes('aria-label') ?? '').toLowerCase().includes('limpiar'))
      expect(clearBtn).toBeDefined()
      await clearBtn!.trigger('click')
      await flushPromises()
      const lastCuentasUrl = requestedUrls.filter((u) => u.startsWith('/api/v1/admin/cuentas?')).at(-1)
      expect(lastCuentasUrl).toContain('page=1')

      // Open modal -> focus moves inside dialog; error stays modal-only; Escape closes & restores focus
      const trigger = wrapper.get('[data-testid="cta-fix-email-21"]')
      ;(trigger.element as HTMLButtonElement).focus()
      await trigger.trigger('click')
      await flushPromises()

      const dialog = wrapper.get('[role="dialog"]')
      expect(dialog.element.contains(document.activeElement)).toBe(true)

      await wrapper.get('[data-testid="cta-new-email"]').setValue('dup@uni.mx')
      await wrapper.get('[data-testid="cta-fix-email-submit"]').trigger('click')
      await flushPromises()
      expect(dialog.get('[role="alert"]').text()).toContain('Correo duplicado en modal')

      document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))
      await flushPromises()
      expect(wrapper.find('[role="dialog"]').exists()).toBe(false)
      expect(wrapper.find('[role="alert"]').exists()).toBe(false)
      expect(document.activeElement).toBe(trigger.element)
    } finally {
      wrapper.unmount()
    }
  })
})
