<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { Check, Copy, Landmark, MapPin, Clock, AlertTriangle } from 'lucide-vue-next'
import AppShell from '@/shared/components/AppShell.vue'
import ArmorPlate from '@/shared/components/ArmorPlate.vue'
import BaseButton from '@/shared/components/BaseButton.vue'
import SearchInput from '@/shared/components/SearchInput.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import { ApiError } from '@/shared/api/client'
import type {
  DatosBancariosResponse,
  DiaSemanaHabil,
  ProductoPublico,
} from '@/shared/api/types'
import { useAuthStore } from '@/shared/stores/auth'
import { useCatalogoStore } from '@/shared/stores/catalogo'
import { formatFechaHoraMx } from '@/shared/utils/datetime'
import { formatMxnFromCentavos } from '@/shared/utils/money'
import { getDatosBancarios } from './api'

const DIAS_HABILES: Record<DiaSemanaHabil, string> = {
  1: 'Lunes',
  2: 'Martes',
  3: 'Miércoles',
  4: 'Jueves',
  5: 'Viernes',
}

const authStore = useAuthStore()
const catalogoStore = useCatalogoStore()

const busqueda = ref('')
const categoriaActivaId = ref<number | undefined>(undefined)
const soloRemate = ref(false)

const datosBancarios = ref<DatosBancariosResponse | null>(null)
const cargandoBanco = ref(false)
const bancoRequiereAuth = ref(false)
const bancoNoPermitido = ref(false)
const errorBanco = ref<string | null>(null)
const errorCopiarClabe = ref<string | null>(null)
const clabeCopiada = ref(false)

let bancoSeq = 0
let bancoAbortController: AbortController | null = null

function hasActiveRemate(producto: ProductoPublico): boolean {
  return Boolean(producto.remate && producto.remate.stock_remate_libre > 0)
}

function getStockTotalLibre(producto: ProductoPublico): number {
  return producto.stock_regular_libre + (producto.remate?.stock_remate_libre ?? 0)
}

function formatPromoLabel(producto: ProductoPublico): string | null {
  const remate = producto.remate
  if (!remate || remate.stock_remate_libre <= 0 || !remate.promo_tipo) {
    return null
  }
  if (remate.promo_tipo === 'NX1' && remate.promo_cantidad) {
    return `${remate.promo_cantidad}x1`
  }
  if (
    remate.promo_tipo === 'N_POR_PRECIO' &&
    remate.promo_cantidad &&
    remate.promo_precio_total_centavos !== null &&
    remate.promo_precio_total_centavos !== undefined
  ) {
    return `${remate.promo_cantidad} por ${formatMxnFromCentavos(remate.promo_precio_total_centavos)}`
  }
  return null
}

const categoriasOrdenadas = computed(() =>
  [...catalogoStore.categorias].sort((a, b) => a.orden - b.orden),
)

const productosFiltrados = computed(() => {
  const term = busqueda.value.trim().toLowerCase()
  return catalogoStore.productos.filter((item) => {
    if (categoriaActivaId.value !== undefined && item.categoria_id !== categoriaActivaId.value) {
      return false
    }
    if (soloRemate.value && !hasActiveRemate(item)) {
      return false
    }
    if (!term) {
      return true
    }
    const matchNombre = item.nombre.toLowerCase().includes(term)
    const matchDescripcion = item.descripcion?.toLowerCase().includes(term) ?? false
    const matchRemate = term.includes('remate') && hasActiveRemate(item)
    return matchNombre || matchDescripcion || matchRemate
  })
})

const actualizadoTexto = computed(() => {
  if (!catalogoStore.actualizadoEn) {
    return null
  }
  try {
    return `Actualizado el ${formatFechaHoraMx(catalogoStore.actualizadoEn)}`
  } catch {
    return null
  }
})

const horariosOrdenados = computed(() => {
  const raw = catalogoStore.estadoTienda?.horarios ?? []
  return [...raw].sort((a, b) => a.dia_semana - b.dia_semana)
})

const estadoTagVariant = computed(() => {
  const estado = catalogoStore.estadoTienda?.estado
  if (estado === 'Abierta') return 'ok' as const
  if (estado === 'Fuera de horario (Solo pedidos)') return 'amber' as const
  return 'danger' as const
})

async function cargarCatalogoFiltrado(): Promise<void> {
  await catalogoStore.cargarCatalogo({
    categoriaId: categoriaActivaId.value,
    soloRemate: soloRemate.value || undefined,
  })
}

async function seleccionarCategoria(id: number | undefined): Promise<void> {
  categoriaActivaId.value = id
  await cargarCatalogoFiltrado()
}

async function alternarSoloRemate(): Promise<void> {
  soloRemate.value = !soloRemate.value
  await cargarCatalogoFiltrado()
}

async function limpiarFiltros(): Promise<void> {
  busqueda.value = ''
  categoriaActivaId.value = undefined
  soloRemate.value = false
  await cargarCatalogoFiltrado()
}

function cancelarCargaBanco(): void {
  if (bancoAbortController) {
    bancoAbortController.abort()
    bancoAbortController = null
  }
}

async function cargarDatosBancarios(): Promise<void> {
  bancoSeq += 1
  const currentSeq = bancoSeq
  cancelarCargaBanco()
  errorCopiarClabe.value = null

  if (!authStore.estaAutenticado) {
    datosBancarios.value = null
    cargandoBanco.value = false
    bancoRequiereAuth.value = true
    bancoNoPermitido.value = false
    errorBanco.value = null
    return
  }

  const controller = new AbortController()
  bancoAbortController = controller
  cargandoBanco.value = true
  errorBanco.value = null
  bancoRequiereAuth.value = false
  bancoNoPermitido.value = false
  try {
    const res = await getDatosBancarios(controller.signal)
    if (currentSeq !== bancoSeq) return
    datosBancarios.value = res
  } catch (error) {
    if (currentSeq !== bancoSeq) return
    if (error instanceof DOMException && error.name === 'AbortError') return
    datosBancarios.value = null
    if (error instanceof ApiError && error.status === 401) {
      authStore.limpiarSesion()
      bancoRequiereAuth.value = true
      return
    }
    if (error instanceof ApiError && error.status === 403) {
      if (error.code === 'CAMBIO_PASSWORD_REQUERIDO' || error.code === 'TOTP_REQUERIDO') {
        errorBanco.value = error.message
        return
      }
      bancoNoPermitido.value = true
      return
    }
    errorBanco.value =
      error instanceof Error ? error.message : 'No fue posible consultar los datos bancarios.'
  } finally {
    if (currentSeq === bancoSeq) {
      cargandoBanco.value = false
      if (bancoAbortController === controller) {
        bancoAbortController = null
      }
    }
  }
}

async function copiarClabe(): Promise<void> {
  if (!datosBancarios.value?.clabe_o_cuenta) return
  errorCopiarClabe.value = null
  try {
    await navigator.clipboard.writeText(datosBancarios.value.clabe_o_cuenta)
    clabeCopiada.value = true
    window.setTimeout(() => {
      clabeCopiada.value = false
    }, 2000)
  } catch {
    errorCopiarClabe.value = 'No se pudo copiar automáticamente. Selecciona la cuenta manualmente.'
  }
}

function reintentarTodo(): void {
  void Promise.all([
    catalogoStore.cargarEstadoTienda(),
    cargarCatalogoFiltrado(),
    cargarDatosBancarios(),
  ])
}

let initialHydrationDone = false

watch(
  () => authStore.estaAutenticado,
  () => {
    if (!initialHydrationDone) return
    void cargarDatosBancarios()
  },
)

onMounted(async () => {
  const tareas: Promise<unknown>[] = [
    catalogoStore.cargarEstadoTienda(),
    cargarCatalogoFiltrado(),
  ]
  if (!authStore.inicializado) {
    tareas.push(
      authStore.cargarPerfil().catch((err) => {
        console.warn('[CatalogoView] No se pudo hidratar el perfil:', err)
        return null
      }),
    )
  }
  await Promise.all(tareas)
  initialHydrationDone = true
  await cargarDatosBancarios()
})

onBeforeUnmount(() => {
  cancelarCargaBanco()
})
</script>

<template>
  <AppShell surface="tienda" :estado-tienda="catalogoStore.estadoTienda?.estado ?? null">
    <div class="space-y-6">
      <header class="flex flex-col gap-4 md:flex-row md:items-end md:justify-between">
        <div class="min-w-0 space-y-1.5">
          <p class="font-mono text-[11px] font-bold uppercase tracking-[0.14em] text-cyan-bone">
            {{ actualizadoTexto ?? 'Catálogo estudiantil · MXN' }}
          </p>
          <h1
            class="font-display text-[28px] font-black uppercase leading-none tracking-[0.04em] text-ink-bone lg:text-[40px]"
          >
            Catálogo Harry´S
          </h1>
          <div v-if="catalogoStore.estadoTienda" class="flex flex-wrap items-center gap-2 pt-1">
            <StatusTag :variant="estadoTagVariant" on-bone>
              {{ catalogoStore.estadoTienda.estado }}
            </StatusTag>
            <span class="inline-flex items-center gap-1 font-body text-sm text-muted-bone">
              <MapPin class="h-4 w-4 shrink-0 text-cyan-bone" :stroke-width="2" aria-hidden="true" />
              <span>Punto fijo: {{ catalogoStore.estadoTienda.punto_fijo }}</span>
            </span>
          </div>
        </div>

        <div class="w-full md:max-w-sm">
          <SearchInput
            v-model="busqueda"
            label="Buscar productos"
            placeholder="Buscar snacks, bebidas o remate..."
            on-bone
          />
        </div>
      </header>

      <!-- Operational notices -->
      <div
        v-if="catalogoStore.estadoTienda?.pausa_activa"
        role="alert"
        class="hazard flex items-center gap-3 p-[3px]"
      >
        <div class="flex w-full items-start gap-3 bg-void-console px-4 py-3 text-bone-canvas">
          <AlertTriangle class="mt-0.5 h-5 w-5 shrink-0 text-amber-core" :stroke-width="2" aria-hidden="true" />
          <div class="min-w-0 space-y-0.5">
            <p class="font-mono text-xs font-bold uppercase tracking-[0.12em] text-amber-core">
              Pausa operativa activa
            </p>
            <p class="font-body text-sm text-mist-dark">
              La tienda se encuentra temporalmente en pausa. Consulta el catálogo mientras se reanuda el servicio.
            </p>
          </div>
        </div>
      </div>

      <div
        v-if="catalogoStore.estadoTienda?.dia_inhabil"
        role="status"
        class="border-l-4 border-alert-bone bg-bone-note px-4 py-3 text-ink-bone"
      >
        <p class="font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-alert-bone">
          Día inhábil
        </p>
        <p class="font-body text-sm text-ink-bone">
          Hoy no hay atención presencial programada. Catálogo en modo consulta.
        </p>
      </div>

      <div
        v-if="catalogoStore.estadoTienda?.excepcion_viernes_activa"
        role="status"
        class="border-l-4 border-amber-bone bg-bone-note px-4 py-3 text-ink-bone"
      >
        <p class="font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-amber-bone">
          Excepción de viernes activa
        </p>
        <p class="font-body text-sm text-ink-bone">
          Se aplica un horario especial de viernes. Revisa las ventanas publicadas abajo.
        </p>
      </div>

      <!-- Category & remate filters -->
      <div
        class="flex flex-wrap items-center gap-2 border-y border-naval-hull/15 py-3"
        role="group"
        aria-label="Filtros de catálogo"
      >
        <button
          type="button"
          class="min-h-[44px] border px-3.5 font-mono text-[11px] font-bold uppercase tracking-[0.12em] transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-cyan-bone"
          :class="
            categoriaActivaId === undefined && !soloRemate
              ? 'border-naval-hull bg-naval-hull text-holo-cyan'
              : 'border-naval-hull/30 bg-bone-well text-ink-bone hover:border-naval-hull'
          "
          :aria-pressed="categoriaActivaId === undefined && !soloRemate"
          @click="limpiarFiltros"
        >
          Todas
        </button>

        <button
          v-for="cat in categoriasOrdenadas"
          :key="cat.id"
          type="button"
          class="min-h-[44px] border px-3.5 font-mono text-[11px] font-bold uppercase tracking-[0.12em] transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-cyan-bone"
          :class="
            categoriaActivaId === cat.id
              ? 'border-naval-hull bg-naval-hull text-holo-cyan'
              : 'border-naval-hull/30 bg-bone-well text-ink-bone hover:border-naval-hull'
          "
          :aria-pressed="categoriaActivaId === cat.id"
          @click="seleccionarCategoria(cat.id)"
        >
          {{ cat.nombre }}
        </button>

        <button
          type="button"
          class="min-h-[44px] border px-3.5 font-mono text-[11px] font-bold uppercase tracking-[0.12em] transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-cyan-bone"
          :class="
            soloRemate
              ? 'border-amber-bone bg-naval-hull text-amber-core'
              : 'border-amber-bone/50 bg-bone-note text-amber-bone hover:border-amber-bone'
          "
          :aria-pressed="soloRemate"
          @click="alternarSoloRemate"
        >
          Solo remate
        </button>
      </div>

      <!-- Error alert -->
      <div
        v-if="catalogoStore.error"
        role="alert"
        class="flex flex-wrap items-center justify-between gap-3 border-[1.5px] border-alert-bone bg-bone-note px-4 py-3 text-alert-bone"
      >
        <p class="font-body text-sm font-semibold">{{ catalogoStore.error }}</p>
        <BaseButton variant="danger-outline" compact on-bone @click="reintentarTodo">
          Reintentar
        </BaseButton>
      </div>

      <!-- Product grid -->
      <div v-if="catalogoStore.cargando" class="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        <ArmorPlate v-for="n in 3" :key="n" class="animate-pulse space-y-3">
          <div class="h-4 w-24 bg-naval-hull-elevated" />
          <div class="h-6 w-3/4 bg-naval-hull-elevated" />
          <div class="h-4 w-1/2 bg-naval-hull-elevated" />
        </ArmorPlate>
      </div>

      <div
        v-else-if="productosFiltrados.length === 0 && !catalogoStore.errorCatalogo"
        class="border border-naval-hull/20 bg-bone-note p-6 text-center"
      >
        <StatusTag variant="neutral" on-bone>Sin resultados</StatusTag>
        <p class="mt-3 font-body text-sm text-ink-bone">
          No hay productos disponibles para mostrar en este momento.
        </p>
        <BaseButton
          v-if="busqueda || categoriaActivaId !== undefined || soloRemate"
          class="mt-4"
          variant="outline-bone"
          compact
          on-bone
          @click="limpiarFiltros"
        >
          Limpiar filtros
        </BaseButton>
      </div>

      <section
        v-else-if="productosFiltrados.length > 0"
        aria-label="Productos del catálogo"
        class="grid gap-4 sm:grid-cols-2 lg:grid-cols-3"
      >
        <ArmorPlate
          v-for="(producto, index) in productosFiltrados"
          :key="producto.id"
          :hud="index === 0"
          as="article"
          class="flex flex-col justify-between gap-4"
        >
          <div class="space-y-2">
            <div class="flex flex-wrap items-center justify-between gap-2">
              <StatusTag :variant="hasActiveRemate(producto) ? 'amber' : 'cyan'">
                {{ hasActiveRemate(producto) ? 'Remate' : 'Regular' }}
              </StatusTag>
              <StatusTag :variant="getStockTotalLibre(producto) > 0 ? 'ok' : 'danger'">
                {{
                  getStockTotalLibre(producto) > 0
                    ? `${getStockTotalLibre(producto)} disp.`
                    : 'Agotado'
                }}
              </StatusTag>
            </div>
            <h2 class="font-display text-2xl font-extrabold uppercase tracking-[0.04em] text-bone-canvas">
              {{ producto.nombre }}
            </h2>
            <p v-if="producto.descripcion" class="font-body text-sm text-mist-dark">
              {{ producto.descripcion }}
            </p>
            <p v-if="formatPromoLabel(producto)" class="font-mono text-xs font-bold uppercase text-amber-hot">
              Promo: {{ formatPromoLabel(producto) }}
            </p>
            <p v-if="producto.elegible_puntos" class="font-mono text-[11px] uppercase tracking-[0.08em] text-cyan-signal">
              Elegible para puntos
            </p>
          </div>

          <div class="space-y-3">
            <div class="flex flex-wrap items-baseline justify-between gap-2">
              <span class="font-mono text-xl font-bold tabular-nums text-amber-core">
                {{ formatMxnFromCentavos(producto.precio_centavos) }}
              </span>
              <span
                v-if="hasActiveRemate(producto) && producto.remate"
                class="font-mono text-xs tabular-nums text-holo-cyan"
              >
                Remate {{ formatMxnFromCentavos(producto.remate.precio_remate_centavos) }}
              </span>
            </div>
            <p class="font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark">
              Disponibilidad:
              <span
                class="tabular-nums"
                :class="
                  getStockTotalLibre(producto) <= 0
                    ? 'text-alert-dark'
                    : getStockTotalLibre(producto) <= 2
                      ? 'text-amber-core'
                      : 'text-ok-dark'
                "
              >
                {{
                  getStockTotalLibre(producto) > 0
                    ? `${getStockTotalLibre(producto)} ${getStockTotalLibre(producto) === 1 ? 'unidad libre' : 'unidades libres'}`
                    : 'Sin unidades libres'
                }}
              </span>
            </p>
          </div>
        </ArmorPlate>
      </section>

      <!-- Info panels: Schedule L-V & Datos Bancarios -->
      <div class="grid gap-4 lg:grid-cols-2">
        <ArmorPlate v-if="horariosOrdenados.length > 0" class="space-y-4">
          <div class="flex items-center gap-2">
            <Clock class="h-5 w-5 shrink-0 text-holo-cyan" :stroke-width="2" aria-hidden="true" />
            <h2 class="font-display text-2xl font-extrabold uppercase tracking-[0.04em] text-bone-canvas">
              Horarios de atención (L–V)
            </h2>
          </div>

          <ul class="divide-y divide-cyan-signal/15">
            <li
              v-for="dia in horariosOrdenados"
              :key="dia.dia_semana"
              class="flex flex-col gap-1.5 py-2.5 sm:flex-row sm:items-start sm:justify-between"
            >
              <div class="flex items-center gap-2">
                <span class="font-mono text-xs font-bold uppercase tracking-[0.1em] text-bone-canvas">
                  {{ DIAS_HABILES[dia.dia_semana] }}
                </span>
                <StatusTag :variant="dia.activo ? 'ok' : 'neutral'">
                  {{ dia.activo ? 'Activo' : 'Inactivo' }}
                </StatusTag>
              </div>
              <div class="space-y-1 sm:text-right">
                <p
                  v-if="dia.activo && dia.hora_apertura && dia.hora_cierre"
                  class="font-mono text-xs tabular-nums text-holo-cyan"
                >
                  {{ dia.hora_apertura }} – {{ dia.hora_cierre }}
                </p>
                <p v-else class="font-body text-xs text-mist-dark">Sin servicio</p>
                <ul v-if="dia.ventanas && dia.ventanas.length > 0" class="space-y-0.5">
                  <li
                    v-for="ventana in dia.ventanas"
                    :key="ventana.id"
                    class="font-mono text-[11px] tabular-nums text-mist-dark"
                  >
                    {{ ventana.nombre ? `${ventana.nombre}: ` : '' }}{{ ventana.hora_inicio }}–{{
                      ventana.hora_fin
                    }}
                    (corte {{ ventana.hora_corte }})
                  </li>
                </ul>
              </div>
            </li>
          </ul>
          <p class="font-mono text-[11px] text-mist-dark">
            Zona horaria: America/Mexico_City. Catálogo de solo consulta en Entrega 1.
          </p>
        </ArmorPlate>

        <ArmorPlate class="space-y-4">
          <div class="flex items-center gap-2">
            <Landmark class="h-5 w-5 shrink-0 text-amber-core" :stroke-width="2" aria-hidden="true" />
            <h2 class="font-display text-2xl font-extrabold uppercase tracking-[0.04em] text-bone-canvas">
              Datos bancarios
            </h2>
          </div>

          <p v-if="cargandoBanco" class="font-mono text-xs text-mist-dark">
            Consultando datos bancarios...
          </p>

          <div v-else-if="datosBancarios" class="space-y-3">
            <dl class="grid gap-3 sm:grid-cols-2">
              <div class="min-w-0">
                <dt class="font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark">
                  Banco
                </dt>
                <dd class="mt-0.5 font-body text-sm font-semibold text-bone-canvas">
                  {{ datosBancarios.banco }}
                </dd>
              </div>
              <div class="min-w-0">
                <dt class="font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark">
                  Titular
                </dt>
                <dd class="mt-0.5 font-body text-sm font-semibold text-bone-canvas">
                  {{ datosBancarios.titular }}
                </dd>
              </div>
            </dl>

            <div class="bg-void-console p-3 seam-dark">
              <div class="flex flex-wrap items-center justify-between gap-2">
                <div class="min-w-0">
                  <p class="font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark">
                    CLABE / Cuenta
                  </p>
                  <p class="mt-0.5 break-all font-mono text-sm font-bold tabular-nums text-holo-cyan">
                    {{ datosBancarios.clabe_o_cuenta }}
                  </p>
                </div>
                <BaseButton variant="outline" compact @click="copiarClabe">
                  <Check v-if="clabeCopiada" class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
                  <Copy v-else class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
                  <span>{{ clabeCopiada ? 'Copiada' : 'Copiar' }}</span>
                </BaseButton>
              </div>
            </div>

            <p
              v-if="errorCopiarClabe"
              role="alert"
              class="border-l-4 border-alert-dark bg-void-console px-3 py-2 font-body text-xs text-alert-dark"
            >
              {{ errorCopiarClabe }}
            </p>

            <p v-if="datosBancarios.referencia_instruccion" class="font-body text-sm text-mist-dark">
              {{ datosBancarios.referencia_instruccion }}
            </p>
          </div>

          <div v-else-if="errorBanco" role="alert" class="space-y-3">
            <p class="font-body text-sm text-alert-dark">{{ errorBanco }}</p>
            <BaseButton variant="outline" compact @click="cargarDatosBancarios">
              Reintentar
            </BaseButton>
          </div>

          <div v-else-if="bancoNoPermitido" class="space-y-2">
            <p class="font-body text-sm text-mist-dark">
              Los datos bancarios de transferencia están disponibles únicamente para cuentas de cliente verificadas.
            </p>
          </div>

          <div v-else-if="bancoRequiereAuth" class="space-y-3">
            <p class="font-body text-sm text-mist-dark">
              Inicia sesión con tu cuenta verificada para consultar los datos para transferencias presenciales directas.
            </p>
            <BaseButton to="/login" variant="primary">Iniciar sesión</BaseButton>
          </div>
        </ArmorPlate>
      </div>
    </div>
  </AppShell>
</template>
