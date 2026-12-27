<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { AlertTriangle, Check, Copy, Laptop, ShieldCheck, Trash2 } from 'lucide-vue-next'
import AppShell from '@/shared/components/AppShell.vue'
import ArmorPlate from '@/shared/components/ArmorPlate.vue'
import BaseButton from '@/shared/components/BaseButton.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import { ApiError, resetCsrfCache } from '@/shared/api/client'
import type { PerfilResponse } from '@/shared/api/types'
import { useAuthStore } from '@/shared/stores/auth'
import { formatFechaHoraMx } from '@/shared/utils/datetime'
import { formatMxnFromCentavos } from '@/shared/utils/money'
import {
  activarTotp,
  cambiarPassword,
  configurarTotp,
  confirmarCambioCorreo,
  desactivarTotp,
  getAvisoPrivacidad,
  listarDispositivos,
  revocarDispositivo,
  solicitarArco,
  solicitarCambioCorreo,
  type AvisoPrivacidadResponse,
  type DispositivoItem,
  type SolicitudArcoItem,
  type TipoSolicitudArco,
  type TotpConfigurarResponse,
} from './api'

const authStore = useAuthStore()

const perfil = ref<PerfilResponse | null>(null)
const cargandoPerfil = ref(false)
const errorPerfil = ref<string | null>(null)

// Change password state
const pwActual = ref('')
const pwNueva = ref('')
const enviandoPw = ref(false)
const errorPw = ref<string | null>(null)
const okPw = ref<string | null>(null)

// Change email state
const correoPwActual = ref('')
const correoNuevo = ref('')
const correoOtp = ref('')
const pasoConfirmarCorreo = ref(false)
const enviandoCorreo = ref(false)
const errorCorreo = ref<string | null>(null)
const okCorreo = ref<string | null>(null)

// TOTP state
const totpPwActual = ref('')
const totpSetup = ref<TotpConfigurarResponse | null>(null)
const totpCodigo = ref('')
const totpDesactivarPw = ref('')
const totpDesactivarCodigo = ref('')
const codigosRecuperacion = ref<string[]>([])
const codigosGuardados = ref(false)
const copiadoTag = ref<string | null>(null)
const enviandoTotp = ref(false)
const errorTotp = ref<string | null>(null)
const okTotp = ref<string | null>(null)

// Devices state
const dispositivos = ref<DispositivoItem[]>([])
const cargandoDispositivos = ref(false)
const revocandoId = ref<number | null>(null)
const errorDispositivos = ref<string | null>(null)

// Privacy & ARCO state
const aviso = ref<AvisoPrivacidadResponse | null>(null)
const arcoTipo = ref<TipoSolicitudArco>('ACCESO')
const arcoMotivo = ref('')
const arcoCreada = ref<SolicitudArcoItem | null>(null)
const enviandoArco = ref(false)
const errorArco = ref<string | null>(null)

const rolConocido = computed(() => perfil.value?.usuario.rol ?? authStore.usuario?.rol ?? null)
const esAdmin = computed(() => rolConocido.value === 'ADMIN')
const minPasswordLength = computed(() => (esAdmin.value ? 16 : 8))
const totpActivo = computed(
  () => perfil.value?.usuario.totp_activo ?? authStore.usuario?.totp_activo ?? false,
)
const otpauthUriValida = computed(() => {
  const uri = totpSetup.value?.otpauth_uri
  return typeof uri === 'string' && uri.startsWith('otpauth://') ? uri : null
})

function formatError(error: unknown, fallback: string): string {
  if (error instanceof ApiError && error.status === 429 && error.retryAfterSeconds !== null) {
    return `${error.message} Espera ${error.retryAfterSeconds} segundos.`
  }
  return error instanceof Error ? error.message : fallback
}

function formatFechaSegura(iso: string): string {
  try {
    return formatFechaHoraMx(iso)
  } catch {
    return 'Fecha no disponible'
  }
}

async function copiarTexto(texto: string, tag: string): Promise<void> {
  try {
    await navigator.clipboard.writeText(texto)
    copiadoTag.value = tag
    window.setTimeout(() => {
      if (copiadoTag.value === tag) copiadoTag.value = null
    }, 2000)
  } catch {
    errorTotp.value = 'No se pudo copiar automáticamente. Selecciona y copia el texto.'
  }
}

async function cargarDispositivos(): Promise<void> {
  if (authStore.requiereCambioPassword) return
  cargandoDispositivos.value = true
  errorDispositivos.value = null
  try {
    dispositivos.value = await listarDispositivos()
  } catch (error) {
    if (error instanceof ApiError && error.status === 403 && error.code === 'CAMBIO_PASSWORD_REQUERIDO') {
      dispositivos.value = []
      return
    }
    errorDispositivos.value =
      error instanceof Error ? error.message : 'No se pudieron cargar los dispositivos verificados.'
  } finally {
    cargandoDispositivos.value = false
  }
}

async function cargarAviso(): Promise<void> {
  try {
    aviso.value = await getAvisoPrivacidad()
  } catch (error) {
    errorArco.value =
      error instanceof Error ? error.message : 'No se pudo cargar el aviso de privacidad.'
  }
}

async function cargarDatosCuenta(): Promise<void> {
  cargandoPerfil.value = true
  errorPerfil.value = null
  try {
    const cargado = await authStore.cargarPerfil()
    perfil.value = cargado
    if (cargado) {
      await cargarDispositivos()
    }
  } catch (error) {
    errorPerfil.value =
      error instanceof Error ? error.message : 'No fue posible cargar el perfil.'
  } finally {
    cargandoPerfil.value = false
  }
}

async function handleCambiarPassword(): Promise<void> {
  if (enviandoPw.value) return
  errorPw.value = null
  okPw.value = null

  if (pwNueva.value.length < minPasswordLength.value) {
    errorPw.value =
      rolConocido.value === null
        ? 'La nueva contraseña debe tener al menos 8 caracteres (16 si tu cuenta es ADMIN).'
        : `La nueva contraseña debe tener al menos ${minPasswordLength.value} caracteres.`
    return
  }

  enviandoPw.value = true
  try {
    const res = await cambiarPassword({
      password_actual: pwActual.value,
      password_nueva: pwNueva.value,
    })
    pwActual.value = ''
    pwNueva.value = ''
    resetCsrfCache()
    okPw.value = res.message
    await cargarDatosCuenta()
  } catch (error) {
    errorPw.value = formatError(error, 'No fue posible cambiar la contraseña.')
  } finally {
    enviandoPw.value = false
  }
}

async function handleSolicitarCambioCorreo(): Promise<void> {
  if (enviandoCorreo.value) return
  errorCorreo.value = null
  okCorreo.value = null

  enviandoCorreo.value = true
  try {
    const res = await solicitarCambioCorreo({
      password_actual: correoPwActual.value,
      nuevo_email: correoNuevo.value.trim(),
    })
    correoPwActual.value = ''
    okCorreo.value = res.message
    pasoConfirmarCorreo.value = true
  } catch (error) {
    errorCorreo.value = formatError(error, 'No fue posible solicitar el cambio de correo.')
  } finally {
    enviandoCorreo.value = false
  }
}

async function handleConfirmarCorreo(): Promise<void> {
  if (enviandoCorreo.value) return
  errorCorreo.value = null
  okCorreo.value = null

  enviandoCorreo.value = true
  try {
    const res = await confirmarCambioCorreo({
      codigo: correoOtp.value.trim(),
    })
    correoOtp.value = ''
    correoNuevo.value = ''
    pasoConfirmarCorreo.value = false
    okCorreo.value = res.message
    await cargarDatosCuenta()
  } catch (error) {
    errorCorreo.value = formatError(error, 'No fue posible confirmar el nuevo correo.')
  } finally {
    enviandoCorreo.value = false
  }
}

async function handleConfigurarTotp(): Promise<void> {
  if (enviandoTotp.value) return
  errorTotp.value = null
  okTotp.value = null

  enviandoTotp.value = true
  try {
    totpSetup.value = await configurarTotp({
      password_actual: totpPwActual.value,
    })
  } catch (error) {
    errorTotp.value = formatError(error, 'No fue posible iniciar la configuración TOTP.')
  } finally {
    enviandoTotp.value = false
  }
}

async function handleActivarTotp(): Promise<void> {
  if (enviandoTotp.value) return
  errorTotp.value = null
  okTotp.value = null

  enviandoTotp.value = true
  try {
    const res = await activarTotp({
      password_actual: totpPwActual.value,
      codigo_totp: totpCodigo.value.trim(),
    })
    totpPwActual.value = ''
    totpCodigo.value = ''
    totpSetup.value = null
    codigosRecuperacion.value = res.codigos_recuperacion
    codigosGuardados.value = false
    okTotp.value = 'TOTP activado. Guarda tus 10 códigos de recuperación.'
    await cargarDatosCuenta()
  } catch (error) {
    errorTotp.value = formatError(error, 'No fue posible activar TOTP.')
  } finally {
    enviandoTotp.value = false
  }
}

async function handleDesactivarTotp(): Promise<void> {
  if (esAdmin.value || enviandoTotp.value) return
  errorTotp.value = null
  okTotp.value = null

  enviandoTotp.value = true
  try {
    const res = await desactivarTotp({
      password_actual: totpDesactivarPw.value,
      codigo_totp: totpDesactivarCodigo.value.trim(),
    })
    totpDesactivarPw.value = ''
    totpDesactivarCodigo.value = ''
    okTotp.value = res.message
    await cargarDatosCuenta()
  } catch (error) {
    errorTotp.value = formatError(error, 'No fue posible desactivar TOTP.')
  } finally {
    enviandoTotp.value = false
  }
}

async function handleRevocarDispositivo(id: number): Promise<void> {
  if (revocandoId.value !== null) return
  errorDispositivos.value = null
  revocandoId.value = id
  try {
    await revocarDispositivo(id)
    dispositivos.value = dispositivos.value.filter((d) => d.id !== id)
  } catch (error) {
    errorDispositivos.value =
      error instanceof Error ? error.message : 'No fue posible revocar el dispositivo.'
  } finally {
    revocandoId.value = null
  }
}

async function handleSolicitarArco(): Promise<void> {
  if (enviandoArco.value) return
  errorArco.value = null
  arcoCreada.value = null

  const motivoTrim = arcoMotivo.value.trim()
  enviandoArco.value = true
  try {
    arcoCreada.value = await solicitarArco({
      tipo: arcoTipo.value,
      ...(motivoTrim ? { motivo: motivoTrim } : {}),
    })
    arcoMotivo.value = ''
  } catch (error) {
    errorArco.value = formatError(error, 'No fue posible registrar la solicitud ARCO.')
  } finally {
    enviandoArco.value = false
  }
}

onMounted(() => {
  const omitirCargaPerfil = authStore.inicializado && authStore.requiereCambioPassword
  if (omitirCargaPerfil) {
    void cargarAviso()
    return
  }
  void Promise.all([cargarDatosCuenta(), cargarAviso()])
})
</script>

<template>
  <AppShell surface="tienda">
    <div class="space-y-6">
      <header class="space-y-1">
        <p class="font-mono text-[11px] font-bold uppercase tracking-[0.14em] text-cyan-bone">
          Perfil y seguridad
        </p>
        <h1
          class="font-display text-[28px] font-black uppercase leading-none tracking-[0.04em] text-ink-bone lg:text-[40px]"
        >
          Mi cuenta
        </h1>
      </header>

      <!-- Mandatory password change banner (PS-14) -->
      <div
        v-if="authStore.requiereCambioPassword"
        role="alert"
        class="hazard p-[3px]"
      >
        <div class="flex items-start gap-3 bg-void-console px-4 py-3 text-bone-canvas">
          <AlertTriangle class="mt-0.5 h-5 w-5 shrink-0 text-amber-core" :stroke-width="2" aria-hidden="true" />
          <div class="space-y-0.5">
            <p class="font-mono text-xs font-bold uppercase tracking-[0.12em] text-amber-core">
              Cambio de contraseña obligatorio (PS-14)
            </p>
            <p class="font-body text-sm text-mist-dark">
              Debes cambiar tu contraseña antes de consultar el resto de tu cuenta u operar la plataforma.
              <template v-if="rolConocido === null">
                Mínimo 16 caracteres para cuentas ADMIN y 8 caracteres para cuentas CLIENTE.
              </template>
              <template v-else>
                Mínimo {{ minPasswordLength }} caracteres para tu rol.
              </template>
            </p>
          </div>
        </div>
      </div>

      <div
        v-if="errorPerfil"
        role="alert"
        class="flex flex-wrap items-center justify-between gap-3 border-[1.5px] border-alert-bone bg-bone-note px-4 py-3 text-alert-bone"
      >
        <p class="font-body text-sm font-semibold">{{ errorPerfil }}</p>
        <BaseButton variant="danger-outline" compact on-bone @click="cargarDatosCuenta">
          Reintentar
        </BaseButton>
      </div>

      <!-- Profile summary -->
      <ArmorPlate hud class="space-y-5">
        <div class="flex flex-wrap items-center justify-between gap-2">
          <div class="min-w-0">
            <h2 class="truncate font-display text-2xl font-extrabold uppercase tracking-[0.04em]">
              {{ perfil?.usuario.username ?? authStore.usuario?.username ?? 'Sesión activa' }}
            </h2>
            <p v-if="perfil?.usuario.nombre" class="font-body text-sm text-mist-dark">
              {{ perfil.usuario.nombre }}
            </p>
          </div>
          <div class="flex flex-wrap items-center gap-2">
            <StatusTag v-if="rolConocido" :variant="esAdmin ? 'amber' : 'cyan'">
              {{ rolConocido }}
            </StatusTag>
            <StatusTag v-else-if="authStore.requiereCambioPassword" variant="amber">
              Cambio obligatorio
            </StatusTag>
            <StatusTag :variant="totpActivo ? 'ok' : 'neutral'">
              {{ totpActivo ? 'TOTP activo' : 'TOTP inactivo' }}
            </StatusTag>
          </div>
        </div>

        <p v-if="cargandoPerfil" class="font-mono text-xs text-mist-dark">
          Cargando perfil...
        </p>

        <template v-else-if="perfil">
          <dl class="grid gap-4 border-t border-cyan-signal/15 pt-4 sm:grid-cols-3">
            <div class="min-w-0">
              <dt class="font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark">
                Correo
              </dt>
              <dd class="mt-0.5 break-all font-body text-sm text-bone-canvas">{{ perfil.email }}</dd>
            </div>
            <div class="min-w-0">
              <dt class="font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark">
                Teléfono
              </dt>
              <dd class="mt-0.5 font-mono text-sm tabular-nums text-bone-canvas">{{ perfil.telefono }}</dd>
            </div>
            <div class="min-w-0">
              <dt class="font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark">
                Puntos actuales
              </dt>
              <dd
                class="mt-0.5 font-mono text-lg font-bold tabular-nums"
                :class="perfil.puntos_actuales < 0 ? 'text-alert-dark' : 'text-amber-core'"
              >
                {{ perfil.puntos_actuales }} pts
              </dd>
            </div>
          </dl>

          <div class="grid gap-4 border-t border-cyan-signal/15 pt-4 sm:grid-cols-2">
            <div class="space-y-1.5 bg-void-console p-3 seam-dark">
              <p class="font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-holo-cyan">
                Strikes y estado de acceso
              </p>
              <p class="font-mono text-xs tabular-nums text-bone-canvas">
                Compras: {{ perfil.strikes_compras }}
                <span v-if="perfil.bloqueo_compras" class="text-alert-dark">(Bloqueado)</span>
                <span
                  v-if="perfil.progreso_rehab_compras !== null && perfil.progreso_rehab_compras !== undefined"
                  class="text-mist-dark"
                >
                  · Rehab: {{ perfil.progreso_rehab_compras }}
                </span>
              </p>
              <p class="font-mono text-xs tabular-nums text-bone-canvas">
                Apartados/Pedidos: {{ perfil.strikes_apartados_pedidos }}
                <span v-if="perfil.bloqueo_apartados_pedidos" class="text-alert-dark">(Bloqueado)</span>
                <span
                  v-if="perfil.progreso_rehab_apartados !== null && perfil.progreso_rehab_apartados !== undefined"
                  class="text-mist-dark"
                >
                  · Rehab: {{ perfil.progreso_rehab_apartados }}
                </span>
              </p>
            </div>

            <div class="space-y-1.5 bg-void-console p-3 seam-dark">
              <p class="font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-amber-core">
                Fiado ({{ perfil.fiado_activo ? 'Activo' : 'Inactivo' }})
              </p>
              <p class="font-mono text-xs tabular-nums text-bone-canvas">
                Límite: {{ formatMxnFromCentavos(perfil.limite_fiado_centavos) }}
              </p>
              <p class="font-mono text-xs tabular-nums text-bone-canvas">
                Adeudo: {{ formatMxnFromCentavos(perfil.adeudo_fiado_centavos) }}
              </p>
              <p
                v-if="perfil.margen_fiado_centavos !== undefined"
                class="font-mono text-xs tabular-nums text-ok-dark"
              >
                Margen disponible: {{ formatMxnFromCentavos(perfil.margen_fiado_centavos) }}
              </p>
            </div>
          </div>

          <div v-if="perfil.adeudos_fiados && perfil.adeudos_fiados.length > 0" class="space-y-2">
            <h3 class="font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark">
              Adeudos fiados pendientes
            </h3>
            <ul class="divide-y divide-cyan-signal/15 bg-void-console px-3 seam-dark">
              <li
                v-for="adeudo in perfil.adeudos_fiados"
                :key="adeudo.pago_id"
                class="flex flex-wrap items-center justify-between gap-2 py-2.5"
              >
                <div class="flex flex-wrap items-center gap-2">
                  <span class="font-mono text-sm font-bold text-holo-cyan">
                    {{ adeudo.codigo_corto }}
                  </span>
                  <span class="font-mono text-[11px] text-mist-dark">
                    {{ formatFechaSegura(adeudo.fecha) }}
                  </span>
                </div>
                <span class="font-mono text-sm font-bold tabular-nums text-amber-core">
                  {{ formatMxnFromCentavos(adeudo.monto_centavos) }}
                </span>
              </li>
            </ul>
          </div>
        </template>
      </ArmorPlate>

      <!-- Password & Email -->
      <div class="grid gap-4 lg:grid-cols-2">
        <ArmorPlate class="space-y-4">
          <h2 class="font-display text-2xl font-extrabold uppercase tracking-[0.04em]">
            Cambiar contraseña
          </h2>
          <p class="font-body text-xs text-mist-dark">
            <template v-if="rolConocido === null">
              Mínimo 16 caracteres para cuentas ADMIN y 8 caracteres para cuentas CLIENTE.
            </template>
            <template v-else>
              Mínimo {{ minPasswordLength }} caracteres para tu cuenta {{ esAdmin ? 'administrativa' : 'de cliente' }}.
            </template>
            Al actualizarla se cerrarán tus dispositivos verificados.
          </p>

          <p
            v-if="errorPw"
            role="alert"
            class="border-l-4 border-alert-dark bg-void-console px-3 py-2 text-xs text-alert-dark"
          >
            {{ errorPw }}
          </p>
          <p
            v-if="okPw"
            role="status"
            class="border-l-4 border-ok-dark bg-void-console px-3 py-2 text-xs text-ok-dark"
          >
            {{ okPw }}
          </p>

          <form
            data-testid="form-cambiar-password"
            class="space-y-3"
            novalidate
            @submit.prevent="handleCambiarPassword"
          >
            <div class="space-y-1">
              <label
                for="pw-actual"
                class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
              >
                Contraseña actual
              </label>
              <input
                id="pw-actual"
                v-model="pwActual"
                name="pw_actual"
                type="password"
                autocomplete="current-password"
                required
                class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>

            <div class="space-y-1">
              <label
                for="pw-nueva"
                class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
              >
                {{
                  rolConocido === null
                    ? 'Nueva contraseña (mín. 8 / 16 ADMIN)'
                    : `Nueva contraseña (mín. ${minPasswordLength})`
                }}
              </label>
              <input
                id="pw-nueva"
                v-model="pwNueva"
                name="pw_nueva"
                type="password"
                autocomplete="new-password"
                required
                :minlength="minPasswordLength"
                maxlength="128"
                class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>

            <BaseButton type="submit" variant="primary" :loading="enviandoPw">
              Actualizar contraseña
            </BaseButton>
          </form>
        </ArmorPlate>

        <ArmorPlate class="space-y-4">
          <h2 class="font-display text-2xl font-extrabold uppercase tracking-[0.04em]">
            Cambiar correo electrónico
          </h2>
          <p class="font-body text-xs text-mist-dark">
            Solicita el cambio con tu contraseña actual y confirma el nuevo correo con el código OTP recibido.
          </p>

          <p
            v-if="errorCorreo"
            role="alert"
            class="border-l-4 border-alert-dark bg-void-console px-3 py-2 text-xs text-alert-dark"
          >
            {{ errorCorreo }}
          </p>
          <p
            v-if="okCorreo"
            role="status"
            class="border-l-4 border-ok-dark bg-void-console px-3 py-2 text-xs text-ok-dark"
          >
            {{ okCorreo }}
          </p>

          <form
            data-testid="form-cambiar-correo"
            class="space-y-3"
            @submit.prevent="handleSolicitarCambioCorreo"
          >
            <fieldset :disabled="authStore.requiereCambioPassword" class="space-y-3">
            <div class="space-y-1">
              <label
                for="correo-pw"
                class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
              >
                Contraseña actual
              </label>
              <input
                id="correo-pw"
                v-model="correoPwActual"
                name="correo_password_actual"
                type="password"
                autocomplete="current-password"
                :disabled="authStore.requiereCambioPassword"
                required
                class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none disabled:opacity-50"
              />
            </div>

            <div class="space-y-1">
              <label
                for="correo-nuevo"
                class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
              >
                Nuevo correo
              </label>
              <input
                id="correo-nuevo"
                v-model="correoNuevo"
                name="correo_nuevo"
                type="email"
                autocomplete="email"
                :disabled="authStore.requiereCambioPassword"
                required
                maxlength="160"
                class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none disabled:opacity-50"
              />
            </div>

            <BaseButton
              type="submit"
              variant="secondary"
              :loading="enviandoCorreo"
              :disabled="authStore.requiereCambioPassword"
            >
              Solicitar cambio
            </BaseButton>
            </fieldset>
          </form>

          <form
            v-if="pasoConfirmarCorreo"
            data-testid="form-confirmar-correo"
            class="space-y-3 border-t border-cyan-signal/15 pt-4"
            @submit.prevent="handleConfirmarCorreo"
          >
            <div class="space-y-1">
              <label
                for="correo-otp"
                class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-holo-cyan"
              >
                Código OTP recibido (6 dígitos)
              </label>
              <input
                id="correo-otp"
                v-model="correoOtp"
                name="correo_otp"
                type="text"
                inputmode="numeric"
                autocomplete="one-time-code"
                pattern="[0-9]{6}"
                maxlength="6"
                required
                class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-mono text-base font-bold tracking-[0.2em] tabular-nums text-holo-cyan focus:border-holo-cyan focus:outline-none"
              />
            </div>
            <BaseButton type="submit" variant="primary" :loading="enviandoCorreo">
              Confirmar correo
            </BaseButton>
          </form>
        </ArmorPlate>
      </div>

      <!-- TOTP & Trusted Devices -->
      <div class="grid gap-4 lg:grid-cols-2">
        <ArmorPlate class="space-y-4">
          <div class="flex items-center gap-2">
            <ShieldCheck class="h-5 w-5 shrink-0 text-holo-cyan" :stroke-width="2" aria-hidden="true" />
            <h2 class="font-display text-2xl font-extrabold uppercase tracking-[0.04em]">
              Autenticación TOTP
            </h2>
          </div>

          <p
            v-if="errorTotp"
            role="alert"
            class="border-l-4 border-alert-dark bg-void-console px-3 py-2 text-xs text-alert-dark"
          >
            {{ errorTotp }}
          </p>
          <p
            v-if="okTotp"
            role="status"
            class="border-l-4 border-ok-dark bg-void-console px-3 py-2 text-xs text-ok-dark"
          >
            {{ okTotp }}
          </p>

          <!-- Show 10 one-time recovery codes after activation -->
          <div
            v-if="codigosRecuperacion.length > 0 && !codigosGuardados"
            class="space-y-3 border border-amber-core/60 bg-void-console p-4"
          >
            <p class="font-mono text-xs font-bold uppercase tracking-[0.12em] text-amber-core">
              10 códigos de recuperación (guárdalos ahora)
            </p>
            <ul class="grid grid-cols-2 gap-2">
              <li
                v-for="rec in codigosRecuperacion"
                :key="rec"
                class="border border-cyan-signal/20 bg-midnight-chassis px-2 py-1 font-mono text-xs tabular-nums text-holo-cyan"
              >
                {{ rec }}
              </li>
            </ul>
            <div class="flex flex-wrap gap-2">
              <BaseButton
                variant="outline"
                compact
                @click="copiarTexto(codigosRecuperacion.join('\n'), 'rec-codes')"
              >
                <Check v-if="copiadoTag === 'rec-codes'" class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
                <Copy v-else class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
                <span>{{ copiadoTag === 'rec-codes' ? 'Copiados' : 'Copiar códigos' }}</span>
              </BaseButton>
              <BaseButton variant="primary" compact @click="codigosGuardados = true">
                Ya los guardé
              </BaseButton>
            </div>
          </div>

          <!-- TOTP Active -->
          <div v-if="totpActivo" class="space-y-3">
            <template v-if="esAdmin">
              <p class="border-l-4 border-amber-core bg-void-console px-3 py-2 font-body text-xs text-amber-hot">
                Para cuentas administrativas el doble factor TOTP es obligatorio y no puede desactivarse (PS-39).
              </p>
              <BaseButton
                data-testid="btn-desactivar-totp"
                variant="danger-outline"
                disabled
              >
                Desactivar TOTP (bloqueado para ADMIN)
              </BaseButton>
            </template>

            <form v-else class="space-y-3" @submit.prevent="handleDesactivarTotp">
              <input
                v-model="totpDesactivarPw"
                name="totp_desactivar_pw"
                type="password"
                placeholder="Contraseña actual"
                aria-label="Contraseña actual para desactivar TOTP"
                required
                class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
              <input
                v-model="totpDesactivarCodigo"
                name="totp_desactivar_codigo"
                type="text"
                inputmode="numeric"
                pattern="[0-9]{6}"
                maxlength="6"
                placeholder="Código TOTP (6 dígitos)"
                aria-label="Código TOTP para desactivar"
                required
                class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-mono text-sm tracking-[0.2em] tabular-nums text-holo-cyan focus:border-holo-cyan focus:outline-none"
              />
              <BaseButton
                data-testid="btn-desactivar-totp"
                type="submit"
                variant="danger-outline"
                :loading="enviandoTotp"
              >
                Desactivar TOTP
              </BaseButton>
            </form>
          </div>

          <!-- TOTP Inactive -->
          <div v-else class="space-y-3">
            <form
              v-if="!totpSetup"
              data-testid="form-totp-configurar"
              class="space-y-3"
              @submit.prevent="handleConfigurarTotp"
            >
              <p class="font-body text-xs text-mist-dark">
                Protege tu cuenta con una app autenticadora mediante carga manual (sin código QR).
              </p>
              <input
                v-model="totpPwActual"
                name="totp_pw_actual"
                type="password"
                placeholder="Contraseña actual"
                aria-label="Contraseña actual para configurar TOTP"
                :disabled="authStore.requiereCambioPassword"
                required
                class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none disabled:opacity-50"
              />
              <BaseButton
                type="submit"
                variant="secondary"
                :loading="enviandoTotp"
                :disabled="authStore.requiereCambioPassword"
              >
                Configurar TOTP
              </BaseButton>
            </form>

            <form v-else class="space-y-3" @submit.prevent="handleActivarTotp">
              <div class="space-y-2 border border-cyan-signal/25 bg-void-console p-3">
                <p class="font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark">
                  Clave Base32
                </p>
                <p class="break-all font-mono text-sm font-bold text-holo-cyan">
                  {{ totpSetup.secreto_base32 }}
                </p>
                <div class="flex flex-wrap gap-2">
                  <BaseButton
                    variant="outline"
                    compact
                    @click="copiarTexto(totpSetup.secreto_base32, 'totp-sec')"
                  >
                    {{ copiadoTag === 'totp-sec' ? 'Copiada' : 'Copiar clave' }}
                  </BaseButton>
                  <a
                    v-if="otpauthUriValida"
                    :href="otpauthUriValida"
                    class="inline-flex min-h-[44px] items-center border border-holo-cyan/40 px-3 font-mono text-[11px] font-bold uppercase tracking-[0.1em] text-holo-cyan hover:border-holo-cyan"
                  >
                    Abrir otpauth://
                  </a>
                </div>
              </div>
              <input
                v-model="totpCodigo"
                name="totp_activar_codigo"
                type="text"
                inputmode="numeric"
                pattern="[0-9]{6}"
                maxlength="6"
                placeholder="Código de 6 dígitos"
                aria-label="Código TOTP para activar"
                required
                class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-mono text-base tracking-[0.2em] tabular-nums text-holo-cyan focus:border-holo-cyan focus:outline-none"
              />
              <BaseButton type="submit" variant="primary" :loading="enviandoTotp">
                Activar TOTP
              </BaseButton>
            </form>
          </div>
        </ArmorPlate>

        <ArmorPlate class="space-y-4">
          <div class="flex items-center gap-2">
            <Laptop class="h-5 w-5 shrink-0 text-amber-core" :stroke-width="2" aria-hidden="true" />
            <h2 class="font-display text-2xl font-extrabold uppercase tracking-[0.04em]">
              Dispositivos verificados
            </h2>
          </div>

          <p
            v-if="errorDispositivos"
            role="alert"
            class="border-l-4 border-alert-dark bg-void-console px-3 py-2 text-xs text-alert-dark"
          >
            {{ errorDispositivos }}
          </p>

          <p v-if="cargandoDispositivos" class="font-mono text-xs text-mist-dark">
            Cargando dispositivos...
          </p>

          <p v-else-if="dispositivos.length === 0" class="font-body text-sm text-mist-dark">
            No tienes dispositivos verificados activos.
          </p>

          <ul v-else class="divide-y divide-cyan-signal/15">
            <li
              v-for="disp in dispositivos"
              :key="disp.id"
              class="flex flex-col gap-2 py-3 sm:flex-row sm:items-center sm:justify-between"
            >
              <div class="min-w-0 space-y-0.5">
                <p class="truncate font-body text-sm font-semibold text-bone-canvas">
                  {{ disp.etiqueta ?? 'Dispositivo sin etiqueta' }}
                </p>
                <p class="font-mono text-[11px] tabular-nums text-mist-dark">
                  Último uso: {{ formatFechaSegura(disp.ultimo_uso_en) }}
                </p>
                <p class="font-mono text-[11px] tabular-nums text-mist-dark">
                  Expira: {{ formatFechaSegura(disp.expira_en) }}
                </p>
              </div>
              <BaseButton
                :data-testid="`revocar-dispositivo-${disp.id}`"
                variant="danger-outline"
                compact
                class="min-h-[44px]"
                :loading="revocandoId === disp.id"
                @click="handleRevocarDispositivo(disp.id)"
              >
                <Trash2 class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
                <span>Revocar</span>
              </BaseButton>
            </li>
          </ul>
        </ArmorPlate>
      </div>

      <!-- Privacy Notice & ARCO -->
      <ArmorPlate class="space-y-5">
        <div class="flex flex-wrap items-center justify-between gap-2">
          <h2 class="font-display text-2xl font-extrabold uppercase tracking-[0.04em]">
            Privacidad y solicitudes ARCO (LFPDPPP)
          </h2>
          <StatusTag v-if="aviso" variant="cyan">{{ aviso.version }}</StatusTag>
        </div>

        <p
          v-if="aviso"
          class="max-h-40 overflow-y-auto whitespace-pre-line border border-cyan-signal/20 bg-void-console p-4 font-body text-xs leading-relaxed text-mist-dark"
        >
          {{ aviso.contenido }}
        </p>

        <p
          v-if="errorArco"
          role="alert"
          class="border-l-4 border-alert-dark bg-void-console px-3 py-2 text-xs text-alert-dark"
        >
          {{ errorArco }}
        </p>

        <div
          v-if="arcoCreada"
          role="status"
          class="space-y-1 border-l-4 border-ok-dark bg-void-console px-4 py-3 text-xs text-ok-dark"
        >
          <p class="font-mono font-bold uppercase">
            Solicitud ARCO #{{ arcoCreada.id }} · {{ arcoCreada.tipo }} · {{ arcoCreada.estado }}
          </p>
          <p class="font-mono text-mist-dark">
            Registrada el {{ formatFechaSegura(arcoCreada.creado_en) }}
          </p>
        </div>

        <form data-testid="form-arco" class="space-y-4" @submit.prevent="handleSolicitarArco">
          <fieldset :disabled="authStore.requiereCambioPassword" class="grid gap-4 sm:grid-cols-2">
          <div class="space-y-1">
            <label
              for="arco-tipo"
              class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
            >
              Tipo de derecho ARCO
            </label>
            <select
              id="arco-tipo"
              v-model="arcoTipo"
              name="arco_tipo"
              :disabled="authStore.requiereCambioPassword"
              class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none disabled:opacity-50"
            >
              <option value="ACCESO">Acceso</option>
              <option value="RECTIFICACION">Rectificación</option>
              <option value="CANCELACION">Cancelación (baja)</option>
              <option value="OPOSICION">Oposición</option>
            </select>
          </div>

          <div class="space-y-1 sm:col-span-2">
            <label
              for="arco-motivo"
              class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
            >
              Motivo (opcional, máx. 500 caracteres)
            </label>
            <textarea
              id="arco-motivo"
              v-model="arcoMotivo"
              name="arco_motivo"
              rows="3"
              maxlength="500"
              :disabled="authStore.requiereCambioPassword"
              placeholder="Describe brevemente tu solicitud..."
              class="w-full border border-holo-cyan/30 bg-void-console p-3 font-body text-sm text-bone-canvas placeholder:text-mist-dark/60 focus:border-holo-cyan focus:outline-none disabled:opacity-50"
            />
          </div>

          <div class="sm:col-span-2">
            <BaseButton
              type="submit"
              variant="secondary"
              :loading="enviandoArco"
              :disabled="authStore.requiereCambioPassword"
            >
              Enviar solicitud ARCO
            </BaseButton>
          </div>
          </fieldset>
        </form>
      </ArmorPlate>
    </div>
  </AppShell>
</template>
