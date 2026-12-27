<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { Minus, Plus, RefreshCw, RotateCcw, ShoppingCart, Trash2 } from 'lucide-vue-next'
import ArmorPlate from '@/shared/components/ArmorPlate.vue'
import BaseButton from '@/shared/components/BaseButton.vue'
import SearchInput from '@/shared/components/SearchInput.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import { ApiError } from '@/shared/api/client'
import { formatFechaHoraMx } from '@/shared/utils/datetime'
import { formatMxnFromCentavos } from '@/shared/utils/money'
import {
  anularVentaDirecta,
  listarCuentasAdmin,
  listarProductosAdmin,
  registrarVentaDirecta,
  type CuentaAdminItem,
  type MetodoPago,
  type OrdenClienteItem,
  type ProductoAdminItem,
} from './api'
import {
  extractErrorMessage,
  generateIdempotencyKey,
  lineTotalCentavos,
  safeFormatDateTime,
} from './helpers'

interface CartLine {
  producto: ProductoAdminItem
  cantidad: number
}

const productos = ref<ProductoAdminItem[]>([])
const productosTotal = ref(0)
const productosPage = ref(1)
const PRODUCTOS_PAGE_SIZE = 50
const cargandoProductos = ref(false)
const errorProductos = ref<string | null>(null)
const busqueda = ref('')

function totalPages(totalCount: number, size: number): number {
  return Math.max(1, Math.ceil(totalCount / size))
}

// Carrito y borrador de venta directa
const carrito = ref<CartLine[]>([])
const tipoCliente = ref<'PUBLICO' | 'VERIFICADO'>('PUBLICO')
const clienteBusqueda = ref('')
const clientesResultados = ref<CuentaAdminItem[]>([])
const cargandoClientes = ref(false)
const clienteSeleccionado = ref<CuentaAdminItem | null>(null)
const metodoPago = ref<MetodoPago>('EFECTIVO')
const idempotencyKey = ref<string>(generateIdempotencyKey())
const lastAttemptPayload = ref<string | null>(null)

const enviandoVenta = ref(false)
const errorVenta = ref<string | null>(null)
const ultimaVenta = ref<OrdenClienteItem | null>(null)
const ventasRecientes = ref<OrdenClienteItem[]>([])

// Anulación del mismo día
const anularOrdenId = ref<string | number>('')
const anularMotivo = ref('')
const anulandoVenta = ref(false)
const errorAnulacion = ref<string | null>(null)
const exitoAnulacion = ref<string | null>(null)

const productosFiltrados = computed(() => {
  const term = busqueda.value.trim().toLowerCase()
  const activos = productos.value.filter((p) => p.activo)
  if (!term) {
    return activos
  }
  return activos.filter((p) => {
    const matchNombre = p.nombre.toLowerCase().includes(term)
    const matchDesc = p.descripcion?.toLowerCase().includes(term) ?? false
    return matchNombre || matchDesc
  })
})

const totalCentavos = computed(() =>
  carrito.value.reduce(
    (acc, line) => acc + lineTotalCentavos(line.producto.precio_centavos, line.cantidad),
    0,
  ),
)

const totalUnidades = computed(() => carrito.value.reduce((acc, line) => acc + line.cantidad, 0))

const puedeCobrar = computed(() => {
  if (carrito.value.length === 0 || enviandoVenta.value) {
    return false
  }
  if (tipoCliente.value === 'VERIFICADO' && !clienteSeleccionado.value?.cliente_id) {
    return false
  }
  return true
})

function cantidadEnCarrito(productoId: number): number {
  return carrito.value.find((l) => l.producto.id === productoId)?.cantidad ?? 0
}

function incrementar(producto: ProductoAdminItem): void {
  errorVenta.value = null
  const existing = carrito.value.find((l) => l.producto.id === producto.id)
  if (existing) {
    if (existing.cantidad < producto.stock_libre) {
      existing.cantidad += 1
    }
    return
  }
  if (producto.stock_libre > 0) {
    carrito.value.push({ producto, cantidad: 1 })
  }
}

function decrementar(productoId: number): void {
  errorVenta.value = null
  const index = carrito.value.findIndex((l) => l.producto.id === productoId)
  if (index === -1) {
    return
  }
  const line = carrito.value[index]
  if (!line) {
    return
  }
  if (line.cantidad <= 1) {
    carrito.value.splice(index, 1)
  } else {
    line.cantidad -= 1
  }
}

function descartarBorrador(): void {
  carrito.value = []
  tipoCliente.value = 'PUBLICO'
  clienteSeleccionado.value = null
  clienteBusqueda.value = ''
  clientesResultados.value = []
  metodoPago.value = 'EFECTIVO'
  errorVenta.value = null
  idempotencyKey.value = generateIdempotencyKey()
  lastAttemptPayload.value = null
}

async function cargarProductos(targetPage?: number): Promise<void> {
  if (typeof targetPage === 'number') {
    productosPage.value = Math.max(1, targetPage)
  }
  cargandoProductos.value = true
  errorProductos.value = null
  try {
    const resp = await listarProductosAdmin({
      page: productosPage.value,
      page_size: PRODUCTOS_PAGE_SIZE,
      solo_activos: true,
    })
    productos.value = resp.items
    productosTotal.value = resp.total
    productosPage.value = resp.page
  } catch (error) {
    errorProductos.value = extractErrorMessage(error, 'No fue posible cargar los productos.')
  } finally {
    cargandoProductos.value = false
  }
}

async function buscarClientes(): Promise<void> {
  const term = clienteBusqueda.value.trim()
  if (!term) {
    clientesResultados.value = []
    return
  }
  cargandoClientes.value = true
  try {
    const resp = await listarCuentasAdmin({
      page: 1,
      page_size: 10,
      solo_pendientes: false,
      q: term,
    })
    clientesResultados.value = resp.items.filter(
      (c) => c.rol === 'CLIENTE' && c.correo_verificado && c.cliente_id !== null,
    )
  } catch (error) {
    errorVenta.value = extractErrorMessage(error, 'No fue posible buscar clientes.')
  } finally {
    cargandoClientes.value = false
  }
}

function seleccionarCliente(cuenta: CuentaAdminItem): void {
  clienteSeleccionado.value = cuenta
  clientesResultados.value = []
  clienteBusqueda.value = `${cuenta.nombre} (@${cuenta.username})`
}

function limpiarCliente(): void {
  clienteSeleccionado.value = null
  clienteBusqueda.value = ''
  clientesResultados.value = []
}

function onClienteBusquedaInput(): void {
  if (clienteSeleccionado.value) {
    clienteSeleccionado.value = null
  }
}

async function confirmarVenta(): Promise<void> {
  if (!puedeCobrar.value) {
    return
  }
  enviandoVenta.value = true
  errorVenta.value = null
  const clienteId =
    tipoCliente.value === 'VERIFICADO' ? (clienteSeleccionado.value?.cliente_id ?? null) : null
  const payload = {
    cliente_id: clienteId,
    tipo: 'CONTADO' as const,
    metodo_pago: metodoPago.value,
    items: carrito.value.map((line) => ({
      producto_id: line.producto.id,
      cantidad: line.cantidad,
      es_remate: false,
    })),
  }
  const canonicalPayload = JSON.stringify({
    ...payload,
    items: [...payload.items].sort((a, b) => a.producto_id - b.producto_id),
  })
  if (lastAttemptPayload.value !== null && lastAttemptPayload.value !== canonicalPayload) {
    idempotencyKey.value = generateIdempotencyKey()
  }
  lastAttemptPayload.value = canonicalPayload
  try {
    const resultado = await registrarVentaDirecta(payload, idempotencyKey.value)
    ultimaVenta.value = resultado
    ventasRecientes.value = [resultado, ...ventasRecientes.value].slice(0, 10)
    anularOrdenId.value = String(resultado.orden_id)
    descartarBorrador()
    await cargarProductos()
  } catch (error) {
    // Keep idempotencyKey intact when retrying the exact same payload
    errorVenta.value = extractErrorMessage(error, 'No fue posible registrar la venta directa.')
  } finally {
    enviandoVenta.value = false
  }
}

function prepararAnulacion(orden: OrdenClienteItem): void {
  anularOrdenId.value = String(orden.orden_id)
  errorAnulacion.value = null
  exitoAnulacion.value = null
}

async function ejecutarAnulacion(): Promise<void> {
  const rawOrdenId = String(anularOrdenId.value ?? '').trim()
  const motivo = anularMotivo.value.trim()
  errorAnulacion.value = null
  exitoAnulacion.value = null

  if (!/^\d+$/.test(rawOrdenId)) {
    errorAnulacion.value = 'Ingresa un identificador numérico de orden válido.'
    return
  }
  const idParsed = Number.parseInt(rawOrdenId, 10)
  if (!Number.isSafeInteger(idParsed) || idParsed <= 0) {
    errorAnulacion.value = 'Ingresa un identificador numérico de orden válido.'
    return
  }
  if (motivo.length < 3) {
    errorAnulacion.value = 'El motivo debe tener al menos 3 caracteres.'
    return
  }

  anulandoVenta.value = true
  try {
    const anulada = await anularVentaDirecta(idParsed, { motivo })
    exitoAnulacion.value = `Venta ${anulada.codigo_corto} anulada correctamente.`
    anularMotivo.value = ''
    ventasRecientes.value = ventasRecientes.value.map((v) =>
      v.orden_id === anulada.orden_id ? anulada : v,
    )
    if (ultimaVenta.value?.orden_id === anulada.orden_id) {
      ultimaVenta.value = anulada
    }
    await cargarProductos()
  } catch (error) {
    if (error instanceof ApiError && error.code === 'FUERA_DE_VENTANA_MISMO_DIA') {
      errorAnulacion.value =
        'No es posible anular esta venta: solo se permiten anulaciones en el mismo día operativo (America/Mexico_City).'
    } else {
      errorAnulacion.value = extractErrorMessage(error, 'No fue posible anular la venta.')
    }
  } finally {
    anulandoVenta.value = false
  }
}

onMounted(() => {
  void cargarProductos()
})
</script>

<template>
  <div class="space-y-6">
    <header class="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
      <div class="min-w-0 space-y-1">
        <p class="font-mono text-[11px] font-bold uppercase tracking-[0.14em] text-cyan-bone">
          Consola administrativa · E1
        </p>
        <h1 class="font-display text-[28px] font-black uppercase leading-none tracking-[0.04em] text-ink-bone lg:text-[40px]">
          Venta directa
        </h1>
        <p class="font-body text-sm text-muted-bone">
          Cobro presencial de contado sin tope de 5 unidades. Descuento atómico e idempotente.
        </p>
      </div>
      <BaseButton variant="outline-bone" compact on-bone :loading="cargandoProductos" @click="cargarProductos()">
        <RefreshCw class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
        <span>Actualizar stock</span>
      </BaseButton>
    </header>

    <div
      v-if="ultimaVenta"
      role="status"
      class="flex flex-wrap items-center justify-between gap-3 border-[1.5px] border-ok-bone bg-bone-note px-4 py-3 text-ok-bone"
    >
      <div class="min-w-0 space-y-0.5">
        <p class="font-mono text-[11px] font-bold uppercase tracking-[0.12em]">
          Venta registrada · Orden #{{ ultimaVenta.orden_id }}
        </p>
        <p class="font-body text-sm font-bold">
          Código corto: <span class="font-mono tracking-[0.12em]">{{ ultimaVenta.codigo_corto }}</span>
          · Total: <span class="tabular-nums">{{ formatMxnFromCentavos(ultimaVenta.total_centavos) }}</span>
          · Estado: {{ ultimaVenta.estado }}
        </p>
      </div>
      <StatusTag variant="ok" on-bone>Pagado</StatusTag>
    </div>

    <div class="grid gap-6 lg:grid-cols-[minmax(0,1fr)_380px]">
      <!-- Grilla de productos -->
      <section class="min-w-0 space-y-4">
        <SearchInput
          v-model="busqueda"
          label="Buscar producto para venta directa"
          placeholder="Buscar por nombre o descripción..."
          on-bone
        />

        <div
          v-if="errorProductos"
          role="alert"
          class="flex flex-wrap items-center justify-between gap-3 border-[1.5px] border-alert-bone bg-bone-note px-4 py-3 text-alert-bone"
        >
          <p class="font-body text-sm font-semibold">{{ errorProductos }}</p>
          <BaseButton variant="danger-outline" compact on-bone @click="cargarProductos()">
            Reintentar
          </BaseButton>
        </div>

        <div v-else-if="cargandoProductos" class="grid gap-3 sm:grid-cols-2">
          <ArmorPlate v-for="n in 4" :key="n" class="animate-pulse space-y-3">
            <div class="h-4 w-20 bg-naval-hull-elevated" />
            <div class="h-6 w-2/3 bg-naval-hull-elevated" />
            <div class="h-10 w-full bg-naval-hull-elevated" />
          </ArmorPlate>
        </div>

        <ArmorPlate v-else-if="productosFiltrados.length === 0" class="space-y-2 text-center">
          <p class="font-display text-xl font-extrabold uppercase text-bone-canvas">
            Sin productos disponibles
          </p>
          <p class="font-body text-sm text-mist-dark">
            Ajusta el filtro de búsqueda o da de alta productos en Inventario.
          </p>
        </ArmorPlate>

        <div v-else class="grid gap-3 sm:grid-cols-2">
          <ArmorPlate
            v-for="producto in productosFiltrados"
            :key="producto.id"
            as="article"
            class="flex flex-col justify-between gap-4"
          >
            <div class="min-w-0 space-y-2">
              <div class="flex flex-wrap items-center justify-between gap-2">
                <StatusTag :variant="producto.stock_libre > 0 ? 'ok' : 'danger'">
                  Stock regular: {{ producto.stock_libre }}
                </StatusTag>
                <span class="font-mono text-base font-bold tabular-nums text-amber-core">
                  {{ formatMxnFromCentavos(producto.precio_centavos) }}
                </span>
              </div>
              <h2 class="truncate font-display text-xl font-extrabold uppercase tracking-[0.04em] text-bone-canvas">
                {{ producto.nombre }}
              </h2>
              <p v-if="producto.descripcion" class="line-clamp-2 font-body text-xs text-mist-dark">
                {{ producto.descripcion }}
              </p>
            </div>

            <div class="flex items-center justify-between gap-2 border-t border-cyan-signal/20 pt-3">
              <button
                type="button"
                class="inline-flex h-11 w-11 shrink-0 items-center justify-center border border-mist-dark/35 text-bone-canvas transition-colors hover:border-holo-cyan hover:text-holo-cyan disabled:cursor-not-allowed disabled:opacity-40 focus-visible:outline-2 focus-visible:outline-holo-cyan"
                :disabled="cantidadEnCarrito(producto.id) === 0"
                :aria-label="`Quitar una unidad de ${producto.nombre}`"
                :data-testid="`vd-sub-${producto.id}`"
                @click="decrementar(producto.id)"
              >
                <Minus class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
              </button>

              <span class="font-mono text-sm font-bold tabular-nums text-holo-cyan">
                {{ cantidadEnCarrito(producto.id) }} en venta
              </span>

              <button
                type="button"
                class="inline-flex h-11 w-11 shrink-0 items-center justify-center bg-amber-core text-void-console transition-colors hover:bg-amber-hot disabled:cursor-not-allowed disabled:opacity-40 focus-visible:outline-2 focus-visible:outline-holo-cyan"
                :disabled="cantidadEnCarrito(producto.id) >= producto.stock_libre"
                :aria-label="`Agregar una unidad de ${producto.nombre}`"
                :data-testid="`vd-add-${producto.id}`"
                @click="incrementar(producto)"
              >
                <Plus class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
              </button>
            </div>
          </ArmorPlate>
        </div>

        <div
          v-if="!cargandoProductos && !errorProductos && productosTotal > 0"
          class="flex flex-wrap items-center justify-between gap-2 pt-2"
        >
          <span class="font-mono text-[11px] uppercase text-muted-bone">
            Página {{ productosPage }} de {{ totalPages(productosTotal, PRODUCTOS_PAGE_SIZE) }}
          </span>
          <div class="flex gap-2">
            <BaseButton
              variant="outline-bone"
              compact
              on-bone
              :disabled="cargandoProductos || productosPage <= 1"
              @click="cargarProductos(productosPage - 1)"
            >
              Anterior
            </BaseButton>
            <BaseButton
              variant="outline-bone"
              compact
              on-bone
              :disabled="cargandoProductos || productosPage >= totalPages(productosTotal, PRODUCTOS_PAGE_SIZE)"
              @click="cargarProductos(productosPage + 1)"
            >
              Siguiente
            </BaseButton>
          </div>
        </div>
      </section>

      <!-- Carrito lateral sobre void-console -->
      <aside class="min-w-0 space-y-4">
        <div class="chamfer-plate border border-holo-cyan/25 bg-void-console p-4 text-bone-canvas sm:p-5">
          <div class="mb-4 flex items-center justify-between gap-2 border-b border-cyan-signal/20 pb-3">
            <div class="flex items-center gap-2">
              <ShoppingCart class="h-5 w-5 text-holo-cyan" :stroke-width="2" aria-hidden="true" />
              <h2 class="font-display text-2xl font-extrabold uppercase tracking-[0.04em]">
                Ticket actual
              </h2>
            </div>
            <StatusTag variant="cyan">{{ totalUnidades }} u.</StatusTag>
          </div>

          <!-- Lista de líneas -->
          <div v-if="carrito.length === 0" class="py-6 text-center font-body text-sm text-mist-dark">
            Agrega productos desde la grilla para iniciar un cobro presencial.
          </div>

          <ul v-else class="divide-y divide-cyan-signal/15">
            <li
              v-for="line in carrito"
              :key="line.producto.id"
              class="flex items-center justify-between gap-2 py-2.5"
            >
              <div class="min-w-0">
                <p class="truncate font-body text-sm font-semibold text-bone-canvas">
                  {{ line.producto.nombre }}
                </p>
                <p class="font-mono text-[11px] tabular-nums text-mist-dark">
                  {{ formatMxnFromCentavos(line.producto.precio_centavos) }} c/u
                </p>
              </div>
              <div class="flex shrink-0 items-center gap-2">
                <span
                  class="min-w-[24px] text-center font-mono text-sm font-bold tabular-nums text-holo-cyan"
                  :data-testid="`vd-qty-${line.producto.id}`"
                >
                  {{ line.cantidad }}
                </span>
                <span class="min-w-[72px] text-right font-mono text-xs font-bold tabular-nums text-amber-core">
                  {{ formatMxnFromCentavos(lineTotalCentavos(line.producto.precio_centavos, line.cantidad)) }}
                </span>
              </div>
            </li>
          </ul>

          <!-- Selector de cliente -->
          <div class="mt-4 space-y-2 border-t border-cyan-signal/20 pt-4">
            <span class="block font-mono text-[11px] font-bold uppercase tracking-[0.14em] text-mist-dark">
              Cliente
            </span>
            <div class="grid grid-cols-2 gap-2">
              <button
                type="button"
                class="min-h-[44px] border px-2 font-mono text-[11px] font-bold uppercase tracking-[0.08em] focus-visible:outline-2 focus-visible:outline-holo-cyan"
                :class="
                  tipoCliente === 'PUBLICO'
                    ? 'border-holo-cyan bg-naval-hull text-holo-cyan'
                    : 'border-mist-dark/30 text-mist-dark'
                "
                @click="
                  () => {
                    tipoCliente = 'PUBLICO'
                    limpiarCliente()
                  }
                "
              >
                Público general
              </button>
              <button
                type="button"
                class="min-h-[44px] border px-2 font-mono text-[11px] font-bold uppercase tracking-[0.08em] focus-visible:outline-2 focus-visible:outline-holo-cyan"
                :class="
                  tipoCliente === 'VERIFICADO'
                    ? 'border-holo-cyan bg-naval-hull text-holo-cyan'
                    : 'border-mist-dark/30 text-mist-dark'
                "
                @click="tipoCliente = 'VERIFICADO'"
              >
                Cliente verificado
              </button>
            </div>

            <div v-if="tipoCliente === 'VERIFICADO'" class="space-y-2 pt-1">
              <label for="vd-cliente-search" class="sr-only">Buscar cliente verificado</label>
              <div class="flex gap-2">
                <input
                  id="vd-cliente-search"
                  v-model="clienteBusqueda"
                  type="text"
                  placeholder="Nombre, usuario o correo..."
                  class="h-11 min-w-0 flex-1 border border-mist-dark/35 bg-armor-plate px-3 font-body text-sm text-bone-canvas placeholder:text-mist-dark focus:border-holo-cyan focus:outline-none"
                  @input="onClienteBusquedaInput"
                  @keydown.enter.prevent="buscarClientes"
                />
                <BaseButton variant="outline" compact :loading="cargandoClientes" @click="buscarClientes">
                  Buscar
                </BaseButton>
              </div>

              <div v-if="clienteSeleccionado" class="flex items-center justify-between gap-2 border border-ok-dark/40 bg-armor-plate px-3 py-2 text-xs">
                <span class="truncate text-ok-dark">
                  {{ clienteSeleccionado.nombre }} (@{{ clienteSeleccionado.username }})
                </span>
                <button
                  type="button"
                  class="font-mono text-[11px] font-bold uppercase text-mist-dark hover:text-alert-dark"
                  @click="limpiarCliente"
                >
                  Quitar
                </button>
              </div>

              <ul
                v-if="clientesResultados.length > 0"
                class="max-h-40 divide-y divide-cyan-signal/15 overflow-y-auto border border-mist-dark/30 bg-armor-plate"
              >
                <li v-for="c in clientesResultados" :key="c.cuenta_id">
                  <button
                    type="button"
                    class="flex w-full items-center justify-between px-3 py-2 text-left text-xs text-bone-canvas hover:bg-naval-hull"
                    @click="seleccionarCliente(c)"
                  >
                    <span class="truncate font-semibold">{{ c.nombre }} (@{{ c.username }})</span>
                    <span class="ml-2 shrink-0 font-mono text-[11px] text-holo-cyan">ID {{ c.cliente_id }}</span>
                  </button>
                </li>
              </ul>
            </div>
          </div>

          <!-- Método de pago (CONTADO únicamente en E1) -->
          <div class="mt-4 space-y-2 border-t border-cyan-signal/20 pt-4">
            <label
              for="vd-metodo-pago"
              class="block font-mono text-[11px] font-bold uppercase tracking-[0.14em] text-mist-dark"
            >
              Método de pago (Contado)
            </label>
            <select
              id="vd-metodo-pago"
              v-model="metodoPago"
              data-testid="vd-metodo-pago"
              class="h-11 w-full border border-mist-dark/35 bg-armor-plate px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
            >
              <option value="EFECTIVO">Efectivo</option>
              <option value="TARJETA_TERMINAL">Tarjeta (terminal)</option>
              <option value="TRANSFERENCIA">Transferencia</option>
            </select>
          </div>

          <div
            v-if="errorVenta"
            role="alert"
            class="mt-4 border border-alert-dark/70 bg-armor-plate px-3 py-2 font-body text-xs text-alert-dark"
          >
            {{ errorVenta }}
          </div>

          <!-- Barra de cobro -->
          <div class="mt-4 space-y-3 border-t border-cyan-signal/20 pt-4">
            <div class="hazard h-1.5 w-full" aria-hidden="true" />
            <div class="flex items-baseline justify-between gap-2">
              <span class="font-mono text-[11px] font-bold uppercase tracking-[0.14em] text-mist-dark">
                Total a cobrar
              </span>
              <span class="font-display text-3xl font-black tabular-nums text-amber-core">
                {{ formatMxnFromCentavos(totalCentavos) }}
              </span>
            </div>

            <div class="flex flex-col gap-2">
              <BaseButton
                variant="primary"
                class="w-full"
                data-testid="vd-submit"
                :loading="enviandoVenta"
                :disabled="!puedeCobrar"
                @click="confirmarVenta"
              >
                Cobrar venta directa
              </BaseButton>
              <BaseButton
                variant="danger-outline"
                class="w-full"
                data-testid="vd-discard"
                :disabled="enviandoVenta"
                @click="descartarBorrador"
              >
                <Trash2 class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
                <span>Descartar carrito local</span>
              </BaseButton>
            </div>
          </div>
        </div>

        <!-- Anulación del mismo día -->
        <ArmorPlate hud class="space-y-3">
          <div class="flex items-center gap-2">
            <RotateCcw class="h-4 w-4 text-alert-dark" :stroke-width="2" aria-hidden="true" />
            <h2 class="font-display text-xl font-extrabold uppercase tracking-[0.04em] text-bone-canvas">
              Anulación mismo día
            </h2>
          </div>
          <p class="font-body text-xs text-mist-dark">
            Restablece stock y revierte el cobro únicamente durante el mismo día operativo (America/Mexico_City).
          </p>

          <div class="space-y-2">
            <label for="vd-anular-orden-id" class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark">
              ID de orden
            </label>
            <input
              id="vd-anular-orden-id"
              v-model="anularOrdenId"
              data-testid="vd-anular-orden-id"
              type="number"
              min="1"
              placeholder="Ej. 901"
              class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm text-bone-canvas placeholder:text-mist-dark focus:border-holo-cyan focus:outline-none"
            />
          </div>

          <div class="space-y-2">
            <label for="vd-anular-motivo" class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark">
              Motivo obligatorio
            </label>
            <textarea
              id="vd-anular-motivo"
              v-model="anularMotivo"
              data-testid="vd-anular-motivo"
              rows="2"
              maxlength="500"
              placeholder="Describe la razón de la anulación..."
              class="w-full border border-mist-dark/35 bg-void-console px-3 py-2 font-body text-sm text-bone-canvas placeholder:text-mist-dark focus:border-holo-cyan focus:outline-none"
            />
          </div>

          <div
            v-if="errorAnulacion"
            role="alert"
            class="border border-alert-dark/70 bg-void-console px-3 py-2 font-body text-xs text-alert-dark"
          >
            {{ errorAnulacion }}
          </div>
          <div
            v-if="exitoAnulacion"
            role="status"
            class="border border-ok-dark/60 bg-void-console px-3 py-2 font-body text-xs text-ok-dark"
          >
            {{ exitoAnulacion }}
          </div>

          <BaseButton
            variant="danger-outline"
            class="w-full"
            data-testid="vd-anular-submit"
            :loading="anulandoVenta"
            @click="ejecutarAnulacion"
          >
            Anular venta directa
          </BaseButton>
        </ArmorPlate>
      </aside>
    </div>

    <!-- Ventas recientes de la sesión -->
    <ArmorPlate v-if="ventasRecientes.length > 0" class="space-y-3">
      <h2 class="font-display text-xl font-extrabold uppercase tracking-[0.04em] text-bone-canvas">
        Ventas registradas en esta sesión
      </h2>
      <div class="overflow-x-auto">
        <table class="w-full min-w-[540px] border-collapse text-left font-body text-sm">
          <thead class="border-b border-cyan-signal/20 font-mono text-[11px] uppercase tracking-[0.12em] text-mist-dark">
            <tr>
              <th class="py-2 pr-3">Orden</th>
              <th class="py-2 pr-3">Código</th>
              <th class="py-2 pr-3">Fecha</th>
              <th class="py-2 pr-3">Estado</th>
              <th class="py-2 pr-3 text-right">Total</th>
              <th class="py-2 text-right">Acción</th>
            </tr>
          </thead>
          <tbody class="divide-y divide-cyan-signal/15">
            <tr v-for="v in ventasRecientes" :key="v.orden_id">
              <td class="py-2.5 pr-3 font-mono text-xs tabular-nums text-mist-dark">#{{ v.orden_id }}</td>
              <td class="py-2.5 pr-3 font-mono text-sm font-bold tracking-[0.08em] text-holo-cyan">
                {{ v.codigo_corto }}
              </td>
              <td class="py-2.5 pr-3 text-xs text-mist-dark">
                {{ safeFormatDateTime(v.fecha, formatFechaHoraMx) }}
              </td>
              <td class="py-2.5 pr-3">
                <StatusTag :variant="v.estado === 'ANULADA' ? 'danger' : 'ok'">
                  {{ v.estado }}
                </StatusTag>
              </td>
              <td class="py-2.5 pr-3 text-right font-mono text-sm font-bold tabular-nums text-amber-core">
                {{ formatMxnFromCentavos(v.total_centavos) }}
              </td>
              <td class="py-2.5 text-right">
                <button
                  v-if="v.estado !== 'ANULADA'"
                  type="button"
                  class="font-mono text-[11px] font-bold uppercase text-alert-dark underline-offset-4 hover:underline"
                  @click="prepararAnulacion(v)"
                >
                  Cargar para anular
                </button>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
    </ArmorPlate>
  </div>
</template>
