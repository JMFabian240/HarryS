<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { RefreshCw } from 'lucide-vue-next'
import ArmorPlate from '@/shared/components/ArmorPlate.vue'
import BaseButton from '@/shared/components/BaseButton.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import { formatFechaHoraMx } from '@/shared/utils/datetime'
import { formatMxnFromCentavos } from '@/shared/utils/money'
import {
  getRankingRotacion,
  getReportePeriodo,
  getResumenDiario,
  listarBitacoraAuditoria,
  type RankingRotacionItem,
  type RegistroAuditoriaItem,
  type ReportePeriodoResponse,
  type ResumenDiarioResponse,
} from './api'
import { addDaysIsoDate, extractErrorMessage, safeFormatDateTime, todayMxDate } from './helpers'

type FinTab = 'diario' | 'periodo' | 'rotacion' | 'auditoria'

const hoy = todayMxDate()
const tabActiva = ref<FinTab>('diario')
const cargando = ref(false)
const error = ref<string | null>(null)

// Diario
const fechaDiario = ref(hoy)
const resumenDiario = ref<ResumenDiarioResponse | null>(null)

// Periodo
const periodoDesde = ref(addDaysIsoDate(hoy, -6))
const periodoHasta = ref(hoy)
const reportePeriodo = ref<ReportePeriodoResponse | null>(null)

// Rotación
const rotDesde = ref(addDaysIsoDate(hoy, -6))
const rotHasta = ref(hoy)
const rotOrden = ref<'desc' | 'asc'>('desc')
const rankingRotacion = ref<RankingRotacionItem[]>([])

// Auditoría
const audDesde = ref('')
const audHasta = ref('')
const audAccion = ref('')
const audSortBy = ref<'creado_en' | 'accion' | 'entidad'>('creado_en')
const audSortDir = ref<'desc' | 'asc'>('desc')
const auditoriaItems = ref<RegistroAuditoriaItem[]>([])
const auditoriaTotal = ref(0)
const auditoriaPage = ref(1)
const AUDITORIA_PAGE_SIZE = 20

let activeRequestSeq = 0

function nextRequestSeq(): number {
  activeRequestSeq += 1
  return activeRequestSeq
}

function totalPages(totalCount: number, size: number): number {
  return Math.max(1, Math.ceil(totalCount / size))
}

function validarRangoFechas(desde: string, hasta: string, obligatorio: boolean): string | null {
  if (obligatorio && (!desde || !hasta)) {
    return 'Debes seleccionar ambas fechas (desde y hasta).'
  }
  if (desde && hasta && desde > hasta) {
    return 'La fecha "desde" no puede ser posterior a la fecha "hasta".'
  }
  return null
}

async function cargarDiario(): Promise<void> {
  error.value = null
  if (!fechaDiario.value) {
    error.value = 'Selecciona una fecha operativa válida.'
    return
  }
  const seq = nextRequestSeq()
  cargando.value = true
  try {
    const resp = await getResumenDiario(fechaDiario.value)
    if (seq !== activeRequestSeq) {
      return
    }
    resumenDiario.value = resp
  } catch (err) {
    if (seq === activeRequestSeq) {
      error.value = extractErrorMessage(err, 'No fue posible cargar el resumen diario.')
    }
  } finally {
    if (seq === activeRequestSeq) {
      cargando.value = false
    }
  }
}

async function cargarPeriodo(): Promise<void> {
  error.value = null
  const validationError = validarRangoFechas(periodoDesde.value, periodoHasta.value, true)
  if (validationError) {
    error.value = validationError
    return
  }
  const seq = nextRequestSeq()
  cargando.value = true
  try {
    const resp = await getReportePeriodo(periodoDesde.value, periodoHasta.value)
    if (seq !== activeRequestSeq) {
      return
    }
    reportePeriodo.value = resp
  } catch (err) {
    if (seq === activeRequestSeq) {
      error.value = extractErrorMessage(err, 'No fue posible cargar el reporte por periodo.')
    }
  } finally {
    if (seq === activeRequestSeq) {
      cargando.value = false
    }
  }
}

async function cargarRotacion(): Promise<void> {
  error.value = null
  const validationError = validarRangoFechas(rotDesde.value, rotHasta.value, true)
  if (validationError) {
    error.value = validationError
    return
  }
  const seq = nextRequestSeq()
  cargando.value = true
  try {
    const resp = await getRankingRotacion(rotDesde.value, rotHasta.value, rotOrden.value)
    if (seq !== activeRequestSeq) {
      return
    }
    rankingRotacion.value = resp
  } catch (err) {
    if (seq === activeRequestSeq) {
      error.value = extractErrorMessage(err, 'No fue posible cargar el ranking de rotación.')
    }
  } finally {
    if (seq === activeRequestSeq) {
      cargando.value = false
    }
  }
}

async function cargarAuditoria(targetPage?: number): Promise<void> {
  error.value = null
  const validationError = validarRangoFechas(audDesde.value, audHasta.value, false)
  if (validationError) {
    error.value = validationError
    return
  }
  if (typeof targetPage === 'number') {
    auditoriaPage.value = Math.max(1, targetPage)
  }
  const seq = nextRequestSeq()
  cargando.value = true
  try {
    const resp = await listarBitacoraAuditoria({
      page: auditoriaPage.value,
      page_size: AUDITORIA_PAGE_SIZE,
      desde: audDesde.value || undefined,
      hasta: audHasta.value || undefined,
      accion: audAccion.value.trim() || undefined,
      sort_by: audSortBy.value,
      sort_dir: audSortDir.value,
    })
    if (seq !== activeRequestSeq) {
      return
    }
    auditoriaItems.value = resp.items
    auditoriaTotal.value = resp.total
    auditoriaPage.value = resp.page
  } catch (err) {
    if (seq === activeRequestSeq) {
      error.value = extractErrorMessage(err, 'No fue posible cargar la bitácora de auditoría.')
    }
  } finally {
    if (seq === activeRequestSeq) {
      cargando.value = false
    }
  }
}

function recargarTabActual(): void {
  if (tabActiva.value === 'diario') {
    void cargarDiario()
  } else if (tabActiva.value === 'periodo') {
    void cargarPeriodo()
  } else if (tabActiva.value === 'rotacion') {
    void cargarRotacion()
  } else {
    void cargarAuditoria()
  }
}

function seleccionarTab(tab: FinTab): void {
  tabActiva.value = tab
  recargarTabActual()
}

onMounted(() => {
  void cargarDiario()
})
</script>

<template>
  <div class="space-y-6">
    <header class="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
      <div class="min-w-0 space-y-1">
        <p class="font-mono text-[11px] font-bold uppercase tracking-[0.14em] text-cyan-bone">
          Reportes y auditoría (America/Mexico_City) · E1
        </p>
        <h1 class="font-display text-[28px] font-black uppercase leading-none tracking-[0.04em] text-ink-bone lg:text-[40px]">
          Finanzas y reportes
        </h1>
        <p class="font-body text-sm text-muted-bone">
          Total recaudado, COGS, ganancia neta base y pérdida por merma claramente separada.
        </p>
      </div>
      <BaseButton variant="outline-bone" compact on-bone :loading="cargando" @click="recargarTabActual">
        <RefreshCw class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
        <span>Actualizar</span>
      </BaseButton>
    </header>

    <nav
      role="tablist"
      class="flex gap-1 overflow-x-auto border-b-2 border-naval-hull pb-px"
      aria-label="Reportes financieros"
    >
      <button
        type="button"
        role="tab"
        :aria-selected="tabActiva === 'diario'"
        data-testid="fin-tab-diario"
        class="min-h-[44px] shrink-0 border-b-2 px-4 font-mono text-[11px] font-bold uppercase tracking-[0.1em]"
        :class="
          tabActiva === 'diario'
            ? 'border-cyan-bone bg-naval-hull text-holo-cyan'
            : 'border-transparent text-ink-bone hover:bg-bone-well'
        "
        @click="seleccionarTab('diario')"
      >
        Resumen diario
      </button>
      <button
        type="button"
        role="tab"
        :aria-selected="tabActiva === 'periodo'"
        data-testid="fin-tab-periodo"
        class="min-h-[44px] shrink-0 border-b-2 px-4 font-mono text-[11px] font-bold uppercase tracking-[0.1em]"
        :class="
          tabActiva === 'periodo'
            ? 'border-cyan-bone bg-naval-hull text-holo-cyan'
            : 'border-transparent text-ink-bone hover:bg-bone-well'
        "
        @click="seleccionarTab('periodo')"
      >
        Periodo
      </button>
      <button
        type="button"
        role="tab"
        :aria-selected="tabActiva === 'rotacion'"
        data-testid="fin-tab-rotacion"
        class="min-h-[44px] shrink-0 border-b-2 px-4 font-mono text-[11px] font-bold uppercase tracking-[0.1em]"
        :class="
          tabActiva === 'rotacion'
            ? 'border-cyan-bone bg-naval-hull text-holo-cyan'
            : 'border-transparent text-ink-bone hover:bg-bone-well'
        "
        @click="seleccionarTab('rotacion')"
      >
        Rotación
      </button>
      <button
        type="button"
        role="tab"
        :aria-selected="tabActiva === 'auditoria'"
        data-testid="fin-tab-auditoria"
        class="min-h-[44px] shrink-0 border-b-2 px-4 font-mono text-[11px] font-bold uppercase tracking-[0.1em]"
        :class="
          tabActiva === 'auditoria'
            ? 'border-cyan-bone bg-naval-hull text-holo-cyan'
            : 'border-transparent text-ink-bone hover:bg-bone-well'
        "
        @click="seleccionarTab('auditoria')"
      >
        Auditoría
      </button>
    </nav>

    <div
      v-if="error"
      role="alert"
      class="border-[1.5px] border-alert-bone bg-bone-note px-4 py-3 font-body text-sm font-semibold text-alert-bone"
    >
      {{ error }}
    </div>

    <!-- TAB DIARIO -->
    <section v-show="tabActiva === 'diario'" class="space-y-4">
      <ArmorPlate class="flex flex-wrap items-end gap-3">
        <div class="space-y-1">
          <label for="fin-fecha-diario" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
            Fecha operativa
          </label>
          <input
            id="fin-fecha-diario"
            v-model="fechaDiario"
            type="date"
            class="h-11 border border-mist-dark/35 bg-void-console px-3 font-mono text-sm text-bone-canvas"
          />
        </div>
        <BaseButton variant="primary" compact :loading="cargando" @click="cargarDiario">
          Consultar día
        </BaseButton>
      </ArmorPlate>

      <div v-if="resumenDiario" class="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <ArmorPlate hud class="space-y-1">
          <p class="font-mono text-[11px] uppercase tracking-[0.12em] text-mist-dark">
            Total recaudado
          </p>
          <p class="font-display text-3xl font-black tabular-nums text-amber-core">
            {{ formatMxnFromCentavos(resumenDiario.total_recaudado_centavos) }}
          </p>
        </ArmorPlate>
        <ArmorPlate class="space-y-1">
          <p class="font-mono text-[11px] uppercase tracking-[0.12em] text-mist-dark">Efectivo</p>
          <p class="font-display text-2xl font-extrabold tabular-nums text-bone-canvas">
            {{ formatMxnFromCentavos(resumenDiario.efectivo_centavos) }}
          </p>
        </ArmorPlate>
        <ArmorPlate class="space-y-1">
          <p class="font-mono text-[11px] uppercase tracking-[0.12em] text-mist-dark">
            Tarjeta terminal
          </p>
          <p class="font-display text-2xl font-extrabold tabular-nums text-bone-canvas">
            {{ formatMxnFromCentavos(resumenDiario.tarjeta_terminal_centavos) }}
          </p>
        </ArmorPlate>
        <ArmorPlate class="space-y-1">
          <p class="font-mono text-[11px] uppercase tracking-[0.12em] text-mist-dark">
            Transferencia
          </p>
          <p class="font-display text-2xl font-extrabold tabular-nums text-bone-canvas">
            {{ formatMxnFromCentavos(resumenDiario.transferencia_centavos) }}
          </p>
        </ArmorPlate>
        <ArmorPlate class="space-y-1 sm:col-span-2">
          <p class="font-mono text-[11px] uppercase tracking-[0.12em] text-mist-dark">
            Órdenes entregadas / Anulaciones
          </p>
          <p class="font-mono text-lg font-bold tabular-nums text-holo-cyan">
            {{ resumenDiario.ordenes_entregadas }} entregadas · {{ resumenDiario.anulaciones }} anuladas
          </p>
        </ArmorPlate>
        <ArmorPlate class="space-y-1 sm:col-span-2">
          <p class="font-mono text-[11px] uppercase tracking-[0.12em] text-mist-dark">
            Por cobrar (referencia)
          </p>
          <p class="font-mono text-lg font-bold tabular-nums text-mist-dark">
            {{ formatMxnFromCentavos(resumenDiario.fiado_por_cobrar_centavos) }}
          </p>
        </ArmorPlate>
      </div>
    </section>

    <!-- TAB PERIODO -->
    <section v-show="tabActiva === 'periodo'" class="space-y-4">
      <ArmorPlate class="flex flex-wrap items-end gap-3">
        <div class="space-y-1">
          <label for="fin-per-desde" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
            Desde
          </label>
          <input
            id="fin-per-desde"
            v-model="periodoDesde"
            type="date"
            class="h-11 border border-mist-dark/35 bg-void-console px-3 font-mono text-sm text-bone-canvas"
          />
        </div>
        <div class="space-y-1">
          <label for="fin-per-hasta" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
            Hasta
          </label>
          <input
            id="fin-per-hasta"
            v-model="periodoHasta"
            type="date"
            class="h-11 border border-mist-dark/35 bg-void-console px-3 font-mono text-sm text-bone-canvas"
          />
        </div>
        <BaseButton variant="primary" compact :loading="cargando" @click="cargarPeriodo">
          Consultar periodo
        </BaseButton>
      </ArmorPlate>

      <div v-if="reportePeriodo" class="space-y-4">
        <div class="grid gap-4 sm:grid-cols-3">
          <ArmorPlate hud class="space-y-1">
            <p class="font-mono text-[11px] uppercase tracking-[0.12em] text-mist-dark">
              Total recaudado
            </p>
            <p class="font-display text-3xl font-black tabular-nums text-amber-core">
              {{ formatMxnFromCentavos(reportePeriodo.total_recaudado_centavos) }}
            </p>
          </ArmorPlate>
          <ArmorPlate class="space-y-1">
            <p class="font-mono text-[11px] uppercase tracking-[0.12em] text-mist-dark">COGS</p>
            <p class="font-display text-3xl font-black tabular-nums text-bone-canvas">
              {{ formatMxnFromCentavos(reportePeriodo.cogs_centavos) }}
            </p>
          </ArmorPlate>
          <ArmorPlate hud class="space-y-1">
            <p class="font-mono text-[11px] uppercase tracking-[0.12em] text-ok-dark">
              Ganancia neta base
            </p>
            <p class="font-display text-3xl font-black tabular-nums text-ok-dark">
              {{ formatMxnFromCentavos(reportePeriodo.ganancia_neta_centavos) }}
            </p>
          </ArmorPlate>
        </div>

        <!-- Pérdida por merma claramente separada (informativa, RN-14) -->
        <ArmorPlate class="space-y-3 border-amber-core/50">
          <div class="flex flex-wrap items-center justify-between gap-2">
            <h2 class="font-display text-xl font-extrabold uppercase text-bone-canvas">
              Rubros informativos separados
            </h2>
            <StatusTag variant="amber">No alteran ganancia neta base</StatusTag>
          </div>
          <div class="grid gap-3 sm:grid-cols-2">
            <div class="border border-alert-dark/50 bg-void-console p-3">
              <p class="font-mono text-[11px] font-bold uppercase text-alert-dark">
                Pérdida por merma (informativa)
              </p>
              <p class="mt-1 font-display text-2xl font-black tabular-nums text-alert-dark">
                {{ formatMxnFromCentavos(reportePeriodo.perdida_merma_informativa_centavos) }}
              </p>
              <p class="mt-1 font-body text-xs text-mist-dark">
                Excluye insumos marcados como consumible menor (RN-14).
              </p>
            </div>
            <div class="border border-cyan-signal/25 bg-void-console p-3">
              <p class="font-mono text-[11px] font-bold uppercase text-mist-dark">
                Autoconsumo (informativo)
              </p>
              <p class="mt-1 font-display text-2xl font-black tabular-nums text-bone-canvas">
                {{ formatMxnFromCentavos(reportePeriodo.autoconsumo_informativo_centavos) }}
              </p>
              <p class="mt-1 font-body text-xs text-mist-dark">
                Bajas registradas como BAJA_AUTOCONSUMO a costo promedio.
              </p>
            </div>
          </div>
        </ArmorPlate>
      </div>
    </section>

    <!-- TAB ROTACIÓN -->
    <section v-show="tabActiva === 'rotacion'" class="space-y-4">
      <ArmorPlate class="flex flex-wrap items-end gap-3">
        <div class="space-y-1">
          <label for="fin-rot-desde" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
            Desde
          </label>
          <input
            id="fin-rot-desde"
            v-model="rotDesde"
            type="date"
            class="h-11 border border-mist-dark/35 bg-void-console px-3 font-mono text-sm text-bone-canvas"
          />
        </div>
        <div class="space-y-1">
          <label for="fin-rot-hasta" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
            Hasta
          </label>
          <input
            id="fin-rot-hasta"
            v-model="rotHasta"
            type="date"
            class="h-11 border border-mist-dark/35 bg-void-console px-3 font-mono text-sm text-bone-canvas"
          />
        </div>
        <div class="space-y-1">
          <label for="fin-rot-orden" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
            Orden
          </label>
          <select
            id="fin-rot-orden"
            v-model="rotOrden"
            class="h-11 border border-mist-dark/35 bg-void-console px-3 font-body text-sm text-bone-canvas"
          >
            <option value="desc">Más vendidos</option>
            <option value="asc">Menos vendidos</option>
          </select>
        </div>
        <BaseButton variant="primary" compact :loading="cargando" @click="cargarRotacion">
          Consultar
        </BaseButton>
      </ArmorPlate>

      <ArmorPlate v-if="rankingRotacion.length === 0" class="py-8 text-center font-body text-sm text-mist-dark">
        Sin datos de rotación para el periodo seleccionado.
      </ArmorPlate>

      <ArmorPlate v-else class="overflow-x-auto">
        <table class="w-full min-w-[500px] border-collapse text-left font-body text-sm">
          <thead class="border-b border-cyan-signal/20 font-mono text-[11px] uppercase text-mist-dark">
            <tr>
              <th class="py-2 pr-3">Producto</th>
              <th class="py-2 pr-3 text-right">Unidades vendidas</th>
              <th class="py-2 text-right">Ingresos</th>
            </tr>
          </thead>
          <tbody class="divide-y divide-cyan-signal/15">
            <tr v-for="item in rankingRotacion" :key="item.producto_id">
              <td class="py-2.5 pr-3 font-semibold text-bone-canvas">{{ item.nombre }}</td>
              <td class="py-2.5 pr-3 text-right font-mono text-sm font-bold tabular-nums text-holo-cyan">
                {{ item.unidades_vendidas }}
              </td>
              <td class="py-2.5 text-right font-mono text-sm font-bold tabular-nums text-amber-core">
                {{ formatMxnFromCentavos(item.ingresos_centavos) }}
              </td>
            </tr>
          </tbody>
        </table>
        <div class="flex flex-wrap items-center justify-between gap-2 border-t border-cyan-signal/20 pt-3">
          <span class="font-mono text-[11px] uppercase text-mist-dark">
            Página {{ auditoriaPage }} de {{ totalPages(auditoriaTotal, AUDITORIA_PAGE_SIZE) }}
          </span>
          <div class="flex gap-2">
            <BaseButton
              variant="outline"
              compact
              :disabled="cargando || auditoriaPage <= 1"
              @click="cargarAuditoria(auditoriaPage - 1)"
            >
              Anterior
            </BaseButton>
            <BaseButton
              variant="outline"
              compact
              :disabled="cargando || auditoriaPage >= totalPages(auditoriaTotal, AUDITORIA_PAGE_SIZE)"
              @click="cargarAuditoria(auditoriaPage + 1)"
            >
              Siguiente
            </BaseButton>
          </div>
        </div>
      </ArmorPlate>
    </section>

    <!-- TAB AUDITORÍA -->
    <section v-show="tabActiva === 'auditoria'" class="space-y-4">
      <ArmorPlate class="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
        <div class="space-y-1">
          <label for="fin-aud-desde" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
            Desde
          </label>
          <input
            id="fin-aud-desde"
            v-model="audDesde"
            type="date"
            class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm text-bone-canvas"
          />
        </div>
        <div class="space-y-1">
          <label for="fin-aud-hasta" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
            Hasta
          </label>
          <input
            id="fin-aud-hasta"
            v-model="audHasta"
            type="date"
            class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm text-bone-canvas"
          />
        </div>
        <div class="space-y-1">
          <label for="fin-aud-accion" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
            Acción
          </label>
          <input
            id="fin-aud-accion"
            v-model="audAccion"
            type="text"
            maxlength="80"
            placeholder="Ej. CONFIG_UPDATE"
            class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-xs text-bone-canvas placeholder:text-mist-dark"
          />
        </div>
        <div class="space-y-1">
          <label for="fin-aud-sort" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
            Ordenar por
          </label>
          <select
            id="fin-aud-sort"
            v-model="audSortBy"
            class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-body text-xs text-bone-canvas"
          >
            <option value="creado_en">Fecha</option>
            <option value="accion">Acción</option>
            <option value="entidad">Entidad</option>
          </select>
        </div>
        <div class="flex items-end gap-2">
          <select
            v-model="audSortDir"
            aria-label="Dirección de ordenamiento"
            class="h-11 flex-1 border border-mist-dark/35 bg-void-console px-2 font-mono text-xs text-bone-canvas"
          >
            <option value="desc">DESC</option>
            <option value="asc">ASC</option>
          </select>
          <BaseButton variant="primary" compact :loading="cargando" @click="cargarAuditoria(1)">
            Filtrar
          </BaseButton>
        </div>
      </ArmorPlate>

      <ArmorPlate v-if="auditoriaItems.length === 0" class="py-8 text-center font-body text-sm text-mist-dark">
        Sin eventos de auditoría para los filtros seleccionados.
      </ArmorPlate>

      <ArmorPlate v-else class="space-y-2 overflow-x-auto">
        <p class="font-mono text-[11px] uppercase text-mist-dark">Total registros: {{ auditoriaTotal }}</p>
        <table class="w-full min-w-[700px] border-collapse text-left font-body text-sm">
          <thead class="border-b border-cyan-signal/20 font-mono text-[11px] uppercase text-mist-dark">
            <tr>
              <th class="py-2 pr-3">ID</th>
              <th class="py-2 pr-3">Acción</th>
              <th class="py-2 pr-3">Entidad</th>
              <th class="py-2 pr-3">Actor</th>
              <th class="py-2 pr-3">Motivo</th>
              <th class="py-2">Fecha</th>
            </tr>
          </thead>
          <tbody class="divide-y divide-cyan-signal/15">
            <tr v-for="ev in auditoriaItems" :key="ev.id">
              <td class="py-2.5 pr-3 font-mono text-xs text-mist-dark">#{{ ev.id }}</td>
              <td class="py-2.5 pr-3 font-mono text-xs font-bold text-holo-cyan">{{ ev.accion }}</td>
              <td class="py-2.5 pr-3 font-mono text-xs text-bone-canvas">
                {{ ev.entidad }}<span v-if="ev.entidad_id !== null && ev.entidad_id !== undefined"> #{{ ev.entidad_id }}</span>
              </td>
              <td class="py-2.5 pr-3 font-mono text-xs text-mist-dark">
                {{ ev.actor_sistema ?? (ev.actor_id ? `Actor #${ev.actor_id}` : '—') }}
              </td>
              <td class="py-2.5 pr-3 text-xs text-mist-dark">{{ ev.motivo ?? '—' }}</td>
              <td class="py-2.5 font-mono text-xs text-mist-dark">
                {{ safeFormatDateTime(ev.creado_en, formatFechaHoraMx) }}
              </td>
            </tr>
          </tbody>
        </table>
        <div class="flex flex-wrap items-center justify-between gap-2 border-t border-cyan-signal/20 pt-3">
          <span class="font-mono text-[11px] uppercase text-mist-dark">
            Página {{ auditoriaPage }} de {{ totalPages(auditoriaTotal, AUDITORIA_PAGE_SIZE) }}
          </span>
          <div class="flex gap-2">
            <BaseButton
              variant="outline"
              compact
              :disabled="cargando || auditoriaPage <= 1"
              @click="cargarAuditoria(auditoriaPage - 1)"
            >
              Anterior
            </BaseButton>
            <BaseButton
              variant="outline"
              compact
              :disabled="cargando || auditoriaPage >= totalPages(auditoriaTotal, AUDITORIA_PAGE_SIZE)"
              @click="cargarAuditoria(auditoriaPage + 1)"
            >
              Siguiente
            </BaseButton>
          </div>
        </div>
      </ArmorPlate>
    </section>
  </div>
</template>
