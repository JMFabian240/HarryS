<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { AlertTriangle, RefreshCw, RotateCcw, Save } from 'lucide-vue-next'
import ArmorPlate from '@/shared/components/ArmorPlate.vue'
import BaseButton from '@/shared/components/BaseButton.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import { formatMxnFromCentavos } from '@/shared/utils/money'
import {
  actualizarConfiguracionSistema,
  getConfiguracionSistema,
  restablecerConfiguracionSistema,
  type ConfiguracionSistemaDto,
  type ConfiguracionSistemaPatchRequest,
} from './api'
import { extractErrorMessage, formatCentavosToInput, parsePesosToCentavos } from './helpers'
import { useModalFocus } from './useModalFocus'

const cargando = ref(false)
const guardando = ref(false)
const restableciendo = ref(false)
const modalResetAbierto = ref(false)
const resetModalRef = ref<HTMLElement | null>(null)

const error = ref<string | null>(null)
const resetError = ref<string | null>(null)
const mensajeExito = ref<string | null>(null)

const original = ref<ConfiguracionSistemaDto | null>(null)
const form = ref<ConfiguracionSistemaDto | null>(null)
const limiteFiadoPesos = ref('0.00')
const tasaPuntoPesos = ref('0.00')

function aplicarConfig(cfg: ConfiguracionSistemaDto): void {
  original.value = { ...cfg }
  form.value = { ...cfg }
  limiteFiadoPesos.value = formatCentavosToInput(cfg.limite_fiado_general_centavos)
  tasaPuntoPesos.value = formatCentavosToInput(cfg.tasa_centavos_por_punto)
}

async function cargarConfiguracion(): Promise<void> {
  cargando.value = true
  error.value = null
  try {
    const cfg = await getConfiguracionSistema()
    aplicarConfig(cfg)
  } catch (err) {
    error.value = extractErrorMessage(err, 'No fue posible cargar la configuración del sistema.')
  } finally {
    cargando.value = false
  }
}

const NUMERIC_FIELD_LABELS: Partial<Record<keyof ConfiguracionSistemaDto, string>> = {
  corte_minutos_default: 'Corte default (min)',
  limite_cancelacion_min: 'Límite cancelación (min)',
  gracia_cancelacion_min: 'Gracia cancelación (min)',
  expiracion_ventana_min: 'Expiración ventana (min)',
  expiracion_horas: 'Expiración cierre (h)',
  depuracion_cuentas_horas: 'Depuración cuentas (h)',
  max_unidades_por_producto_app: 'Máx. unidades por producto',
  max_ordenes_activas_cliente: 'Máx. órdenes activas',
  max_canjes_activos_cliente: 'Máx. canjes activos',
  max_dias_reprogramacion: 'Máx. días reprogramación',
  limite_strikes: 'Límite de strikes',
  meta_rehabilitacion_strikes: 'Meta rehabilitación strikes',
  depuracion_correos_dias: 'Depuración correos (días)',
}

function construirPatch(): ConfiguracionSistemaPatchRequest | null {
  if (!original.value || !form.value) {
    return null
  }
  const fiadoCentavos = parsePesosToCentavos(limiteFiadoPesos.value)
  const tasaCentavos = parsePesosToCentavos(tasaPuntoPesos.value)
  if (fiadoCentavos === null) {
    error.value = 'El límite de fiado debe ser un importe válido con hasta 2 decimales.'
    return null
  }
  if (tasaCentavos === null || tasaCentavos < 1) {
    error.value = 'La tasa por punto debe ser un importe válido mayor a $0.00.'
    return null
  }

  for (const [field, label] of Object.entries(NUMERIC_FIELD_LABELS) as Array<
    [keyof ConfiguracionSistemaDto, string]
  >) {
    const rawValue = form.value[field]
    if (typeof rawValue !== 'number' || !Number.isFinite(rawValue)) {
      error.value = `El campo "${label}" debe contener un número válido.`
      return null
    }
  }

  const next: ConfiguracionSistemaDto = {
    ...form.value,
    limite_fiado_general_centavos: fiadoCentavos,
    tasa_centavos_por_punto: tasaCentavos,
  }

  const diff: ConfiguracionSistemaPatchRequest = {}
  const orig = original.value
  const keys = Object.keys(orig) as Array<keyof ConfiguracionSistemaDto>
  for (const key of keys) {
    if (next[key] !== orig[key]) {
      assignConfigField(diff, key, next[key])
    }
  }
  return diff
}

function assignConfigField<K extends keyof ConfiguracionSistemaDto>(
  target: ConfiguracionSistemaPatchRequest,
  key: K,
  value: ConfiguracionSistemaDto[K],
): void {
  target[key] = value
}

const hayCambios = computed(() => {
  if (!original.value || !form.value) {
    return false
  }
  const fiado = parsePesosToCentavos(limiteFiadoPesos.value)
  const tasa = parsePesosToCentavos(tasaPuntoPesos.value)
  if (fiado !== original.value.limite_fiado_general_centavos) {
    return true
  }
  if (tasa !== original.value.tasa_centavos_por_punto) {
    return true
  }
  const keys = Object.keys(original.value) as Array<keyof ConfiguracionSistemaDto>
  return keys.some((k) => {
    if (k === 'limite_fiado_general_centavos' || k === 'tasa_centavos_por_punto') {
      return false
    }
    return form.value?.[k] !== original.value?.[k]
  })
})

async function guardarConfiguracion(): Promise<void> {
  error.value = null
  mensajeExito.value = null
  const patch = construirPatch()
  if (!patch) {
    return
  }
  if (Object.keys(patch).length === 0) {
    mensajeExito.value = 'No hay cambios pendientes por guardar.'
    return
  }

  guardando.value = true
  try {
    const updated = await actualizarConfiguracionSistema(patch)
    aplicarConfig(updated)
    mensajeExito.value = 'Configuración global actualizada y auditada.'
  } catch (err) {
    error.value = extractErrorMessage(err, 'No fue posible guardar la configuración.')
  } finally {
    guardando.value = false
  }
}

async function confirmarRestablecer(): Promise<void> {
  restableciendo.value = true
  resetError.value = null
  error.value = null
  mensajeExito.value = null
  try {
    const restored = await restablecerConfiguracionSistema()
    aplicarConfig(restored)
    modalResetAbierto.value = false
    mensajeExito.value = 'Valores de fábrica restablecidos en configuracion_sistema (id = 1).'
  } catch (err) {
    resetError.value = extractErrorMessage(err, 'No fue posible restablecer la configuración.')
  } finally {
    restableciendo.value = false
  }
}

function abrirModalReset(): void {
  resetError.value = null
  modalResetAbierto.value = true
}

function cerrarModalReset(): void {
  if (restableciendo.value) {
    return
  }
  resetError.value = null
  modalResetAbierto.value = false
}

useModalFocus(modalResetAbierto, resetModalRef, cerrarModalReset)

onMounted(() => {
  void cargarConfiguracion()
})
</script>

<template>
  <div class="space-y-6">
    <header class="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
      <div class="min-w-0 space-y-1">
        <p class="font-mono text-[11px] font-bold uppercase tracking-[0.14em] text-cyan-bone">
          Parámetros globales (singleton id = 1) · E1
        </p>
        <h1 class="font-display text-[28px] font-black uppercase leading-none tracking-[0.04em] text-ink-bone lg:text-[40px]">
          Configuración
        </h1>
        <p class="font-body text-sm text-muted-bone">
          Actualización parcial con JSON Merge Patch (RFC 7396) registrada en auditoría.
        </p>
      </div>
      <div class="flex flex-wrap items-center gap-2">
        <BaseButton variant="outline-bone" compact on-bone :loading="cargando" @click="cargarConfiguracion">
          <RefreshCw class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
          <span>Recargar</span>
        </BaseButton>
        <BaseButton
          variant="danger-outline"
          compact
          on-bone
          data-testid="cfg-reset-open"
          :disabled="cargando || guardando"
          @click="abrirModalReset"
        >
          <RotateCcw class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
          <span>Restablecer valores de fábrica</span>
        </BaseButton>
      </div>
    </header>

    <div
      v-if="error"
      role="alert"
      class="border-[1.5px] border-alert-bone bg-bone-note px-4 py-3 font-body text-sm font-semibold text-alert-bone"
    >
      {{ error }}
    </div>

    <div
      v-if="mensajeExito"
      role="status"
      class="border-[1.5px] border-ok-bone bg-bone-note px-4 py-3 font-body text-sm font-semibold text-ok-bone"
    >
      {{ mensajeExito }}
    </div>

    <div v-if="cargando || !form" class="grid gap-4 lg:grid-cols-2">
      <ArmorPlate v-for="n in 4" :key="n" class="animate-pulse space-y-3">
        <div class="h-5 w-40 bg-naval-hull-elevated" />
        <div class="h-11 w-full bg-naval-hull-elevated" />
      </ArmorPlate>
    </div>

    <form v-else class="space-y-6" @submit.prevent="guardarConfiguracion">
      <div class="grid gap-4 lg:grid-cols-2">
        <!-- Punto fijo y datos bancarios -->
        <ArmorPlate class="space-y-4">
          <div class="flex items-center justify-between">
            <h2 class="font-display text-xl font-extrabold uppercase tracking-[0.04em] text-bone-canvas">
              Punto fijo y transferencia
            </h2>
            <StatusTag variant="cyan">SPEI</StatusTag>
          </div>
          <div class="grid gap-3">
            <div class="space-y-1">
              <label for="cfg-punto-fijo" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Punto fijo de entrega
              </label>
              <input
                id="cfg-punto-fijo"
                v-model="form.punto_fijo"
                data-testid="cfg-punto-fijo"
                type="text"
                maxlength="200"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>
            <div class="space-y-1">
              <label for="cfg-banco" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Banco
              </label>
              <input
                id="cfg-banco"
                v-model="form.banco"
                type="text"
                maxlength="100"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>
            <div class="space-y-1">
              <label for="cfg-titular" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Titular
              </label>
              <input
                id="cfg-titular"
                v-model="form.titular"
                type="text"
                maxlength="150"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>
            <div class="space-y-1">
              <label for="cfg-clabe" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                CLABE o cuenta
              </label>
              <input
                id="cfg-clabe"
                v-model="form.clabe_o_cuenta"
                type="text"
                maxlength="32"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>
            <div class="space-y-1">
              <label for="cfg-referencia" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Instrucción de referencia
              </label>
              <input
                id="cfg-referencia"
                v-model="form.referencia_instruccion"
                type="text"
                maxlength="250"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>
          </div>
        </ArmorPlate>

        <!-- Tiempos y expiraciones -->
        <ArmorPlate class="space-y-4">
          <div class="flex items-center justify-between">
            <h2 class="font-display text-xl font-extrabold uppercase tracking-[0.04em] text-bone-canvas">
              Tiempos operativos
            </h2>
            <StatusTag variant="amber">L–V</StatusTag>
          </div>
          <div class="grid gap-3 sm:grid-cols-2">
            <div class="space-y-1">
              <label for="cfg-corte-default" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Corte default (min)
              </label>
              <input
                id="cfg-corte-default"
                v-model.number="form.corte_minutos_default"
                type="number"
                min="0"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>
            <div class="space-y-1">
              <label for="cfg-lim-cancel" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Límite cancelación (min)
              </label>
              <input
                id="cfg-lim-cancel"
                v-model.number="form.limite_cancelacion_min"
                type="number"
                min="0"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>
            <div class="space-y-1">
              <label for="cfg-gracia" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Gracia cancelación (min)
              </label>
              <input
                id="cfg-gracia"
                v-model.number="form.gracia_cancelacion_min"
                type="number"
                min="0"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>
            <div class="space-y-1">
              <label for="cfg-exp-ventana" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Expiración ventana (5–120 min)
              </label>
              <input
                id="cfg-exp-ventana"
                v-model.number="form.expiracion_ventana_min"
                type="number"
                min="5"
                max="120"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>
            <div class="space-y-1">
              <label for="cfg-exp-horas" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Expiración cierre (1.0–2.0 h)
              </label>
              <input
                id="cfg-exp-horas"
                v-model.number="form.expiracion_horas"
                type="number"
                step="0.1"
                min="1"
                max="2"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>
            <div class="space-y-1">
              <label for="cfg-dep-cuentas" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Depuración cuentas (24–48 h)
              </label>
              <input
                id="cfg-dep-cuentas"
                v-model.number="form.depuracion_cuentas_horas"
                type="number"
                min="24"
                max="48"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>
            <div class="space-y-1 sm:col-span-2">
              <label for="cfg-dep-correos" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Depuración correos P2 (días)
              </label>
              <input
                id="cfg-dep-correos"
                v-model.number="form.depuracion_correos_dias"
                type="number"
                min="1"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>
            <label for="cfg-excepcion-viernes" class="flex cursor-pointer items-center gap-2 sm:col-span-2">
              <input
                id="cfg-excepcion-viernes"
                v-model="form.excepcion_viernes_activa"
                type="checkbox"
                class="h-5 w-5 accent-amber-core"
              />
              <span class="font-body text-sm text-bone-canvas">Excepción de viernes activa</span>
            </label>
          </div>
        </ArmorPlate>

        <!-- Límites operativos -->
        <ArmorPlate class="space-y-4">
          <h2 class="font-display text-xl font-extrabold uppercase tracking-[0.04em] text-bone-canvas">
            Límites y disciplina
          </h2>
          <div class="grid gap-3 sm:grid-cols-2">
            <div class="space-y-1">
              <label for="cfg-max-unidades" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Máx. unidades por producto (app)
              </label>
              <input
                id="cfg-max-unidades"
                v-model.number="form.max_unidades_por_producto_app"
                type="number"
                min="1"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>
            <div class="space-y-1">
              <label for="cfg-max-ordenes" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Máx. órdenes activas / cliente
              </label>
              <input
                id="cfg-max-ordenes"
                v-model.number="form.max_ordenes_activas_cliente"
                type="number"
                min="1"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>
            <div class="space-y-1">
              <label for="cfg-max-canjes" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Máx. canjes activos / cliente
              </label>
              <input
                id="cfg-max-canjes"
                v-model.number="form.max_canjes_activos_cliente"
                type="number"
                min="1"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>
            <div class="space-y-1">
              <label for="cfg-max-reprog" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Máx. días reprogramación
              </label>
              <input
                id="cfg-max-reprog"
                v-model.number="form.max_dias_reprogramacion"
                type="number"
                min="1"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>
            <div class="space-y-1">
              <label for="cfg-limite-strikes" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Límite de strikes
              </label>
              <input
                id="cfg-limite-strikes"
                v-model.number="form.limite_strikes"
                type="number"
                min="1"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>
            <div class="space-y-1">
              <label for="cfg-meta-rehab" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Meta rehabilitación strikes
              </label>
              <input
                id="cfg-meta-rehab"
                v-model.number="form.meta_rehabilitacion_strikes"
                type="number"
                min="1"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>
          </div>
        </ArmorPlate>

        <!-- Parámetros monetarios globales -->
        <ArmorPlate class="space-y-4">
          <h2 class="font-display text-xl font-extrabold uppercase tracking-[0.04em] text-bone-canvas">
            Fiado y puntos (MXN)
          </h2>
          <p class="font-body text-xs text-mist-dark">
            Estos valores se almacenan como enteros en centavos en el servidor. No habilitan fiado ni
            recompensas en venta directa de Entrega 1.
          </p>
          <div class="space-y-3">
            <label for="cfg-fiado-activo" class="flex cursor-pointer items-center gap-2">
              <input
                id="cfg-fiado-activo"
                v-model="form.fiado_general_activo"
                type="checkbox"
                class="h-5 w-5 accent-amber-core"
              />
              <span class="font-body text-sm text-bone-canvas">Fiado general activo</span>
            </label>
            <div class="space-y-1">
              <label for="cfg-fiado-limite" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Límite fiado general (MXN)
              </label>
              <input
                id="cfg-fiado-limite"
                v-model="limiteFiadoPesos"
                type="text"
                inputmode="decimal"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
              <p class="font-mono text-[11px] text-mist-dark">
                Actual: {{ formatMxnFromCentavos(original?.limite_fiado_general_centavos ?? 0) }}
              </p>
            </div>
            <div class="space-y-1">
              <label for="cfg-tasa-puntos" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Gasto por cada punto (MXN)
              </label>
              <input
                id="cfg-tasa-puntos"
                v-model="tasaPuntoPesos"
                type="text"
                inputmode="decimal"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
              <p class="font-mono text-[11px] text-mist-dark">
                Actual: {{ formatMxnFromCentavos(original?.tasa_centavos_por_punto ?? 1000) }}
              </p>
            </div>
          </div>
        </ArmorPlate>
      </div>

      <div class="flex flex-wrap items-center justify-end gap-3">
        <BaseButton
          variant="primary"
          type="submit"
          data-testid="cfg-save"
          :loading="guardando"
          :disabled="!hayCambios"
        >
          <Save class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
          <span>Guardar cambios</span>
        </BaseButton>
      </div>
    </form>

    <!-- Modal de confirmación de restablecimiento de fábrica (RF-122) -->
    <div
      v-if="modalResetAbierto"
      ref="resetModalRef"
      role="dialog"
      aria-modal="true"
      aria-labelledby="cfg-reset-title"
      tabindex="-1"
      class="fixed inset-0 z-50 flex items-center justify-center bg-void-console/80 p-4"
      @keydown.escape.stop="cerrarModalReset"
    >
      <ArmorPlate hud class="w-full max-w-lg space-y-4">
        <div
          v-if="resetError"
          role="alert"
          class="border border-alert-dark bg-void-console px-3 py-2 font-body text-xs font-semibold text-alert-dark"
        >
          {{ resetError }}
        </div>
        <div class="flex items-start gap-3">
          <AlertTriangle class="mt-0.5 h-6 w-6 shrink-0 text-amber-core" :stroke-width="2" aria-hidden="true" />
          <div class="space-y-1">
            <h2 id="cfg-reset-title" class="font-display text-2xl font-extrabold uppercase text-bone-canvas">
              Restablecer valores de fábrica
            </h2>
            <p class="font-body text-sm text-mist-dark">
              Esta acción restablece únicamente los parámetros globales de
              <span class="font-mono text-holo-cyan">configuracion_sistema (id = 1)</span> a sus
              valores preestablecidos y registra el evento en auditoría.
            </p>
            <p class="font-body text-sm font-semibold text-bone-canvas">
              Nunca modifica los horarios L–V, ventanas de entrega ni precios o costos (COGS)
              históricos congelados en órdenes previas (RF-122).
            </p>
          </div>
        </div>
        <div class="flex flex-wrap justify-end gap-2 border-t border-cyan-signal/20 pt-3">
          <BaseButton variant="outline" :disabled="restableciendo" @click="cerrarModalReset">
            Cancelar
          </BaseButton>
          <BaseButton
            variant="danger-outline"
            data-testid="cfg-reset-confirm"
            :loading="restableciendo"
            @click="confirmarRestablecer"
          >
            Confirmar restablecimiento
          </BaseButton>
        </div>
      </ArmorPlate>
    </div>
  </div>
</template>
