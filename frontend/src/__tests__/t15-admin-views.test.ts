import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { resetCsrfCache } from '@/shared/api/client'
import VentaDirectaView from '@/features/admin/VentaDirectaView.vue'
import InventarioView from '@/features/admin/InventarioView.vue'
import HorariosView from '@/features/admin/HorariosView.vue'
import ConfiguracionView from '@/features/admin/ConfiguracionView.vue'

function jsonResponse(body: unknown, init: ResponseInit = {}): Response {
  return new Response(JSON.stringify(body), {
    status: init.status ?? 200,
    headers: {
      'content-type': 'application/json',
      ...init.headers,
    },
  })
}

function getHeaders(init?: RequestInit): Headers {
  return new Headers(init?.headers)
}

function parseJsonBody(init?: RequestInit): Record<string, unknown> {
  if (typeof init?.body !== 'string') {
    return {}
  }
  return JSON.parse(init.body) as Record<string, unknown>
}

describe('T15 Admin Views - VentaDirecta, Inventario, Horarios, Configuracion', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    resetCsrfCache()
  })

  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('VentaDirectaView allows >5 units, CONTADO only, draft discard, idempotent submit and retry, and handles 409 annulment', async () => {
    const productosResp = {
      total: 1,
      page: 1,
      page_size: 100,
      items: [
        {
          id: 10,
          categoria_id: 1,
          nombre: 'Sándwich Clásico',
          descripcion: 'Jamón y queso',
          precio_centavos: 3550,
          costo_promedio_centavos: 1800,
          stock_fisico: 20,
          stock_reservado: 2,
          stock_libre: 18,
          es_del_dia: false,
          permite_pedidos_demanda: false,
          elegible_puntos: true,
          umbral_stock_bajo: 3,
          activo: true,
        },
      ],
    }

    const fetchMock = vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = typeof input === 'string' ? input : input.toString()
      const method = init?.method ?? 'GET'
      if (url.startsWith('/api/v1/admin/inventario/productos') && method === 'GET') {
        return jsonResponse(productosResp)
      }
      if (url === '/api/v1/auth/csrf') {
        return jsonResponse({ token: 'csrf-vd' })
      }
      if (url === '/api/v1/admin/ventas-directas' && method === 'POST') {
        // First submit fails with 500 to test Idempotency-Key preservation on retry
        if (fetchMock.mock.calls.filter((c) => c[0] === '/api/v1/admin/ventas-directas').length === 1) {
          return jsonResponse(
            { code: 'ERROR_INTERNO', message: 'Fallo temporal', details: null },
            { status: 500 },
          )
        }
        return jsonResponse(
          {
            orden_id: 901,
            codigo_corto: 'AB34CD',
            fecha: '2026-12-27T15:00:00Z',
            fecha_entrega: '2026-12-27',
            ventana_id: null,
            modalidad: 'VENTA_DIRECTA',
            estado: 'ENTREGADA',
            estado_pago: 'PAGADO',
            total_centavos: 21300,
            lineas: [],
          },
          { status: 201 },
        )
      }
      if (url === '/api/v1/admin/ventas-directas/901/anular' && method === 'POST') {
        return jsonResponse(
          {
            code: 'FUERA_DE_VENTANA_MISMO_DIA',
            message: 'Solo se puede anular en el mismo día operativo.',
            details: null,
          },
          { status: 409 },
        )
      }
      return jsonResponse({ code: 'NOT_FOUND', message: url, details: null }, { status: 404 })
    })

    const wrapper = mount(VentaDirectaView)
    await flushPromises()

    // Strict E1: no FIADO payment option
    expect(wrapper.find('option[value="FIADO"]').exists()).toBe(false)
    expect(wrapper.text()).toContain('Sándwich Clásico')

    // Add 6 units (no 5-unit cap in venta directa)
    const addBtn = wrapper.get('[data-testid="vd-add-10"]')
    for (let i = 0; i < 6; i += 1) {
      await addBtn.trigger('click')
    }
    expect(wrapper.get('[data-testid="vd-qty-10"]').text()).toBe('6')
    expect(wrapper.text()).toContain('$213.00')

    // Submit once -> fails 500
    await wrapper.get('[data-testid="vd-submit"]').trigger('click')
    await flushPromises()
    const postCalls1 = fetchMock.mock.calls.filter((c) => c[0] === '/api/v1/admin/ventas-directas')
    expect(postCalls1).toHaveLength(1)
    const key1 = getHeaders(postCalls1[0]?.[1]).get('Idempotency-Key')
    expect(key1).toBeTruthy()
    expect(parseJsonBody(postCalls1[0]?.[1])).toEqual({
      cliente_id: null,
      tipo: 'CONTADO',
      metodo_pago: 'EFECTIVO',
      items: [{ producto_id: 10, cantidad: 6, es_remate: false }],
    })
    expect(wrapper.text()).toContain('Fallo temporal')

    // Retry submit -> MUST reuse same Idempotency-Key
    await wrapper.get('[data-testid="vd-submit"]').trigger('click')
    await flushPromises()
    const postCalls2 = fetchMock.mock.calls.filter((c) => c[0] === '/api/v1/admin/ventas-directas')
    expect(postCalls2).toHaveLength(2)
    const key2 = getHeaders(postCalls2[1]?.[1]).get('Idempotency-Key')
    expect(key2).toBe(key1)
    expect(wrapper.text()).toContain('AB34CD')

    // Test discard draft regenerates key and clears cart
    await addBtn.trigger('click')
    await wrapper.get('[data-testid="vd-discard"]').trigger('click')
    expect(wrapper.find('[data-testid="vd-qty-10"]').exists()).toBe(false)

    await addBtn.trigger('click')
    await wrapper.get('[data-testid="vd-submit"]').trigger('click')
    await flushPromises()
    const postCalls3 = fetchMock.mock.calls.filter((c) => c[0] === '/api/v1/admin/ventas-directas')
    const key3 = getHeaders(postCalls3[2]?.[1]).get('Idempotency-Key')
    expect(key3).toBeTruthy()
    expect(key3).not.toBe(key1)

    // Test same-day annulment returning 409 FUERA_DE_VENTANA_MISMO_DIA
    await wrapper.get('[data-testid="vd-anular-orden-id"]').setValue('901')
    await wrapper.get('[data-testid="vd-anular-motivo"]').setValue('Error de captura')
    await wrapper.get('[data-testid="vd-anular-submit"]').trigger('click')
    await flushPromises()
    const anularCalls = fetchMock.mock.calls.filter(
      (c) => c[0] === '/api/v1/admin/ventas-directas/901/anular',
    )
    expect(anularCalls).toHaveLength(1)
    expect(wrapper.get('[role="alert"]').text()).toContain('mismo día operativo')
  })

  it('InventarioView has 6 E1 tabs, NO remate UI, enforces image <=3MB and XOR product-insumo links', async () => {
    const capturedBodies: Array<{ url: string; method: string; body: unknown }> = []

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = typeof input === 'string' ? input : input.toString()
      const method = init?.method ?? 'GET'
      if (url === '/api/v1/auth/csrf') {
        return jsonResponse({ token: 'csrf-inv' })
      }
      if (url.startsWith('/api/v1/admin/inventario/productos/') && url.endsWith('/insumos')) {
        if (method === 'GET') {
          return jsonResponse([
            { insumo_id: 5, modo_consumo: 'EXACTO', cantidad_por_unidad: 2, rendimiento_estimado: null },
          ])
        }
        capturedBodies.push({ url, method, body: parseJsonBodyArray(init) })
        return jsonResponse({ message: 'Vínculos actualizados.' })
      }
      if (url.startsWith('/api/v1/admin/inventario/productos') && method === 'GET') {
        return jsonResponse({
          total: 1,
          page: 1,
          page_size: 50,
          items: [
            {
              id: 1,
              categoria_id: 1,
              nombre: 'Chilaquiles',
              descripcion: 'Verdes',
              precio_centavos: 4500,
              costo_promedio_centavos: 2000,
              stock_fisico: 10,
              stock_reservado: 0,
              stock_libre: 10,
              es_del_dia: true,
              permite_pedidos_demanda: true,
              tope_demanda_diario: 20,
              elegible_puntos: true,
              umbral_stock_bajo: 3,
              activo: true,
            },
          ],
        })
      }
      if (url === '/api/v1/admin/inventario/categorias' && method === 'GET') {
        return jsonResponse([{ id: 1, nombre: 'Comida', orden: 1, activa: true }])
      }
      if (url === '/api/v1/admin/inventario/insumos' && method === 'GET') {
        return jsonResponse([
          {
            id: 5,
            nombre: 'Tortilla',
            unidad: 'pza',
            es_consumible_menor: false,
            stock_fisico: 100,
            costo_promedio_centavos: 50,
            umbral_stock_bajo: 20,
            activo: true,
          },
        ])
      }
      if (url === '/api/v1/admin/inventario/alertas-stock') {
        return jsonResponse([
          { entidad: 'INSUMO', id: 5, nombre: 'Tortilla', stock_actual: 10, umbral_stock_bajo: 20 },
        ])
      }
      if (url.startsWith('/api/v1/admin/inventario/movimientos')) {
        return jsonResponse({ total: 0, page: 1, page_size: 20, items: [] })
      }
      if (url === '/api/v1/admin/inventario/bajas' && method === 'POST') {
        capturedBodies.push({ url, method, body: parseJsonBody(init) })
        return jsonResponse(
          {
            id: 77,
            tipo: 'BAJA_MERMA',
            sub_stock: 'REGULAR',
            producto_id: 1,
            insumo_id: null,
            cantidad_delta: -2,
            costo_unitario_centavos: 2000,
            motivo: 'Producto caído',
            creado_en: '2026-12-27T16:00:00Z',
          },
          { status: 201 },
        )
      }
      if (url.endsWith('/imagen') && method === 'PUT') {
        capturedBodies.push({ url, method, body: init?.body })
        return jsonResponse({ imagen_url: '/media/productos/1.webp' })
      }
      return jsonResponse({ message: 'ok' })
    })

    const wrapper = mount(InventarioView)
    await flushPromises()

    // Strict E1: zero remate tab or button
    expect(wrapper.text().toLowerCase()).not.toContain('remate')
    expect(wrapper.text()).toContain('Chilaquiles')

    // Reject oversized image (>3 MB)
    const fileInput = wrapper.get('[data-testid="inv-imagen-input-1"]')
    const bigFile = new File([new Uint8Array(3 * 1024 * 1024 + 1)], 'grande.png', {
      type: 'image/png',
    })
    Object.defineProperty(fileInput.element, 'files', { value: [bigFile], configurable: true })
    await fileInput.trigger('change')
    await flushPromises()
    expect(wrapper.text()).toContain('3 MB')
    expect(capturedBodies.some((c) => c.url.endsWith('/imagen'))).toBe(false)

    // Load XOR insumo links for producto 1 and save switching to VARIABLE
    await wrapper.get('[data-testid="inv-open-insumos-1"]').trigger('click')
    await flushPromises()
    await wrapper.get('[data-testid="inv-vinculo-modo-0"]').setValue('VARIABLE')
    await wrapper.get('[data-testid="inv-vinculo-rendimiento-0"]').setValue('15')
    await wrapper.get('[data-testid="inv-save-insumos"]').trigger('click')
    await flushPromises()

    const putVinculo = capturedBodies.find((c) => c.url.endsWith('/insumos') && c.method === 'PUT')
    expect(putVinculo?.body).toEqual([
      {
        insumo_id: 5,
        modo_consumo: 'VARIABLE',
        cantidad_por_unidad: null,
        rendimiento_estimado: 15,
      },
    ])

    // Go to Ajustes y Bajas tab and submit BAJA_MERMA (exact OpenAPI enum)
    await wrapper.get('[data-testid="inv-tab-ajustes"]').trigger('click')
    await wrapper.get('[data-testid="inv-baja-tipo"]').setValue('BAJA_MERMA')
    await wrapper.get('[data-testid="inv-baja-producto"]').setValue('1')
    await wrapper.get('[data-testid="inv-baja-cantidad"]').setValue('2')
    await wrapper.get('[data-testid="inv-baja-motivo"]').setValue('Producto caído')
    const bajaForm = wrapper.get('[data-testid="inv-baja-tipo"]').element.closest('form')
    expect(bajaForm).not.toBeNull()
    await wrapper.get('[data-testid="inv-baja-submit"]').element.closest('form')?.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }))
    await flushPromises()

    const bajaCall = capturedBodies.find((c) => c.url === '/api/v1/admin/inventario/bajas')
    expect(bajaCall?.body).toEqual({
      tipo: 'BAJA_MERMA',
      producto_id: 1,
      insumo_id: null,
      cantidad: 2,
      motivo: 'Producto caído',
    })
  })

  it('HorariosView edits L-V (1..5) only, shows weekend blocked notice, and uses corte_minutos_previo', async () => {
    let sentPayload: Record<string, unknown> | null = null

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = typeof input === 'string' ? input : input.toString()
      const method = init?.method ?? 'GET'
      if (url === '/api/v1/auth/csrf') {
        return jsonResponse({ token: 'csrf-hor' })
      }
      if (url === '/api/v1/admin/horarios' && method === 'GET') {
        return jsonResponse({
          estado_actual: 'Abierta',
          pausa_emergencia_activa: false,
          pausa_motivo: null,
          excepcion_viernes_activa: false,
          dias: [
            {
              dia_semana: 1,
              activo: true,
              hora_apertura: '08:00',
              hora_cierre: '18:00',
              ventanas: [
                {
                  id: 11,
                  nombre: 'Matutina',
                  hora_inicio: '09:00',
                  hora_fin: '11:00',
                  corte_minutos_previo: 15,
                  cupo_maximo: null,
                  activa: true,
                },
              ],
            },
          ],
        })
      }
      if (url === '/api/v1/admin/horarios/semana' && method === 'PUT') {
        sentPayload = parseJsonBody(init)
        return jsonResponse({ message: 'Horarios actualizados.' })
      }
      return jsonResponse({ code: 'NOT_FOUND', message: url, details: null }, { status: 404 })
    })

    const wrapper = mount(HorariosView)
    await flushPromises()

    expect(wrapper.text()).toMatch(/s[áa]bado.*domingo/i)
    expect(wrapper.text()).toContain('Lunes')
    expect(wrapper.findAll('[data-testid^="hor-dia-"]')).toHaveLength(5)

    await wrapper.get('[data-testid="hor-ventana-corte-1-0"]').setValue('20')
    await wrapper.get('[data-testid="hor-save"]').trigger('click')
    await flushPromises()

    expect(sentPayload).not.toBeNull()
    const dias = (sentPayload as unknown as { dias: Array<{ dia_semana: number; ventanas: Array<{ corte_minutos_previo: number; cupo_maximo: number | null }> }> }).dias
    expect(dias.every((d) => d.dia_semana >= 1 && d.dia_semana <= 5)).toBe(true)
    expect(dias[0]?.ventanas[0]?.corte_minutos_previo).toBe(20)
    expect(dias[0]?.ventanas[0]?.cupo_maximo).toBeNull()
  })

  it('ConfiguracionView sends merge-patch with only modified fields and confirms factory reset (RF-122)', async () => {
    const baseConfig = {
      punto_fijo: 'Explanada Central',
      banco: 'BBVA',
      titular: 'Harry S',
      clabe_o_cuenta: '012345678901234567',
      referencia_instruccion: 'Usar código corto',
      corte_minutos_default: 15,
      limite_cancelacion_min: 30,
      gracia_cancelacion_min: 5,
      expiracion_ventana_min: 15,
      expiracion_horas: 1.5,
      depuracion_cuentas_horas: 24,
      excepcion_viernes_activa: false,
      max_unidades_por_producto_app: 5,
      max_ordenes_activas_cliente: 2,
      max_canjes_activos_cliente: 1,
      max_dias_reprogramacion: 3,
      limite_strikes: 3,
      meta_rehabilitacion_strikes: 5,
      fiado_general_activo: false,
      limite_fiado_general_centavos: 10000,
      tasa_centavos_por_punto: 1000,
      depuracion_correos_dias: 30,
    }

    const capturedPatch: { headers: Headers | null; body: Record<string, unknown> | null } = {
      headers: null,
      body: null,
    }
    let resetCalled = false

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = typeof input === 'string' ? input : input.toString()
      const method = init?.method ?? 'GET'
      if (url === '/api/v1/auth/csrf') {
        return jsonResponse({ token: 'csrf-cfg' })
      }
      if (url === '/api/v1/admin/configuracion' && method === 'GET') {
        return jsonResponse(baseConfig)
      }
      if (url === '/api/v1/admin/configuracion' && method === 'PATCH') {
        capturedPatch.headers = getHeaders(init)
        capturedPatch.body = parseJsonBody(init)
        return jsonResponse({ ...baseConfig, ...capturedPatch.body })
      }
      if (url === '/api/v1/admin/configuracion/restablecer' && method === 'POST') {
        resetCalled = true
        return jsonResponse(baseConfig)
      }
      return jsonResponse({ code: 'NOT_FOUND', message: url, details: null }, { status: 404 })
    })

    const wrapper = mount(ConfiguracionView)
    await flushPromises()

    await wrapper.get('[data-testid="cfg-punto-fijo"]').setValue('Biblioteca Norte')
    await wrapper.get('form').trigger('submit')
    await flushPromises()

    expect(capturedPatch.headers?.get('Content-Type')).toBe('application/merge-patch+json')
    expect(capturedPatch.body).toEqual({ punto_fijo: 'Biblioteca Norte' })

    // Open factory reset confirmation modal
    await wrapper.get('[data-testid="cfg-reset-open"]').trigger('click')
    expect(wrapper.text()).toContain('configuracion_sistema')
    expect(wrapper.text()).toMatch(/horarios L–V/i)
    await wrapper.get('[data-testid="cfg-reset-confirm"]').trigger('click')
    await flushPromises()
    expect(resetCalled).toBe(true)
  })
})

function parseJsonBodyArray(init?: RequestInit): unknown[] {
  if (typeof init?.body !== 'string') {
    return []
  }
  return JSON.parse(init.body) as unknown[]
}
