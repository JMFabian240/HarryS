<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue'
import AppShell from '@/shared/components/AppShell.vue'
import ArmorPlate from '@/shared/components/ArmorPlate.vue'
import BaseButton from '@/shared/components/BaseButton.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import { ApiError } from '@/shared/api/client'
import {
  cancelarRegistroPendiente,
  corregirCorreoPendiente,
  getAvisoPrivacidad,
  reenviarOtpRegistro,
  registrarCuenta,
  verificarOtpRegistro,
  type AvisoPrivacidadResponse,
} from './api'

type PasoRegistro = 'registro' | 'otp' | 'verificado'

const paso = ref<PasoRegistro>('registro')

const aviso = ref<AvisoPrivacidadResponse | null>(null)
const cargandoAviso = ref(false)
const errorAviso = ref<string | null>(null)

const username = ref('')
const nombre = ref('')
const email = ref('')
const telefono = ref('')
const password = ref('')
const aceptaPrivacidad = ref(false)

const codigoOtp = ref('')
const cooldownSegundos = ref(0)
let cooldownTimer: number | null = null

const mostrarCorregir = ref(false)
const corregirUsername = ref('')
const corregirPassword = ref('')
const corregirNuevoEmail = ref('')

const mostrarCancelar = ref(false)
const cancelarUsername = ref('')
const cancelarEmail = ref('')
const cancelarPassword = ref('')
const confirmarCancelacion = ref(false)

const enviando = ref(false)
const errorMensaje = ref<string | null>(null)
const infoMensaje = ref<string | null>(null)

const EMAIL_REGEX = /^\S+@\S+\.\S+$/

function formatError(error: unknown, fallback: string): string {
  if (error instanceof ApiError && error.status === 429 && error.retryAfterSeconds !== null) {
    return `${error.message} Espera ${error.retryAfterSeconds} segundos.`
  }
  return error instanceof Error ? error.message : fallback
}

function iniciarCooldown(segundos = 60): void {
  detenerCooldown()
  cooldownSegundos.value = Math.max(1, Math.ceil(segundos))
  cooldownTimer = window.setInterval(() => {
    if (cooldownSegundos.value <= 1) {
      cooldownSegundos.value = 0
      detenerCooldown()
      return
    }
    cooldownSegundos.value -= 1
  }, 1000)
}

function detenerCooldown(): void {
  if (cooldownTimer !== null) {
    window.clearInterval(cooldownTimer)
    cooldownTimer = null
  }
}

async function cargarAviso(): Promise<void> {
  cargandoAviso.value = true
  errorAviso.value = null
  try {
    aviso.value = await getAvisoPrivacidad()
  } catch (error) {
    errorAviso.value =
      error instanceof Error ? error.message : 'No se pudo cargar el aviso de privacidad.'
  } finally {
    cargandoAviso.value = false
  }
}

async function handleRegistrar(): Promise<void> {
  if (enviando.value) return
  errorMensaje.value = null
  infoMensaje.value = null

  if (!aviso.value || !aceptaPrivacidad.value) {
    errorMensaje.value = 'Debes leer y aceptar el aviso de privacidad para continuar.'
    return
  }

  const userTrim = username.value.trim()
  const nombreTrim = nombre.value.trim()
  const emailTrim = email.value.trim()
  const telTrim = telefono.value.trim()
  if (userTrim.length < 3) {
    errorMensaje.value = 'El usuario debe tener al menos 3 caracteres.'
    return
  }
  if (nombreTrim.length < 2) {
    errorMensaje.value = 'Ingresa tu nombre completo.'
    return
  }
  if (!EMAIL_REGEX.test(emailTrim)) {
    errorMensaje.value = 'Ingresa un correo electrónico válido.'
    return
  }
  if (!/^\d{10,15}$/.test(telTrim)) {
    errorMensaje.value = 'Ingresa un teléfono válido de 10 a 15 dígitos.'
    return
  }
  if (password.value.length < 8) {
    errorMensaje.value = 'La contraseña debe tener al menos 8 caracteres.'
    return
  }

  enviando.value = true
  try {
    const res = await registrarCuenta({
      username: userTrim,
      nombre: nombreTrim,
      email: emailTrim,
      telefono: telTrim,
      password: password.value,
      acepta_privacidad: true,
    })
    password.value = ''
    corregirUsername.value = userTrim
    cancelarUsername.value = userTrim
    cancelarEmail.value = emailTrim
    infoMensaje.value = res.message
    paso.value = 'otp'
  } catch (error) {
    errorMensaje.value = formatError(error, 'No fue posible procesar el registro.')
  } finally {
    enviando.value = false
  }
}

async function handleVerificarOtp(): Promise<void> {
  if (enviando.value) return
  errorMensaje.value = null
  infoMensaje.value = null

  const emailTrim = email.value.trim()
  const otpTrim = codigoOtp.value.trim()
  if (!EMAIL_REGEX.test(emailTrim)) {
    errorMensaje.value = 'Ingresa un correo electrónico válido.'
    return
  }
  if (!/^\d{6}$/.test(otpTrim)) {
    errorMensaje.value = 'Ingresa un código OTP válido de 6 dígitos.'
    return
  }

  enviando.value = true
  try {
    const res = await verificarOtpRegistro({
      email: emailTrim,
      codigo: otpTrim,
    })
    infoMensaje.value = res.message
    paso.value = 'verificado'
    detenerCooldown()
  } catch (error) {
    errorMensaje.value = formatError(error, 'No fue posible verificar el código.')
  } finally {
    enviando.value = false
  }
}

async function handleReenviarOtp(): Promise<void> {
  if (enviando.value || cooldownSegundos.value > 0) return
  errorMensaje.value = null
  infoMensaje.value = null

  const emailTrim = email.value.trim()
  if (!EMAIL_REGEX.test(emailTrim)) {
    errorMensaje.value = 'Ingresa un correo electrónico válido para reenviar el código.'
    return
  }

  enviando.value = true
  try {
    const res = await reenviarOtpRegistro({ email: emailTrim })
    infoMensaje.value = res.message
    iniciarCooldown(60)
  } catch (error) {
    if (error instanceof ApiError && error.status === 429 && error.retryAfterSeconds !== null) {
      iniciarCooldown(error.retryAfterSeconds)
      errorMensaje.value = `${error.message} Podrás reintentar en ${error.retryAfterSeconds} s.`
    } else {
      errorMensaje.value = formatError(error, 'No fue posible reenviar el código.')
    }
  } finally {
    enviando.value = false
  }
}

async function handleCorregirCorreo(): Promise<void> {
  if (enviando.value) return
  errorMensaje.value = null
  infoMensaje.value = null

  const newMail = corregirNuevoEmail.value.trim()
  if (!EMAIL_REGEX.test(newMail)) {
    errorMensaje.value = 'Ingresa un nuevo correo electrónico válido.'
    return
  }

  enviando.value = true
  try {
    const targetUser = (corregirUsername.value || username.value).trim()
    const res = await corregirCorreoPendiente({
      username: targetUser,
      password: corregirPassword.value,
      nuevo_email: newMail,
    })
    email.value = newMail
    cancelarEmail.value = newMail
    corregirPassword.value = ''
    mostrarCorregir.value = false
    infoMensaje.value = res.message
  } catch (error) {
    errorMensaje.value = formatError(error, 'No fue posible actualizar el correo.')
  } finally {
    enviando.value = false
  }
}

async function handleCancelarRegistro(): Promise<void> {
  if (enviando.value) return
  errorMensaje.value = null
  infoMensaje.value = null

  if (!confirmarCancelacion.value) {
    errorMensaje.value = 'Confirma la eliminación de tu solicitud pendiente para continuar.'
    return
  }

  enviando.value = true
  try {
    await cancelarRegistroPendiente({
      username: (cancelarUsername.value || username.value).trim(),
      email: (cancelarEmail.value || email.value).trim(),
      password: cancelarPassword.value,
    })
    cancelarPassword.value = ''
    confirmarCancelacion.value = false
    mostrarCancelar.value = false
    detenerCooldown()
    paso.value = 'registro'
    infoMensaje.value = 'Solicitud pendiente cancelada. Tu usuario y teléfono quedaron liberados.'
  } catch (error) {
    errorMensaje.value = formatError(error, 'No fue posible cancelar la solicitud pendiente.')
  } finally {
    enviando.value = false
  }
}

function irAPasoOtp(): void {
  errorMensaje.value = null
  infoMensaje.value = null
  corregirUsername.value = username.value.trim()
  cancelarUsername.value = username.value.trim()
  cancelarEmail.value = email.value.trim()
  paso.value = 'otp'
}

onMounted(() => {
  void cargarAviso()
})

onBeforeUnmount(() => {
  detenerCooldown()
})
</script>

<template>
  <AppShell surface="tienda">
    <div class="mx-auto max-w-xl py-4">
      <ArmorPlate hud class="space-y-6">
        <div class="space-y-2">
          <StatusTag variant="amber">
            {{ paso === 'registro' ? 'Registro universitario' : paso === 'otp' ? 'Verificación OTP' : 'Cuenta lista' }}
          </StatusTag>
          <h1 class="font-display text-3xl font-black uppercase tracking-[0.04em] text-bone-canvas">
            {{
              paso === 'registro'
                ? 'Crear cuenta'
                : paso === 'otp'
                  ? 'Verifica tu correo'
                  : 'Correo verificado'
            }}
          </h1>
          <p class="font-body text-sm text-mist-dark">
            {{
              paso === 'registro'
                ? 'Completa tus datos y acepta el aviso de privacidad. Recibirás un código OTP de 6 dígitos.'
                : paso === 'otp'
                  ? 'Ingresa el código de 6 dígitos enviado a tu correo electrónico para activar tu cuenta.'
                  : 'Tu correo fue confirmado. Ya puedes iniciar sesión en Harry´S.'
            }}
          </p>
        </div>

        <div
          v-if="errorMensaje"
          role="alert"
          class="border-l-4 border-alert-dark bg-void-console px-4 py-3 font-body text-sm font-semibold text-alert-dark"
        >
          {{ errorMensaje }}
        </div>

        <div
          v-if="infoMensaje"
          role="status"
          class="border-l-4 border-ok-dark bg-void-console px-4 py-3 font-body text-sm text-ok-dark"
        >
          {{ infoMensaje }}
        </div>

        <!-- Step 1: Registration form -->
        <form v-if="paso === 'registro'" class="space-y-4" novalidate @submit.prevent="handleRegistrar">
          <div class="grid gap-4 sm:grid-cols-2">
            <div class="space-y-1.5">
              <label
                for="reg-username"
                class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
              >
                Usuario
              </label>
              <input
                id="reg-username"
                v-model="username"
                name="username"
                type="text"
                autocomplete="username"
                required
                minlength="3"
                maxlength="32"
                class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>

            <div class="space-y-1.5">
              <label
                for="reg-nombre"
                class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
              >
                Nombre completo
              </label>
              <input
                id="reg-nombre"
                v-model="nombre"
                name="nombre"
                type="text"
                autocomplete="name"
                required
                minlength="2"
                maxlength="120"
                class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>
          </div>

          <div class="grid gap-4 sm:grid-cols-2">
            <div class="space-y-1.5">
              <label
                for="reg-email"
                class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
              >
                Correo electrónico
              </label>
              <input
                id="reg-email"
                v-model="email"
                name="email"
                type="email"
                autocomplete="email"
                required
                maxlength="160"
                class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>

            <div class="space-y-1.5">
              <label
                for="reg-telefono"
                class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
              >
                Teléfono (10–15 dígitos)
              </label>
              <input
                id="reg-telefono"
                v-model="telefono"
                name="telefono"
                type="tel"
                autocomplete="tel"
                required
                minlength="10"
                maxlength="15"
                class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>
          </div>

          <div class="space-y-1.5">
            <label
              for="reg-password"
              class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
            >
              Contraseña (mínimo 8 caracteres)
            </label>
            <input
              id="reg-password"
              v-model="password"
              name="password"
              type="password"
              autocomplete="new-password"
              required
              minlength="8"
              maxlength="128"
              class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
            />
          </div>

          <!-- Privacy notice (LFPDPPP) -->
          <div class="space-y-2 border border-cyan-signal/25 bg-void-console p-4">
            <div class="flex flex-wrap items-center justify-between gap-2">
              <p class="font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-holo-cyan">
                Aviso de privacidad (LFPDPPP)
              </p>
              <span v-if="aviso" class="font-mono text-[11px] text-mist-dark">
                {{ aviso.version }} · Vigente {{ aviso.vigente_desde }}
              </span>
            </div>

            <p v-if="cargandoAviso" class="font-mono text-xs text-mist-dark">
              Cargando aviso de privacidad...
            </p>
            <div v-else-if="errorAviso" class="space-y-2">
              <p class="font-body text-xs text-alert-dark">{{ errorAviso }}</p>
              <BaseButton variant="outline" compact @click="cargarAviso">Reintentar</BaseButton>
            </div>
            <p
              v-else-if="aviso"
              class="max-h-36 overflow-y-auto whitespace-pre-line font-body text-xs leading-relaxed text-mist-dark"
            >
              {{ aviso.contenido }}
            </p>

            <label class="flex min-h-[44px] cursor-pointer items-center gap-3 pt-1">
              <input
                v-model="aceptaPrivacidad"
                name="acepta_privacidad"
                type="checkbox"
                :disabled="!aviso"
                class="h-5 w-5 shrink-0 accent-amber-core disabled:cursor-not-allowed disabled:opacity-50"
              />
              <span class="font-body text-sm text-bone-canvas">
                He leído y acepto el aviso de privacidad.
              </span>
            </label>
          </div>

          <BaseButton type="submit" variant="primary" class="w-full" :loading="enviando">
            Registrarme
          </BaseButton>

          <div class="flex flex-wrap items-center justify-between gap-2 border-t border-cyan-signal/15 pt-4">
            <button
              data-testid="btn-ir-otp"
              type="button"
              class="min-h-[44px] font-mono text-[11px] font-bold uppercase tracking-[0.1em] text-holo-cyan underline underline-offset-4 hover:text-amber-core focus-visible:outline-2 focus-visible:outline-holo-cyan"
              @click="irAPasoOtp"
            >
              Ya tengo un código OTP
            </button>
            <BaseButton to="/login" variant="outline" compact class="min-h-[44px]">
              Ya tengo cuenta
            </BaseButton>
          </div>
        </form>

        <!-- Step 2: OTP verification & pending registration management -->
        <div v-else-if="paso === 'otp'" class="space-y-5">
          <form
            data-testid="form-verificar-otp"
            class="space-y-4"
            novalidate
            @submit.prevent="handleVerificarOtp"
          >
            <div class="space-y-1.5">
              <label
                for="otp-email"
                class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
              >
                Correo electrónico
              </label>
              <input
                id="otp-email"
                v-model="email"
                name="otp_email"
                type="email"
                required
                class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>

            <div class="space-y-1.5">
              <label
                for="otp-codigo"
                class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
              >
                Código OTP (6 dígitos)
              </label>
              <input
                id="otp-codigo"
                v-model="codigoOtp"
                name="codigo"
                type="text"
                inputmode="numeric"
                autocomplete="one-time-code"
                pattern="[0-9]{6}"
                maxlength="6"
                required
                placeholder="000000"
                class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-mono text-lg font-bold tracking-[0.25em] tabular-nums text-holo-cyan placeholder:text-mist-dark/50 focus:border-holo-cyan focus:outline-none"
              />
            </div>

            <div class="flex flex-wrap gap-3">
              <BaseButton type="submit" variant="primary" :loading="enviando">
                Verificar correo
              </BaseButton>
              <BaseButton
                type="button"
                variant="outline"
                :disabled="enviando || cooldownSegundos > 0"
                @click="handleReenviarOtp"
              >
                {{ cooldownSegundos > 0 ? `Reenviar en ${cooldownSegundos} s` : 'Reenviar código' }}
              </BaseButton>
            </div>
          </form>

          <!-- Sub-actions: Corregir correo / Cancelar registro -->
          <div class="space-y-3 border-t border-cyan-signal/15 pt-4">
            <div class="flex flex-wrap gap-3">
              <button
                data-testid="toggle-corregir-correo"
                type="button"
                class="min-h-[44px] font-mono text-[11px] font-bold uppercase tracking-[0.1em] text-holo-cyan underline underline-offset-4 hover:text-amber-core focus-visible:outline-2 focus-visible:outline-holo-cyan"
                @click="mostrarCorregir = !mostrarCorregir"
              >
                {{ mostrarCorregir ? 'Ocultar corrección de correo' : 'Corregir correo pendiente' }}
              </button>

              <button
                data-testid="toggle-cancelar-registro"
                type="button"
                class="min-h-[44px] font-mono text-[11px] font-bold uppercase tracking-[0.1em] text-alert-dark underline underline-offset-4 hover:text-amber-core focus-visible:outline-2 focus-visible:outline-holo-cyan"
                @click="mostrarCancelar = !mostrarCancelar"
              >
                {{ mostrarCancelar ? 'Ocultar cancelación' : 'Cancelar registro pendiente' }}
              </button>
            </div>

            <form
              v-if="mostrarCorregir"
              data-testid="form-corregir-correo"
              class="space-y-3 border border-cyan-signal/25 bg-void-console p-4"
              @submit.prevent="handleCorregirCorreo"
            >
              <p class="font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-holo-cyan">
                Corregir correo electrónico
              </p>
              <input
                v-model="corregirUsername"
                name="corregir_username"
                type="text"
                placeholder="Usuario"
                aria-label="Usuario para corregir correo"
                required
                class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-midnight-chassis px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
              <input
                v-model="corregirPassword"
                name="corregir_password"
                type="password"
                placeholder="Contraseña del registro"
                aria-label="Contraseña del registro"
                required
                class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-midnight-chassis px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
              <input
                v-model="corregirNuevoEmail"
                name="nuevo_email"
                type="email"
                placeholder="Nuevo correo electrónico"
                aria-label="Nuevo correo electrónico"
                required
                class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-midnight-chassis px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
              <BaseButton type="submit" variant="secondary" :loading="enviando">
                Actualizar correo
              </BaseButton>
            </form>

            <form
              v-if="mostrarCancelar"
              data-testid="form-cancelar-registro"
              class="space-y-3 border border-alert-dark/50 bg-void-console p-4"
              @submit.prevent="handleCancelarRegistro"
            >
              <p class="font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-alert-dark">
                Cancelar registro pendiente
              </p>
              <p class="font-body text-xs text-mist-dark">
                Esta acción eliminará la solicitud no verificada y liberará tu usuario y teléfono.
              </p>
              <input
                v-model="cancelarUsername"
                name="cancelar_username"
                type="text"
                placeholder="Usuario"
                aria-label="Usuario a cancelar"
                required
                class="min-h-[44px] w-full border-b border-alert-dark/40 bg-midnight-chassis px-3 font-body text-sm text-bone-canvas focus:border-alert-dark focus:outline-none"
              />
              <input
                v-model="cancelarEmail"
                name="cancelar_email"
                type="email"
                placeholder="Correo registrado"
                aria-label="Correo registrado a cancelar"
                required
                class="min-h-[44px] w-full border-b border-alert-dark/40 bg-midnight-chassis px-3 font-body text-sm text-bone-canvas focus:border-alert-dark focus:outline-none"
              />
              <input
                v-model="cancelarPassword"
                name="cancelar_password"
                type="password"
                placeholder="Contraseña del registro"
                aria-label="Contraseña del registro a cancelar"
                required
                class="min-h-[44px] w-full border-b border-alert-dark/40 bg-midnight-chassis px-3 font-body text-sm text-bone-canvas focus:border-alert-dark focus:outline-none"
              />
              <label class="flex min-h-[44px] cursor-pointer items-center gap-3">
                <input
                  v-model="confirmarCancelacion"
                  name="confirmar_cancelacion"
                  type="checkbox"
                  class="h-5 w-5 shrink-0 accent-alert-dark"
                />
                <span class="font-body text-xs text-bone-canvas">
                  Confirmo que deseo eliminar mi registro pendiente.
                </span>
              </label>
              <BaseButton type="submit" variant="danger-outline" :loading="enviando">
                Confirmar cancelación
              </BaseButton>
            </form>
          </div>
        </div>

        <!-- Step 3: Success -->
        <div v-else class="space-y-4">
          <p class="font-body text-sm text-bone-canvas">
            Tu cuenta ya está verificada. Inicia sesión con tu usuario y contraseña para continuar.
          </p>
          <BaseButton to="/login" variant="primary">Ir a iniciar sesión</BaseButton>
        </div>
      </ArmorPlate>
    </div>
  </AppShell>
</template>
