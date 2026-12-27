<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { CalendarOff, Plus, RefreshCw, Save, Trash2 } from 'lucide-vue-next'
import ArmorPlate from '@/shared/components/ArmorPlate.vue'
import BaseButton from '@/shared/components/BaseButton.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import type { DiaSemanaHabil, EstadoTienda } from '@/shared/api/types'
import {
  actualizarHorariosSemana,
  getHorariosAdmin,
  type DiaHorarioAdminConfig,
  type VentanaAdminConfig,
} from './api'
import { extractErrorMessage } from './helpers'

const DIAS_HABILES: Array<{ value: DiaSemanaHabil; label: string }> = [
  { value: 1, label: 'Lunes' },
  { value: 2, label: 'Martes' },
  { value: 3, label: 'Miércoles' },
  { value: 4, label: 'Jueves' },
  { value: 5, label: 'Viernes' },
]

function crearDiaDefault(diaSemana: DiaSemanaHabil): DiaHorarioAdminConfig {
  return {
    dia_semana: diaSemana,
    activo: true,
    hora_apertura: '08:00',
    hora_cierre: '18:00',
    ventanas: [],
  }
}

const cargando = ref(false)
const guardando = ref(false)
const error = ref<string | null>(null)
const mensajeExito = ref<string | null>(null)

const estadoActual = ref<EstadoTienda | null>(null)
const excepcionViernesActiva = ref(false)
const dias = ref<DiaHorarioAdminConfig[]>(DIAS_HABILES.map((d) => crearDiaDefault(d.value)))

function etiquetaDia(diaSemana: DiaSemanaHabil): string {
  return DIAS_HABILES.find((d) => d.value === diaSemana)?.label ?? `Día ${diaSemana}`
}

function normalizarDias(entrada: DiaHorarioAdminConfig[]): DiaHorarioAdminConfig[] {
  return DIAS_HABILES.map(({ value }) => {
    const found = entrada.find((d) => d.dia_semana === value)
    if (!found) {
      return crearDiaDefault(value)
    }
    return {
      dia_semana: value,
      activo: found.activo,
      hora_apertura: found.activo ? (found.hora_apertura ?? '08:00') : (found.hora_apertura ?? null),
      hora_cierre: found.activo ? (found.hora_cierre ?? '18:00') : (found.hora_cierre ?? null),
      ventanas: found.ventanas.map((v) => ({
        id: v.id ?? null,
        nombre: v.nombre,
        hora_inicio: v.hora_inicio,
        hora_fin: v.hora_fin,
        corte_minutos_previo: v.corte_minutos_previo,
        cupo_maximo: v.cupo_maximo ?? null,
        activa: v.activa,
      })),
    }
  })
}

async function cargarHorarios(): Promise<void> {
  cargando.value = true
  error.value = null
  try {
    const agenda = await getHorariosAdmin()
    estadoActual.value = agenda.estado_actual
    excepcionViernesActiva.value = agenda.excepcion_viernes_activa
    dias.value = normalizarDias(agenda.dias)
  } catch (err) {
    error.value = extractErrorMessage(err, 'No fue posible cargar los horarios semanales.')
  } finally {
    cargando.value = false
  }
}

function agregarVentana(dia: DiaHorarioAdminConfig): void {
  const nextIndex = dia.ventanas.length + 1
  const nueva: VentanaAdminConfig = {
    id: null,
    nombre: `Ventana ${nextIndex}`,
    hora_inicio: '09:00',
    hora_fin: '11:00',
    corte_minutos_previo: 15,
    cupo_maximo: null,
    activa: true,
  }
  dia.ventanas.push(nueva)
}

function eliminarVentana(dia: DiaHorarioAdminConfig, idx: number): void {
  dia.ventanas.splice(idx, 1)
}

const cupoError = ref<string | null>(null)

function actualizarCupo(ventana: VentanaAdminConfig, rawValue: string): void {
  const trimmed = rawValue.trim()
  if (!trimmed) {
    ventana.cupo_maximo = null
    cupoError.value = null
    return
  }
  if (!/^\d+$/.test(trimmed)) {
    cupoError.value = `El cupo máximo de "${ventana.nombre || 'ventana'}" debe ser un entero mayor o igual a 1.`
    ventana.cupo_maximo = Number.NaN
    return
  }
  const parsed = Number.parseInt(trimmed, 10)
  if (!Number.isInteger(parsed) || parsed < 1) {
    cupoError.value = `El cupo máximo de "${ventana.nombre || 'ventana'}" debe ser un entero mayor o igual a 1.`
    ventana.cupo_maximo = parsed
    return
  }
  cupoError.value = null
  ventana.cupo_maximo = parsed
}

async function guardarSemana(): Promise<void> {
  error.value = null
  mensajeExito.value = null

  if (cupoError.value) {
    error.value = cupoError.value
    return
  }

  for (const d of dias.value) {
    const label = etiquetaDia(d.dia_semana)
    for (const v of d.ventanas) {
      const vNombre = v.nombre.trim()
      if (!vNombre) {
        error.value = `Todas las ventanas de ${label} requieren un nombre.`
        return
      }
      const corteRaw = String(v.corte_minutos_previo ?? '').trim()
      if (!corteRaw || !/^\d+$/.test(corteRaw)) {
        error.value = `El corte previo de "${vNombre}" (${label}) debe ser un número entero mayor o igual a 0.`
        return
      }
      const corteNum = Number(corteRaw)
      if (!Number.isInteger(corteNum) || corteNum < 0) {
        error.value = `El corte previo de "${vNombre}" (${label}) debe ser un número entero mayor o igual a 0.`
        return
      }
      if (v.cupo_maximo !== null && v.cupo_maximo !== undefined) {
        const cupoNum = Number(v.cupo_maximo)
        if (!Number.isInteger(cupoNum) || cupoNum < 1) {
          error.value = `El cupo máximo de "${vNombre}" (${label}) debe estar vacío o ser un entero mayor o igual a 1.`
          return
        }
      }
    }
  }

  guardando.value = true
  try {
    const payloadDias: DiaHorarioAdminConfig[] = dias.value.map((d) => ({
      dia_semana: d.dia_semana,
      activo: d.activo,
      hora_apertura: d.hora_apertura || null,
      hora_cierre: d.hora_cierre || null,
      ventanas: d.ventanas.map((v) => ({
        ...(v.id ? { id: v.id } : { id: null }),
        nombre: v.nombre.trim(),
        hora_inicio: v.hora_inicio,
        hora_fin: v.hora_fin,
        corte_minutos_previo: Number(v.corte_minutos_previo),
        cupo_maximo:
          v.cupo_maximo === null || v.cupo_maximo === undefined
            ? null
            : Number(v.cupo_maximo),
        activa: v.activa,
      })),
    }))
    const resp = await actualizarHorariosSemana({
      excepcion_viernes_activa: excepcionViernesActiva.value,
      dias: payloadDias,
    })
    await cargarHorarios()
    mensajeExito.value = resp.message || 'Horarios actualizados correctamente.'
  } catch (err) {
    error.value = extractErrorMessage(err, 'No fue posible guardar la configuración de horarios.')
  } finally {
    guardando.value = false
  }
}

onMounted(() => {
  void cargarHorarios()
})
</script>

<template>
  <div class="space-y-6">
    <header class="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
      <div class="min-w-0 space-y-1">
        <p class="font-mono text-[11px] font-bold uppercase tracking-[0.14em] text-cyan-bone">
          America/Mexico_City · E1
        </p>
        <h1 class="font-display text-[28px] font-black uppercase leading-none tracking-[0.04em] text-ink-bone lg:text-[40px]">
          Horarios y ventanas
        </h1>
        <p class="font-body text-sm text-muted-bone">
          Configuración semanal de lunes a viernes y ventanas de entrega.
        </p>
      </div>
      <div class="flex flex-wrap items-center gap-2">
        <StatusTag v-if="estadoActual" variant="cyan" on-bone>{{ estadoActual }}</StatusTag>
        <BaseButton variant="outline-bone" compact on-bone :loading="cargando" @click="cargarHorarios">
          <RefreshCw class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
          <span>Recargar</span>
        </BaseButton>
      </div>
    </header>

    <!-- Nota explícita RN-04 -->
    <div class="flex items-start gap-3 border-[1.5px] border-amber-bone bg-bone-note px-4 py-3 text-amber-bone">
      <CalendarOff class="mt-0.5 h-5 w-5 shrink-0" :stroke-width="2" aria-hidden="true" />
      <p class="font-body text-sm font-semibold">
        Regla RN-04: Sábado y domingo están estrictamente bloqueados. La tienda y las ventanas de
        entrega operan exclusivamente de lunes a viernes (días hábiles 1–5).
      </p>
    </div>

    <div
      v-if="error"
      role="alert"
      class="flex flex-wrap items-center justify-between gap-3 border-[1.5px] border-alert-bone bg-bone-note px-4 py-3 text-alert-bone"
    >
      <p class="font-body text-sm font-semibold">{{ error }}</p>
      <BaseButton variant="danger-outline" compact on-bone @click="cargarHorarios">
        Reintentar
      </BaseButton>
    </div>

    <div
      v-if="mensajeExito"
      role="status"
      class="border-[1.5px] border-ok-bone bg-bone-note px-4 py-3 font-body text-sm font-semibold text-ok-bone"
    >
      {{ mensajeExito }}
    </div>

    <ArmorPlate class="flex flex-wrap items-center justify-between gap-3">
      <label for="hor-excepcion-viernes" class="flex cursor-pointer items-center gap-3">
        <input
          id="hor-excepcion-viernes"
          v-model="excepcionViernesActiva"
          type="checkbox"
          class="h-5 w-5 accent-amber-core"
        />
        <span class="font-body text-sm font-semibold text-bone-canvas">
          Excepción de viernes activa (permitir pedidos anticipados de viernes)
        </span>
      </label>
      <BaseButton
        variant="primary"
        data-testid="hor-save"
        :loading="guardando"
        :disabled="cargando"
        @click="guardarSemana"
      >
        <Save class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
        <span>Guardar semana L–V</span>
      </BaseButton>
    </ArmorPlate>

    <div v-if="cargando" class="space-y-4">
      <ArmorPlate v-for="n in 3" :key="n" class="animate-pulse space-y-3">
        <div class="h-6 w-32 bg-naval-hull-elevated" />
        <div class="h-12 w-full bg-naval-hull-elevated" />
      </ArmorPlate>
    </div>

    <div v-else class="space-y-4">
      <ArmorPlate
        v-for="dia in dias"
        :key="dia.dia_semana"
        :data-testid="`hor-dia-${dia.dia_semana}`"
        class="space-y-4"
      >
        <div class="flex flex-wrap items-center justify-between gap-3 border-b border-cyan-signal/20 pb-3">
          <div class="flex flex-wrap items-center gap-3">
            <h2 class="font-display text-2xl font-extrabold uppercase tracking-[0.04em] text-bone-canvas">
              {{ etiquetaDia(dia.dia_semana) }}
            </h2>
            <StatusTag :variant="dia.activo ? 'ok' : 'danger'">
              {{ dia.activo ? 'Activo' : 'Inactivo' }}
            </StatusTag>
          </div>

          <label :for="`hor-activo-${dia.dia_semana}`" class="flex cursor-pointer items-center gap-2 text-xs font-mono uppercase text-mist-dark">
            <input
              :id="`hor-activo-${dia.dia_semana}`"
              v-model="dia.activo"
              type="checkbox"
              class="h-4 w-4 accent-amber-core"
            />
            <span>Día hábil</span>
          </label>
        </div>

        <div class="grid gap-3 sm:grid-cols-2 lg:max-w-md">
          <div class="space-y-1">
            <label
              :for="`hor-apertura-${dia.dia_semana}`"
              class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
            >
              Apertura
            </label>
            <input
              :id="`hor-apertura-${dia.dia_semana}`"
              v-model="dia.hora_apertura"
              type="time"
              class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
            />
          </div>
          <div class="space-y-1">
            <label
              :for="`hor-cierre-${dia.dia_semana}`"
              class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
            >
              Cierre
            </label>
            <input
              :id="`hor-cierre-${dia.dia_semana}`"
              v-model="dia.hora_cierre"
              type="time"
              class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
            />
          </div>
        </div>

        <div class="space-y-3 pt-1">
          <div class="flex flex-wrap items-center justify-between gap-2">
            <h3 class="font-mono text-[11px] font-bold uppercase tracking-[0.14em] text-holo-cyan">
              Ventanas de entrega ({{ dia.ventanas.length }})
            </h3>
            <BaseButton variant="outline" compact @click="agregarVentana(dia)">
              <Plus class="h-3.5 w-3.5" :stroke-width="2" aria-hidden="true" />
              <span>Agregar ventana</span>
            </BaseButton>
          </div>

          <p v-if="dia.ventanas.length === 0" class="font-body text-xs text-mist-dark">
            Sin ventanas configuradas para este día.
          </p>

          <div
            v-for="(ventana, idx) in dia.ventanas"
            :key="`${dia.dia_semana}-${idx}`"
            class="grid gap-3 border border-cyan-signal/20 bg-void-console p-3 sm:grid-cols-2 lg:grid-cols-6"
          >
            <div class="space-y-1 sm:col-span-2 lg:col-span-1">
              <label
                :for="`hor-v-nombre-${dia.dia_semana}-${idx}`"
                class="block font-mono text-[10px] font-bold uppercase text-mist-dark"
              >
                Nombre
              </label>
              <input
                :id="`hor-v-nombre-${dia.dia_semana}-${idx}`"
                v-model="ventana.nombre"
                type="text"
                maxlength="60"
                class="h-11 w-full border border-mist-dark/35 bg-armor-plate px-2.5 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>

            <div class="space-y-1">
              <label
                :for="`hor-v-inicio-${dia.dia_semana}-${idx}`"
                class="block font-mono text-[10px] font-bold uppercase text-mist-dark"
              >
                Inicio
              </label>
              <input
                :id="`hor-v-inicio-${dia.dia_semana}-${idx}`"
                v-model="ventana.hora_inicio"
                type="time"
                class="h-11 w-full border border-mist-dark/35 bg-armor-plate px-2.5 font-mono text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>

            <div class="space-y-1">
              <label
                :for="`hor-v-fin-${dia.dia_semana}-${idx}`"
                class="block font-mono text-[10px] font-bold uppercase text-mist-dark"
              >
                Fin
              </label>
              <input
                :id="`hor-v-fin-${dia.dia_semana}-${idx}`"
                v-model="ventana.hora_fin"
                type="time"
                class="h-11 w-full border border-mist-dark/35 bg-armor-plate px-2.5 font-mono text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>

            <div class="space-y-1">
              <label
                :for="`hor-v-corte-${dia.dia_semana}-${idx}`"
                class="block font-mono text-[10px] font-bold uppercase text-mist-dark"
              >
                Corte previo (min)
              </label>
              <input
                :id="`hor-v-corte-${dia.dia_semana}-${idx}`"
                v-model.number="ventana.corte_minutos_previo"
                :data-testid="`hor-ventana-corte-${dia.dia_semana}-${idx}`"
                type="number"
                min="0"
                class="h-11 w-full border border-mist-dark/35 bg-armor-plate px-2.5 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>

            <div class="space-y-1">
              <label
                :for="`hor-v-cupo-${dia.dia_semana}-${idx}`"
                class="block font-mono text-[10px] font-bold uppercase text-mist-dark"
              >
                Cupo máx. (opcional)
              </label>
              <input
                :id="`hor-v-cupo-${dia.dia_semana}-${idx}`"
                :value="ventana.cupo_maximo ?? ''"
                type="number"
                min="1"
                placeholder="Sin límite"
                class="h-11 w-full border border-mist-dark/35 bg-armor-plate px-2.5 font-mono text-sm tabular-nums text-bone-canvas placeholder:text-mist-dark focus:border-holo-cyan focus:outline-none"
                @input="actualizarCupo(ventana, ($event.target as HTMLInputElement).value)"
              />
            </div>

            <div class="flex items-end justify-between gap-2">
              <label
                :for="`hor-v-activa-${dia.dia_semana}-${idx}`"
                class="flex h-11 cursor-pointer items-center gap-2 font-mono text-[11px] uppercase text-bone-canvas"
              >
                <input
                  :id="`hor-v-activa-${dia.dia_semana}-${idx}`"
                  v-model="ventana.activa"
                  type="checkbox"
                  class="h-4 w-4 accent-amber-core"
                />
                <span>Activa</span>
              </label>
              <button
                type="button"
                class="inline-flex h-11 w-11 shrink-0 items-center justify-center border border-alert-dark/50 text-alert-dark hover:border-alert-dark focus-visible:outline-2 focus-visible:outline-holo-cyan"
                :aria-label="`Eliminar ventana ${ventana.nombre}`"
                @click="eliminarVentana(dia, idx)"
              >
                <Trash2 class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
              </button>
            </div>
          </div>
        </div>
      </ArmorPlate>
    </div>
  </div>
</template>
