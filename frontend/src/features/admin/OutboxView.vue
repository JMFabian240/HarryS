<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { Mail, RefreshCw } from 'lucide-vue-next'
import ArmorPlate from '@/shared/components/ArmorPlate.vue'
import BaseButton from '@/shared/components/BaseButton.vue'
import PowerMeter from '@/shared/components/PowerMeter.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import { formatFechaHoraMx } from '@/shared/utils/datetime'
import {
  listarEstadoOutbox,
  type EmailOutboxItem,
  type EmailProveedorUsoResumen,
  type EstadoCorreoOutbox,
  type PrioridadCorreo,
} from './api'
import { extractErrorMessage, safeFormatDateTime } from './helpers'

const cargando = ref(false)
const error = ref<string | null>(null)
const items = ref<EmailOutboxItem[]>([])
const proveedores = ref<EmailProveedorUsoResumen[]>([])
const total = ref(0)
const page = ref(1)
const PAGE_SIZE = 20
const filtroEstado = ref<EstadoCorreoOutbox | ''>('')
const filtroPrioridad = ref<PrioridadCorreo | ''>('')

function totalPages(totalCount: number, size: number): number {
  return Math.max(1, Math.ceil(totalCount / size))
}

function porcentajeUso(enviados: number, limite: number): number {
  if (limite <= 0) {
    return 0
  }
  return Math.min(100, Math.round((enviados / limite) * 100))
}

function variantEstado(estado: EstadoCorreoOutbox): 'ok' | 'amber' | 'danger' | 'neutral' {
  switch (estado) {
    case 'ENVIADO':
      return 'ok'
    case 'PENDIENTE':
      return 'amber'
    case 'FALLIDO':
    case 'EXPIRADO':
      return 'danger'
    default:
      return 'neutral'
  }
}

async function cargarOutbox(targetPage?: number): Promise<void> {
  if (typeof targetPage === 'number') {
    page.value = Math.max(1, targetPage)
  }
  cargando.value = true
  error.value = null
  try {
    const resp = await listarEstadoOutbox({
      page: page.value,
      page_size: PAGE_SIZE,
      estado: filtroEstado.value,
      prioridad: filtroPrioridad.value,
    })
    items.value = resp.items
    proveedores.value = resp.proveedores
    total.value = resp.total
    page.value = resp.page
  } catch (err) {
    error.value = extractErrorMessage(err, 'No fue posible consultar el estado del outbox.')
  } finally {
    cargando.value = false
  }
}

function aplicarFiltros(): void {
  void cargarOutbox(1)
}

onMounted(() => {
  void cargarOutbox()
})
</script>

<template>
  <div class="space-y-6">
    <header class="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
      <div class="min-w-0 space-y-1">
        <p class="font-mono text-[11px] font-bold uppercase tracking-[0.14em] text-cyan-bone">
          Correo transaccional (sin PII) · E1
        </p>
        <h1 class="font-display text-[28px] font-black uppercase leading-none tracking-[0.04em] text-ink-bone lg:text-[40px]">
          Monitor Outbox
        </h1>
        <p class="font-body text-sm text-muted-bone">
          Estado de la cola email_outbox, cuotas diarias/mensuales y errores sanitizados (RF-109, PS-49).
        </p>
      </div>
      <BaseButton
        variant="outline-bone"
        compact
        on-bone
        data-testid="outbox-refresh"
        :loading="cargando"
        @click="cargarOutbox()"
      >
        <RefreshCw class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
        <span>Actualizar</span>
      </BaseButton>
    </header>

    <div
      v-if="error"
      role="alert"
      class="flex flex-wrap items-center justify-between gap-3 border-[1.5px] border-alert-bone bg-bone-note px-4 py-3 text-alert-bone"
    >
      <p class="font-body text-sm font-semibold">{{ error }}</p>
      <BaseButton variant="danger-outline" compact on-bone @click="cargarOutbox()">
        Reintentar
      </BaseButton>
    </div>

    <!-- Cuotas de proveedores SMTP -->
    <section v-if="proveedores.length > 0" class="grid gap-4 md:grid-cols-2">
      <ArmorPlate v-for="prov in proveedores" :key="prov.proveedor" class="space-y-3">
        <div class="flex flex-wrap items-center justify-between gap-2">
          <div class="flex items-center gap-2">
            <Mail class="h-4 w-4 text-holo-cyan" :stroke-width="2" aria-hidden="true" />
            <h2 class="font-display text-xl font-extrabold uppercase tracking-[0.04em] text-bone-canvas">
              {{ prov.proveedor }}
            </h2>
          </div>
          <StatusTag :variant="prov.cuota_agotada_hasta ? 'danger' : 'ok'">
            {{ prov.cuota_agotada_hasta ? 'Cuota agotada' : 'Disponible' }}
          </StatusTag>
        </div>

        <div class="space-y-2">
          <PowerMeter
            label="Cuota diaria"
            :value="porcentajeUso(prov.enviados_hoy, prov.limite_diario)"
            :variant="prov.enviados_hoy >= prov.limite_diario ? 'alert' : 'amber'"
          />
          <p class="font-mono text-xs tabular-nums text-mist-dark">
            Hoy: {{ prov.enviados_hoy }} / {{ prov.limite_diario }}
          </p>
        </div>

        <div class="space-y-2">
          <PowerMeter
            label="Cuota mensual"
            :value="porcentajeUso(prov.enviados_mes, prov.limite_mensual)"
            :variant="prov.enviados_mes >= prov.limite_mensual ? 'alert' : 'cyan'"
          />
          <p class="font-mono text-xs tabular-nums text-mist-dark">
            Mes: {{ prov.enviados_mes }} / {{ prov.limite_mensual }}
          </p>
        </div>

        <p v-if="prov.cuota_agotada_hasta" class="font-mono text-[11px] text-alert-dark">
          Pausado hasta: {{ safeFormatDateTime(prov.cuota_agotada_hasta, formatFechaHoraMx) }}
        </p>
      </ArmorPlate>
    </section>

    <!-- Filtros -->
    <ArmorPlate class="flex flex-wrap items-end justify-between gap-4">
      <div class="flex flex-wrap items-end gap-3">
        <div class="space-y-1">
          <label for="outbox-filter-estado" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
            Estado
          </label>
          <select
            id="outbox-filter-estado"
            v-model="filtroEstado"
            data-testid="outbox-filter-estado"
            class="h-11 min-w-[160px] border border-mist-dark/35 bg-void-console px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
            @change="aplicarFiltros"
          >
            <option value="">Todos</option>
            <option value="PENDIENTE">PENDIENTE</option>
            <option value="ENVIADO">ENVIADO</option>
            <option value="FALLIDO">FALLIDO</option>
            <option value="EXPIRADO">EXPIRADO</option>
          </select>
        </div>

        <div class="space-y-1">
          <label for="outbox-filter-prioridad" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
            Prioridad
          </label>
          <select
            id="outbox-filter-prioridad"
            v-model="filtroPrioridad"
            data-testid="outbox-filter-prioridad"
            class="h-11 min-w-[140px] border border-mist-dark/35 bg-void-console px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
            @change="aplicarFiltros"
          >
            <option value="">Todas</option>
            <option value="P1">P1 (Crítico)</option>
            <option value="P2">P2 (Informativo)</option>
          </select>
        </div>
      </div>

      <StatusTag variant="steel">{{ total }} registros</StatusTag>
    </ArmorPlate>

    <!-- Tabla de cola -->
    <ArmorPlate v-if="cargando" class="animate-pulse space-y-3">
      <div class="h-5 w-48 bg-naval-hull-elevated" />
      <div class="h-10 w-full bg-naval-hull-elevated" />
      <div class="h-10 w-full bg-naval-hull-elevated" />
    </ArmorPlate>

    <ArmorPlate v-else-if="items.length === 0" class="py-8 text-center">
      <p class="font-display text-xl font-extrabold uppercase text-bone-canvas">
        Sin correos en cola
      </p>
      <p class="mt-1 font-body text-sm text-mist-dark">
        No hay registros que coincidan con el filtro seleccionado.
      </p>
    </ArmorPlate>

    <ArmorPlate v-else class="overflow-x-auto">
      <table class="w-full min-w-[700px] border-collapse text-left font-body text-sm">
        <thead class="border-b border-cyan-signal/20 font-mono text-[11px] uppercase tracking-[0.12em] text-mist-dark">
          <tr>
            <th class="py-2 pr-3">ID</th>
            <th class="py-2 pr-3">Plantilla</th>
            <th class="py-2 pr-3">Prioridad</th>
            <th class="py-2 pr-3">Estado</th>
            <th class="py-2 pr-3 text-right">Intentos</th>
            <th class="py-2 pr-3">Creado</th>
            <th class="py-2 pr-3">Enviado</th>
            <th class="py-2">Último error</th>
          </tr>
        </thead>
        <tbody class="divide-y divide-cyan-signal/15">
          <tr v-for="item in items" :key="item.id">
            <td class="py-2.5 pr-3 font-mono text-xs tabular-nums text-mist-dark">#{{ item.id }}</td>
            <td class="py-2.5 pr-3 font-mono text-xs font-bold text-bone-canvas">{{ item.plantilla }}</td>
            <td class="py-2.5 pr-3">
              <StatusTag :variant="item.prioridad === 'P1' ? 'amber' : 'cyan'">
                {{ item.prioridad }}
              </StatusTag>
            </td>
            <td class="py-2.5 pr-3">
              <StatusTag :variant="variantEstado(item.estado)">{{ item.estado }}</StatusTag>
            </td>
            <td class="py-2.5 pr-3 text-right font-mono text-xs tabular-nums text-bone-canvas">
              {{ item.intentos }}
            </td>
            <td class="py-2.5 pr-3 font-mono text-xs text-mist-dark">
              {{ safeFormatDateTime(item.creado_en, formatFechaHoraMx) }}
            </td>
            <td class="py-2.5 pr-3 font-mono text-xs text-mist-dark">
              {{ safeFormatDateTime(item.enviado_en, formatFechaHoraMx) }}
            </td>
            <td class="py-2.5 font-body text-xs text-alert-dark">
              {{ item.ultimo_error ?? '—' }}
            </td>
          </tr>
        </tbody>
      </table>
      <div class="mt-3 flex flex-wrap items-center justify-between gap-2 border-t border-cyan-signal/20 pt-3">
        <span class="font-mono text-[11px] uppercase text-mist-dark">
          Página {{ page }} de {{ totalPages(total, PAGE_SIZE) }}
        </span>
        <div class="flex gap-2">
          <BaseButton
            variant="outline"
            compact
            :disabled="cargando || page <= 1"
            @click="cargarOutbox(page - 1)"
          >
            Anterior
          </BaseButton>
          <BaseButton
            variant="outline"
            compact
            :disabled="cargando || page >= totalPages(total, PAGE_SIZE)"
            @click="cargarOutbox(page + 1)"
          >
            Siguiente
          </BaseButton>
        </div>
      </div>
    </ArmorPlate>
  </div>
</template>
