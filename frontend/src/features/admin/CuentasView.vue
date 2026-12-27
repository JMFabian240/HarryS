<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { KeyRound, RefreshCw, ShieldAlert, Trash2, UserCog } from 'lucide-vue-next'
import ArmorPlate from '@/shared/components/ArmorPlate.vue'
import BaseButton from '@/shared/components/BaseButton.vue'
import SearchInput from '@/shared/components/SearchInput.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import { formatFechaHoraMx } from '@/shared/utils/datetime'
import {
  corregirCorreoCuentaPendienteAdmin,
  depurarCuentaPendienteAdmin,
  listarCuentasAdmin,
  listarSolicitudesArco,
  reiniciarTotpClienteAdmin,
  resolverSolicitudArco,
  restablecerPasswordManualAdmin,
  type CuentaAdminItem,
  type DecisionArco,
  type EstadoSolicitudArco,
  type SolicitudArcoItem,
} from './api'
import { extractErrorMessage, safeFormatDateTime } from './helpers'
import { useModalFocus } from './useModalFocus'

type CuentasTab = 'cuentas' | 'arco'

const tabActiva = ref<CuentasTab>('cuentas')
const cargandoCuentas = ref(false)
const cargandoArco = ref(false)
const error = ref<string | null>(null)
const mensajeExito = ref<string | null>(null)

// Cuentas
const busqueda = ref('')
const soloPendientes = ref(false)
const cuentas = ref<CuentaAdminItem[]>([])
const cuentasTotal = ref(0)
const cuentasPage = ref(1)
const PAGE_SIZE = 20

function totalPages(totalCount: number, size: number): number {
  return Math.max(1, Math.ceil(totalCount / size))
}

// Corregir correo pendiente
const cuentaFixEmail = ref<CuentaAdminItem | null>(null)
const nuevoEmail = ref('')
const guardandoEmail = ref(false)
const emailModalError = ref<string | null>(null)

// Eliminar cuenta pendiente
const cuentaEliminar = ref<CuentaAdminItem | null>(null)
const eliminandoCuenta = ref(false)
const eliminarModalError = ref<string | null>(null)

// Recuperación manual PS-46 (solo CLIENTE)
const recModal = ref<{ tipo: 'PASSWORD' | 'TOTP'; cuenta: CuentaAdminItem } | null>(null)
const recPresencial = ref(false)
const recMotivo = ref('')
const recTotpAdmin = ref('')
const enviandoRec = ref(false)
const recModalError = ref<string | null>(null)
const passwordTemporalResultado = ref<string | null>(null)

// ARCO
const arcoFiltroEstado = ref<EstadoSolicitudArco | ''>('')
const solicitudesArco = ref<SolicitudArcoItem[]>([])
const arcoTotal = ref(0)
const arcoPage = ref(1)
const arcoSeleccionada = ref<SolicitudArcoItem | null>(null)
const arcoDecision = ref<DecisionArco>('APROBAR')
const arcoMotivo = ref('')
const resolviendoArco = ref(false)
const arcoModalError = ref<string | null>(null)

const puedeEnviarRec = computed(() => {
  return (
    recPresencial.value === true &&
    recMotivo.value.trim().length >= 5 &&
    /^\d{6}$/.test(recTotpAdmin.value.trim()) &&
    !enviandoRec.value
  )
})

function limpiarMensajes(): void {
  error.value = null
  mensajeExito.value = null
}

async function cargarCuentas(targetPage?: number): Promise<void> {
  if (typeof targetPage === 'number') {
    cuentasPage.value = Math.max(1, targetPage)
  }
  cargandoCuentas.value = true
  error.value = null
  try {
    const resp = await listarCuentasAdmin({
      page: cuentasPage.value,
      page_size: PAGE_SIZE,
      solo_pendientes: soloPendientes.value ? true : undefined,
      q: busqueda.value.trim() || undefined,
    })
    cuentas.value = resp.items
    cuentasTotal.value = resp.total
    cuentasPage.value = resp.page
  } catch (err) {
    error.value = extractErrorMessage(err, 'No fue posible cargar las cuentas.')
  } finally {
    cargandoCuentas.value = false
  }
}

async function cargarArco(targetPage?: number): Promise<void> {
  if (typeof targetPage === 'number') {
    arcoPage.value = Math.max(1, targetPage)
  }
  cargandoArco.value = true
  error.value = null
  try {
    const resp = await listarSolicitudesArco({
      page: arcoPage.value,
      page_size: PAGE_SIZE,
      estado: arcoFiltroEstado.value,
    })
    solicitudesArco.value = resp.items
    arcoTotal.value = resp.total
    arcoPage.value = resp.page
  } catch (err) {
    error.value = extractErrorMessage(err, 'No fue posible cargar las solicitudes ARCO.')
  } finally {
    cargandoArco.value = false
  }
}

function cambiarTab(tab: CuentasTab): void {
  tabActiva.value = tab
  if (tab === 'arco' && solicitudesArco.value.length === 0) {
    void cargarArco()
  }
}

// --- Pending actions ---
function abrirCorregirCorreo(cuenta: CuentaAdminItem): void {
  limpiarMensajes()
  emailModalError.value = null
  cuentaFixEmail.value = cuenta
  nuevoEmail.value = cuenta.email
}

function cerrarCorregirCorreo(): void {
  emailModalError.value = null
  cuentaFixEmail.value = null
}

async function confirmarCorregirCorreo(): Promise<void> {
  if (!cuentaFixEmail.value) {
    return
  }
  limpiarMensajes()
  emailModalError.value = null
  guardandoEmail.value = true
  try {
    const resp = await corregirCorreoCuentaPendienteAdmin(
      cuentaFixEmail.value.cuenta_id,
      nuevoEmail.value.trim(),
    )
    mensajeExito.value = resp.message || 'Correo corregido y código OTP reencolado.'
    cuentaFixEmail.value = null
    nuevoEmail.value = ''
    await cargarCuentas()
  } catch (err) {
    emailModalError.value = extractErrorMessage(err, 'No fue posible corregir el correo.')
  } finally {
    guardandoEmail.value = false
  }
}

function abrirEliminarPendiente(cuenta: CuentaAdminItem): void {
  limpiarMensajes()
  eliminarModalError.value = null
  cuentaEliminar.value = cuenta
}

function cerrarEliminarPendiente(): void {
  eliminarModalError.value = null
  cuentaEliminar.value = null
}

async function confirmarEliminarPendiente(): Promise<void> {
  if (!cuentaEliminar.value) {
    return
  }
  limpiarMensajes()
  eliminarModalError.value = null
  eliminandoCuenta.value = true
  try {
    await depurarCuentaPendienteAdmin(cuentaEliminar.value.cuenta_id)
    mensajeExito.value = `Cuenta pendiente @${cuentaEliminar.value.username} eliminada.`
    cuentaEliminar.value = null
    await cargarCuentas()
  } catch (err) {
    eliminarModalError.value = extractErrorMessage(err, 'No fue posible eliminar la cuenta pendiente.')
  } finally {
    eliminandoCuenta.value = false
  }
}

// --- PS-46 Manual Recovery ---
function limpiarCamposRecuperacion(): void {
  recPresencial.value = false
  recMotivo.value = ''
  recTotpAdmin.value = ''
}

function abrirRecuperacion(tipo: 'PASSWORD' | 'TOTP', cuenta: CuentaAdminItem): void {
  limpiarMensajes()
  limpiarCamposRecuperacion()
  recModalError.value = null
  passwordTemporalResultado.value = null
  recModal.value = { tipo, cuenta }
}

function cerrarRecuperacion(): void {
  limpiarCamposRecuperacion()
  recModalError.value = null
  passwordTemporalResultado.value = null
  recModal.value = null
}

async function enviarRecuperacion(): Promise<void> {
  if (!recModal.value || !puedeEnviarRec.value) {
    return
  }
  limpiarMensajes()
  recModalError.value = null
  enviandoRec.value = true
  const payload = {
    identidad_verificada_presencial: true as const,
    motivo: recMotivo.value.trim(),
    codigo_totp_admin: recTotpAdmin.value.trim(),
  }
  // Clear TOTP immediately after constructing request payload
  recTotpAdmin.value = ''
  try {
    if (recModal.value.tipo === 'PASSWORD') {
      const resp = await restablecerPasswordManualAdmin(recModal.value.cuenta.cuenta_id, payload)
      passwordTemporalResultado.value = resp.password_temporal
      mensajeExito.value = 'Contraseña temporal generada y sesiones revocadas.'
    } else {
      const targetUsername = recModal.value.cuenta.username
      await reiniciarTotpClienteAdmin(recModal.value.cuenta.cuenta_id, payload)
      mensajeExito.value = `TOTP reiniciado para @${targetUsername}.`
      cerrarRecuperacion()
      await cargarCuentas()
    }
  } catch (err) {
    recModalError.value = extractErrorMessage(err, 'No fue posible completar la recuperación manual.')
  } finally {
    recTotpAdmin.value = ''
    enviandoRec.value = false
  }
}

// --- ARCO ---
function abrirResolverArco(solicitud: SolicitudArcoItem): void {
  limpiarMensajes()
  arcoModalError.value = null
  arcoSeleccionada.value = solicitud
  arcoDecision.value = 'APROBAR'
  arcoMotivo.value = ''
}

function cerrarResolverArco(): void {
  arcoModalError.value = null
  arcoSeleccionada.value = null
}

async function confirmarResolverArco(): Promise<void> {
  if (!arcoSeleccionada.value) {
    return
  }
  if (arcoMotivo.value.trim().length < 3) {
    arcoModalError.value = 'El motivo debe tener al menos 3 caracteres.'
    return
  }
  limpiarMensajes()
  arcoModalError.value = null
  resolviendoArco.value = true
  try {
    const resp = await resolverSolicitudArco(arcoSeleccionada.value.id, {
      decision: arcoDecision.value,
      motivo: arcoMotivo.value.trim(),
    })
    mensajeExito.value = `Solicitud ARCO #${resp.id} marcada como ${resp.estado}.`
    arcoSeleccionada.value = null
    arcoMotivo.value = ''
    await cargarArco()
  } catch (err) {
    arcoModalError.value = extractErrorMessage(err, 'No fue posible resolver la solicitud ARCO.')
  } finally {
    resolviendoArco.value = false
  }
}

const fixEmailModalRef = ref<HTMLElement | null>(null)
const eliminarModalRef = ref<HTMLElement | null>(null)
const recModalRef = ref<HTMLElement | null>(null)
const arcoModalRef = ref<HTMLElement | null>(null)

useModalFocus(computed(() => cuentaFixEmail.value !== null), fixEmailModalRef, cerrarCorregirCorreo)
useModalFocus(computed(() => cuentaEliminar.value !== null), eliminarModalRef, cerrarEliminarPendiente)
useModalFocus(computed(() => recModal.value !== null), recModalRef, cerrarRecuperacion)
useModalFocus(computed(() => arcoSeleccionada.value !== null), arcoModalRef, cerrarResolverArco)

onMounted(() => {
  void cargarCuentas()
})
</script>

<template>
  <div class="space-y-6">
    <header class="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
      <div class="min-w-0 space-y-1">
        <p class="font-mono text-[11px] font-bold uppercase tracking-[0.14em] text-cyan-bone">
          Cuentas, PS-46 y ARCO · E1
        </p>
        <h1 class="font-display text-[28px] font-black uppercase leading-none tracking-[0.04em] text-ink-bone lg:text-[40px]">
          Cuentas y privacidad
        </h1>
        <p class="font-body text-sm text-muted-bone">
          Administración de cuentas pendientes, recuperación presencial verificada (PS-46) y solicitudes ARCO.
        </p>
      </div>
      <BaseButton
        variant="outline-bone"
        compact
        on-bone
        :loading="tabActiva === 'cuentas' ? cargandoCuentas : cargandoArco"
        @click="tabActiva === 'cuentas' ? cargarCuentas() : cargarArco()"
      >
        <RefreshCw class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
        <span>Actualizar</span>
      </BaseButton>
    </header>

    <nav
      role="tablist"
      class="flex gap-1 overflow-x-auto border-b-2 border-naval-hull pb-px"
      aria-label="Secciones de cuentas"
    >
      <button
        type="button"
        role="tab"
        :aria-selected="tabActiva === 'cuentas'"
        data-testid="cta-tab-cuentas"
        class="min-h-[44px] shrink-0 border-b-2 px-4 font-mono text-[11px] font-bold uppercase tracking-[0.12em]"
        :class="
          tabActiva === 'cuentas'
            ? 'border-cyan-bone bg-naval-hull text-holo-cyan'
            : 'border-transparent text-ink-bone hover:bg-bone-well'
        "
        @click="cambiarTab('cuentas')"
      >
        Cuentas ({{ cuentasTotal }})
      </button>
      <button
        type="button"
        role="tab"
        :aria-selected="tabActiva === 'arco'"
        data-testid="cta-tab-arco"
        class="min-h-[44px] shrink-0 border-b-2 px-4 font-mono text-[11px] font-bold uppercase tracking-[0.12em]"
        :class="
          tabActiva === 'arco'
            ? 'border-cyan-bone bg-naval-hull text-holo-cyan'
            : 'border-transparent text-ink-bone hover:bg-bone-well'
        "
        @click="cambiarTab('arco')"
      >
        Solicitudes ARCO ({{ arcoTotal }})
      </button>
    </nav>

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

    <!-- TAB CUENTAS -->
    <section v-show="tabActiva === 'cuentas'" class="space-y-4">
      <div class="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
        <div class="w-full sm:max-w-md">
          <SearchInput
            v-model="busqueda"
            label="Buscar cuentas"
            placeholder="Buscar por nombre, usuario o correo..."
            on-bone
            @clear="cargarCuentas(1)"
          />
        </div>
        <div class="flex flex-wrap items-center gap-3">
          <label class="flex cursor-pointer items-center gap-2 font-body text-sm font-semibold text-ink-bone">
            <input
              v-model="soloPendientes"
              type="checkbox"
              class="h-4 w-4 accent-naval-hull"
              @change="cargarCuentas(1)"
            />
            <span>Solo pendientes</span>
          </label>
          <BaseButton variant="outline-bone" compact on-bone @click="cargarCuentas(1)">
            Filtrar
          </BaseButton>
        </div>
      </div>

      <ArmorPlate v-if="cargandoCuentas" class="animate-pulse space-y-3">
        <div class="h-5 w-40 bg-naval-hull-elevated" />
        <div class="h-10 w-full bg-naval-hull-elevated" />
      </ArmorPlate>

      <ArmorPlate v-else-if="cuentas.length === 0" class="py-8 text-center">
        <p class="font-display text-xl font-extrabold uppercase text-bone-canvas">
          Sin cuentas encontradas
        </p>
        <p class="mt-1 font-body text-sm text-mist-dark">
          Ajusta el filtro de búsqueda para consultar otros registros.
        </p>
      </ArmorPlate>

      <ArmorPlate v-else class="overflow-x-auto">
        <table class="w-full min-w-[780px] border-collapse text-left font-body text-sm">
          <thead class="border-b border-cyan-signal/20 font-mono text-[11px] uppercase text-mist-dark">
            <tr>
              <th class="py-2 pr-3">Usuario</th>
              <th class="py-2 pr-3">Correo</th>
              <th class="py-2 pr-3">Estado</th>
              <th class="py-2 pr-3">TOTP</th>
              <th class="py-2 text-right">Acciones</th>
            </tr>
          </thead>
          <tbody class="divide-y divide-cyan-signal/15">
            <tr v-for="c in cuentas" :key="c.cuenta_id">
              <td class="py-2.5 pr-3">
                <p class="font-semibold text-bone-canvas">{{ c.nombre }}</p>
                <p class="font-mono text-xs text-mist-dark">@{{ c.username }} · {{ c.rol }}</p>
              </td>
              <td class="py-2.5 pr-3 font-mono text-xs text-bone-canvas">
                <p>{{ c.email }}</p>
                <p v-if="!c.correo_verificado && c.verificacion_expira_en" class="text-[10px] text-amber-core">
                  Expira: {{ safeFormatDateTime(c.verificacion_expira_en, formatFechaHoraMx) }}
                </p>
              </td>
              <td class="py-2.5 pr-3">
                <div class="flex flex-wrap gap-1.5">
                  <StatusTag :variant="c.correo_verificado ? 'ok' : 'amber'">
                    {{ c.correo_verificado ? 'Verificada' : 'Pendiente' }}
                  </StatusTag>
                  <StatusTag :variant="c.activo ? 'cyan' : 'danger'">
                    {{ c.activo ? 'Activa' : 'Inactiva' }}
                  </StatusTag>
                </div>
              </td>
              <td class="py-2.5 pr-3">
                <StatusTag :variant="c.totp_activo ? 'cyan' : 'neutral'">
                  {{ c.totp_activo ? 'Activo' : 'Inactivo' }}
                </StatusTag>
              </td>
              <td class="py-2.5 text-right">
                <div class="inline-flex flex-wrap justify-end gap-2">
                  <template v-if="!c.correo_verificado">
                    <button
                      type="button"
                      :data-testid="`cta-fix-email-${c.cuenta_id}`"
                      class="min-h-[34px] border border-amber-core/60 px-2.5 py-1 font-mono text-[11px] font-bold uppercase text-amber-core hover:border-amber-core"
                      @click="abrirCorregirCorreo(c)"
                    >
                      Corregir correo
                    </button>
                    <button
                      type="button"
                      :data-testid="`cta-del-pendiente-${c.cuenta_id}`"
                      class="inline-flex min-h-[34px] items-center gap-1 border border-alert-dark/60 px-2.5 py-1 font-mono text-[11px] font-bold uppercase text-alert-dark hover:border-alert-dark"
                      @click="abrirEliminarPendiente(c)"
                    >
                      <Trash2 class="h-3.5 w-3.5" :stroke-width="2" aria-hidden="true" />
                      <span>Eliminar</span>
                    </button>
                  </template>
                  <template v-if="c.rol === 'CLIENTE' && c.correo_verificado">
                    <button
                      type="button"
                      :data-testid="`cta-reset-pwd-${c.cuenta_id}`"
                      class="inline-flex min-h-[34px] items-center gap-1 border border-holo-cyan/50 px-2.5 py-1 font-mono text-[11px] font-bold uppercase text-holo-cyan hover:border-holo-cyan"
                      @click="abrirRecuperacion('PASSWORD', c)"
                    >
                      <KeyRound class="h-3.5 w-3.5" :stroke-width="2" aria-hidden="true" />
                      <span>Restablecer clave</span>
                    </button>
                    <button
                      type="button"
                      :data-testid="`cta-reset-totp-${c.cuenta_id}`"
                      class="inline-flex min-h-[34px] items-center gap-1 border border-mist-dark/40 px-2.5 py-1 font-mono text-[11px] font-bold uppercase text-bone-canvas hover:border-holo-cyan"
                      @click="abrirRecuperacion('TOTP', c)"
                    >
                      <UserCog class="h-3.5 w-3.5" :stroke-width="2" aria-hidden="true" />
                      <span>Reiniciar TOTP</span>
                    </button>
                  </template>
                </div>
              </td>
            </tr>
          </tbody>
        </table>
        <div class="mt-3 flex flex-wrap items-center justify-between gap-2 border-t border-cyan-signal/20 pt-3">
          <span class="font-mono text-[11px] uppercase text-mist-dark">
            Página {{ cuentasPage }} de {{ totalPages(cuentasTotal, PAGE_SIZE) }}
          </span>
          <div class="flex gap-2">
            <BaseButton
              variant="outline"
              compact
              :disabled="cargandoCuentas || cuentasPage <= 1"
              @click="cargarCuentas(cuentasPage - 1)"
            >
              Anterior
            </BaseButton>
            <BaseButton
              variant="outline"
              compact
              :disabled="cargandoCuentas || cuentasPage >= totalPages(cuentasTotal, PAGE_SIZE)"
              @click="cargarCuentas(cuentasPage + 1)"
            >
              Siguiente
            </BaseButton>
          </div>
        </div>
      </ArmorPlate>
    </section>

    <!-- TAB ARCO -->
    <section v-show="tabActiva === 'arco'" class="space-y-4">
      <div class="flex flex-wrap items-center gap-3">
        <label for="arco-estado-filter" class="font-mono text-[11px] font-bold uppercase text-ink-bone">
          Estado
        </label>
        <select
          id="arco-estado-filter"
          v-model="arcoFiltroEstado"
          class="h-11 border border-naval-hull bg-bone-note px-3 font-body text-sm text-ink-bone"
          @change="cargarArco(1)"
        >
          <option value="">Todas</option>
          <option value="PENDIENTE">PENDIENTE</option>
          <option value="APROBADA">APROBADA</option>
          <option value="RECHAZADA">RECHAZADA</option>
        </select>
      </div>

      <ArmorPlate v-if="cargandoArco" class="animate-pulse space-y-3">
        <div class="h-5 w-48 bg-naval-hull-elevated" />
        <div class="h-10 w-full bg-naval-hull-elevated" />
      </ArmorPlate>

      <ArmorPlate v-else-if="solicitudesArco.length === 0" class="py-8 text-center">
        <p class="font-display text-xl font-extrabold uppercase text-bone-canvas">
          Sin solicitudes ARCO
        </p>
      </ArmorPlate>

      <ArmorPlate v-else class="overflow-x-auto">
        <table class="w-full min-w-[680px] border-collapse text-left font-body text-sm">
          <thead class="border-b border-cyan-signal/20 font-mono text-[11px] uppercase text-mist-dark">
            <tr>
              <th class="py-2 pr-3">ID</th>
              <th class="py-2 pr-3">Cliente ID</th>
              <th class="py-2 pr-3">Tipo</th>
              <th class="py-2 pr-3">Estado</th>
              <th class="py-2 pr-3">Motivo</th>
              <th class="py-2 pr-3">Creado</th>
              <th class="py-2 text-right">Acción</th>
            </tr>
          </thead>
          <tbody class="divide-y divide-cyan-signal/15">
            <tr v-for="sol in solicitudesArco" :key="sol.id">
              <td class="py-2.5 pr-3 font-mono text-xs text-mist-dark">#{{ sol.id }}</td>
              <td class="py-2.5 pr-3 font-mono text-xs text-bone-canvas">{{ sol.cliente_id }}</td>
              <td class="py-2.5 pr-3">
                <StatusTag variant="cyan">{{ sol.tipo }}</StatusTag>
                <span v-if="sol.tiene_strikes_activos" class="ml-1 font-mono text-[10px] text-amber-core">
                  (Con strikes)
                </span>
              </td>
              <td class="py-2.5 pr-3">
                <StatusTag
                  :variant="
                    sol.estado === 'APROBADA'
                      ? 'ok'
                      : sol.estado === 'RECHAZADA'
                        ? 'danger'
                        : 'amber'
                  "
                >
                  {{ sol.estado }}
                </StatusTag>
              </td>
              <td class="py-2.5 pr-3 text-xs text-mist-dark">{{ sol.motivo ?? '—' }}</td>
              <td class="py-2.5 pr-3 font-mono text-xs text-mist-dark">
                {{ safeFormatDateTime(sol.creado_en, formatFechaHoraMx) }}
              </td>
              <td class="py-2.5 text-right">
                <button
                  v-if="sol.estado === 'PENDIENTE'"
                  type="button"
                  :data-testid="`arco-open-${sol.id}`"
                  class="min-h-[34px] border border-amber-core/60 px-2.5 py-1 font-mono text-[11px] font-bold uppercase text-amber-core hover:border-amber-core"
                  @click="abrirResolverArco(sol)"
                >
                  Resolver
                </button>
              </td>
            </tr>
          </tbody>
        </table>
        <div class="mt-3 flex flex-wrap items-center justify-between gap-2 border-t border-cyan-signal/20 pt-3">
          <span class="font-mono text-[11px] uppercase text-mist-dark">
            Página {{ arcoPage }} de {{ totalPages(arcoTotal, PAGE_SIZE) }}
          </span>
          <div class="flex gap-2">
            <BaseButton
              variant="outline"
              compact
              :disabled="cargandoArco || arcoPage <= 1"
              @click="cargarArco(arcoPage - 1)"
            >
              Anterior
            </BaseButton>
            <BaseButton
              variant="outline"
              compact
              :disabled="cargandoArco || arcoPage >= totalPages(arcoTotal, PAGE_SIZE)"
              @click="cargarArco(arcoPage + 1)"
            >
              Siguiente
            </BaseButton>
          </div>
        </div>
      </ArmorPlate>
    </section>

    <!-- Modal corregir correo pendiente -->
    <div
      v-if="cuentaFixEmail"
      ref="fixEmailModalRef"
      role="dialog"
      aria-modal="true"
      aria-labelledby="cta-fix-email-title"
      tabindex="-1"
      class="fixed inset-0 z-50 flex items-center justify-center bg-void-console/80 p-4"
      @keydown.escape.stop="cerrarCorregirCorreo"
    >
      <ArmorPlate hud class="w-full max-w-md space-y-4">
        <h2 id="cta-fix-email-title" class="font-display text-2xl font-extrabold uppercase text-bone-canvas">
          Corregir correo · @{{ cuentaFixEmail.username }}
        </h2>
        <div
          v-if="emailModalError"
          role="alert"
          class="border border-alert-dark bg-void-console px-3 py-2 font-body text-xs font-semibold text-alert-dark"
        >
          {{ emailModalError }}
        </div>
        <div class="space-y-1">
          <label for="cta-new-email" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
            Nuevo correo electrónico
          </label>
          <input
            id="cta-new-email"
            v-model="nuevoEmail"
            data-testid="cta-new-email"
            type="email"
            maxlength="160"
            class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
          />
        </div>
        <div class="flex justify-end gap-2">
          <BaseButton variant="outline" compact @click="cerrarCorregirCorreo">Cancelar</BaseButton>
          <BaseButton
            variant="primary"
            compact
            data-testid="cta-fix-email-submit"
            :loading="guardandoEmail"
            @click="confirmarCorregirCorreo"
          >
            Guardar y reenviar OTP
          </BaseButton>
        </div>
      </ArmorPlate>
    </div>

    <!-- Modal eliminar cuenta pendiente -->
    <div
      v-if="cuentaEliminar"
      ref="eliminarModalRef"
      role="dialog"
      aria-modal="true"
      aria-labelledby="cta-del-title"
      tabindex="-1"
      class="fixed inset-0 z-50 flex items-center justify-center bg-void-console/80 p-4"
      @keydown.escape.stop="cerrarEliminarPendiente"
    >
      <ArmorPlate hud class="w-full max-w-md space-y-4">
        <h2 id="cta-del-title" class="font-display text-2xl font-extrabold uppercase text-bone-canvas">
          Eliminar cuenta pendiente
        </h2>
        <div
          v-if="eliminarModalError"
          role="alert"
          class="border border-alert-dark bg-void-console px-3 py-2 font-body text-xs font-semibold text-alert-dark"
        >
          {{ eliminarModalError }}
        </div>
        <p class="font-body text-sm text-mist-dark">
          Se eliminará la cuenta no verificada <strong class="text-bone-canvas">@{{ cuentaEliminar.username }}</strong>
          y se liberará su correo y usuario.
        </p>
        <div class="flex justify-end gap-2">
          <BaseButton variant="outline" compact @click="cerrarEliminarPendiente">Cancelar</BaseButton>
          <BaseButton
            variant="danger-outline"
            compact
            data-testid="cta-del-confirm"
            :loading="eliminandoCuenta"
            @click="confirmarEliminarPendiente"
          >
            Confirmar eliminación
          </BaseButton>
        </div>
      </ArmorPlate>
    </div>

    <!-- Modal recuperación manual PS-46 -->
    <div
      v-if="recModal"
      ref="recModalRef"
      role="dialog"
      aria-modal="true"
      aria-labelledby="cta-rec-title"
      tabindex="-1"
      class="fixed inset-0 z-50 flex items-center justify-center bg-void-console/80 p-4"
      @keydown.escape.stop="cerrarRecuperacion"
    >
      <ArmorPlate hud class="w-full max-w-lg space-y-4">
        <div class="flex items-start gap-3">
          <ShieldAlert class="mt-0.5 h-6 w-6 shrink-0 text-amber-core" :stroke-width="2" aria-hidden="true" />
          <div class="space-y-1">
            <h2 id="cta-rec-title" class="font-display text-2xl font-extrabold uppercase text-bone-canvas">
              {{
                recModal.tipo === 'PASSWORD'
                  ? 'Restablecer contraseña (PS-46)'
                  : 'Reiniciar TOTP del cliente (PS-46)'
              }}
            </h2>
            <p class="font-body text-xs text-mist-dark">
              Cuenta cliente: <span class="font-mono text-holo-cyan">@{{ recModal.cuenta.username }}</span>.
              Exige las 3 pruebas de seguridad. El código TOTP nunca se almacena ni audita.
            </p>
          </div>
        </div>
        <div
          v-if="recModalError"
          role="alert"
          class="border border-alert-dark bg-void-console px-3 py-2 font-body text-xs font-semibold text-alert-dark"
        >
          {{ recModalError }}
        </div>

        <div
          v-if="passwordTemporalResultado"
          role="status"
          class="space-y-2 border border-ok-dark bg-void-console p-4"
        >
          <p class="font-mono text-[11px] font-bold uppercase text-ok-dark">
            Contraseña temporal generada (mostrar una sola vez)
          </p>
          <p class="font-mono text-lg font-bold tracking-[0.08em] text-amber-core">
            {{ passwordTemporalResultado }}
          </p>
          <p class="font-body text-xs text-mist-dark">
            El cliente deberá cambiar esta contraseña en su próximo inicio de sesión.
          </p>
        </div>

        <form v-else class="space-y-3" @submit.prevent="enviarRecuperacion">
          <label class="flex cursor-pointer items-start gap-2.5 border border-cyan-signal/20 bg-void-console p-3">
            <input
              v-model="recPresencial"
              data-testid="cta-rec-presencial"
              type="checkbox"
              class="mt-0.5 h-5 w-5 accent-amber-core"
            />
            <span class="font-body text-sm text-bone-canvas">
              1. Confirmo que verifiqué presencialmente la identidad del estudiante.
            </span>
          </label>

          <div class="space-y-1">
            <label for="cta-rec-motivo" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
              2. Motivo obligatorio (mínimo 5 caracteres)
            </label>
            <textarea
              id="cta-rec-motivo"
              v-model="recMotivo"
              data-testid="cta-rec-motivo"
              rows="2"
              maxlength="500"
              class="w-full border border-mist-dark/35 bg-void-console px-3 py-2 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
            />
          </div>

          <div class="space-y-1">
            <label for="cta-rec-totp" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
              3. Código TOTP vigente del administrador (6 dígitos)
            </label>
            <input
              id="cta-rec-totp"
              v-model="recTotpAdmin"
              data-testid="cta-rec-totp"
              type="password"
              inputmode="numeric"
              autocomplete="one-time-code"
              maxlength="6"
              placeholder="000000"
              class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-base tracking-[0.2em] text-bone-canvas focus:border-holo-cyan focus:outline-none"
            />
          </div>

          <div class="flex justify-end gap-2 pt-2">
            <BaseButton variant="outline" data-testid="cta-rec-close" @click="cerrarRecuperacion">
              Cancelar
            </BaseButton>
            <BaseButton
              variant="primary"
              type="submit"
              data-testid="cta-rec-submit"
              :loading="enviandoRec"
              :disabled="!puedeEnviarRec"
            >
              Confirmar recuperación
            </BaseButton>
          </div>
        </form>

        <div v-if="passwordTemporalResultado" class="flex justify-end">
          <BaseButton variant="primary" data-testid="cta-rec-close" @click="cerrarRecuperacion">
            Cerrar
          </BaseButton>
        </div>
      </ArmorPlate>
    </div>

    <!-- Modal resolver ARCO -->
    <div
      v-if="arcoSeleccionada"
      ref="arcoModalRef"
      role="dialog"
      aria-modal="true"
      aria-labelledby="cta-arco-title"
      tabindex="-1"
      class="fixed inset-0 z-50 flex items-center justify-center bg-void-console/80 p-4"
      @keydown.escape.stop="cerrarResolverArco"
    >
      <ArmorPlate hud class="w-full max-w-md space-y-4">
        <h2 id="cta-arco-title" class="font-display text-2xl font-extrabold uppercase text-bone-canvas">
          Resolver solicitud ARCO #{{ arcoSeleccionada.id }}
        </h2>
        <div
          v-if="arcoModalError"
          role="alert"
          class="border border-alert-dark bg-void-console px-3 py-2 font-body text-xs font-semibold text-alert-dark"
        >
          {{ arcoModalError }}
        </div>
        <p class="font-body text-xs text-mist-dark">
          Tipo: <span class="font-mono text-holo-cyan">{{ arcoSeleccionada.tipo }}</span>
          <span v-if="arcoSeleccionada.tiene_strikes_activos" class="text-amber-core">
            · Advertencia: el cliente tiene strikes activos.
          </span>
        </p>
        <div class="space-y-1">
          <label for="arco-decision" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
            Decisión
          </label>
          <select
            id="arco-decision"
            v-model="arcoDecision"
            data-testid="arco-decision"
            class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-body text-sm text-bone-canvas"
          >
            <option value="APROBAR">APROBAR</option>
            <option value="RECHAZAR">RECHAZAR</option>
          </select>
        </div>
        <div class="space-y-1">
          <label for="arco-motivo" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
            Motivo obligatorio
          </label>
          <textarea
            id="arco-motivo"
            v-model="arcoMotivo"
            data-testid="arco-motivo"
            rows="2"
            maxlength="500"
            class="w-full border border-mist-dark/35 bg-void-console px-3 py-2 font-body text-sm text-bone-canvas"
          />
        </div>
        <div class="flex justify-end gap-2">
          <BaseButton variant="outline" compact @click="cerrarResolverArco">Cancelar</BaseButton>
          <BaseButton
            variant="primary"
            compact
            data-testid="arco-submit"
            :loading="resolviendoArco"
            @click="confirmarResolverArco"
          >
            Guardar resolución
          </BaseButton>
        </div>
      </ArmorPlate>
    </div>
  </div>
</template>
