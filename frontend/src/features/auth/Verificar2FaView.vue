<script setup lang="ts">
import { computed, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { Check, Copy, ShieldAlert } from 'lucide-vue-next'
import { sanitizeRedirectPath } from '@/app/router'
import AppShell from '@/shared/components/AppShell.vue'
import ArmorPlate from '@/shared/components/ArmorPlate.vue'
import BaseButton from '@/shared/components/BaseButton.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import { ApiError, resetCsrfCache } from '@/shared/api/client'
import { useAuthStore } from '@/shared/stores/auth'
import {
  activarTotp,
  completarSegundoFactor,
  configurarTotp,
  type TotpConfigurarResponse,
} from './api'

const route = useRoute()
const router = useRouter()
const authStore = useAuthStore()

const modoEnrolamiento = computed(
  () => authStore.requiereTotp || route.query.modo === 'enrolar',
)

const metodoLabel = computed(() => {
  const m = route.query.metodo
  if (m === 'TOTP') return 'Código de app autenticadora (TOTP)'
  if (m === 'CORREO') return 'Código enviado a tu correo'
  return 'TOTP, código por correo o código de recuperación'
})

// Standard 2FA state
const codigo = ref('')
const recordarDispositivo = ref(true)

// Mandatory TOTP enrollment state (PS-39)
const passwordActual = ref('')
const totpSetup = ref<TotpConfigurarResponse | null>(null)
const codigoTotp = ref('')
const codigosRecuperacion = ref<string[]>([])
const codigosGuardados = ref(false)
const copiadoTexto = ref<string | null>(null)

const enviando = ref(false)
const errorMensaje = ref<string | null>(null)
const errorContinuar = ref<string | null>(null)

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

async function copiarTexto(texto: string, etiqueta: string): Promise<void> {
  try {
    await navigator.clipboard.writeText(texto)
    copiadoTexto.value = etiqueta
    window.setTimeout(() => {
      if (copiadoTexto.value === etiqueta) {
        copiadoTexto.value = null
      }
    }, 2000)
  } catch {
    errorMensaje.value = 'No se pudo copiar automáticamente. Copia el valor manualmente.'
  }
}

async function handleSegundoFactor(): Promise<void> {
  if (enviando.value) return
  errorMensaje.value = null

  const codeTrim = codigo.value.trim()
  if (codeTrim.length < 6 || codeTrim.length > 10) {
    errorMensaje.value = 'Ingresa un código válido de 6 a 10 caracteres.'
    return
  }

  enviando.value = true
  try {
    const res = await completarSegundoFactor({
      codigo: codeTrim,
      recordar_dispositivo: recordarDispositivo.value,
    })

    authStore.establecerUsuario(res.usuario, {
      requiereCambioPassword: res.requiere_cambio_password,
      requiereTotp: false,
    })

    if (res.requiere_cambio_password) {
      await router.push('/cuenta')
      return
    }
    await router.push(sanitizeRedirectPath(route.query.redirect))
  } catch (error) {
    errorMensaje.value = formatError(error, 'No fue posible validar el segundo factor.')
  } finally {
    enviando.value = false
  }
}

async function handleConfigurarTotp(): Promise<void> {
  if (enviando.value) return
  errorMensaje.value = null

  enviando.value = true
  try {
    totpSetup.value = await configurarTotp({
      password_actual: passwordActual.value,
    })
  } catch (error) {
    errorMensaje.value = formatError(error, 'No fue posible iniciar la configuración TOTP.')
  } finally {
    enviando.value = false
  }
}

async function handleActivarTotp(): Promise<void> {
  if (enviando.value) return
  errorMensaje.value = null

  const codeTrim = codigoTotp.value.trim()
  if (!/^\d{6}$/.test(codeTrim)) {
    errorMensaje.value = 'Ingresa un código TOTP válido de 6 dígitos.'
    return
  }

  enviando.value = true
  try {
    const res = await activarTotp({
      password_actual: passwordActual.value,
      codigo_totp: codeTrim,
    })
    resetCsrfCache()
    passwordActual.value = ''
    codigosRecuperacion.value = res.codigos_recuperacion
  } catch (error) {
    errorMensaje.value = formatError(error, 'No fue posible activar TOTP.')
  } finally {
    enviando.value = false
  }
}

async function handleContinuarDespuesDeCodigos(): Promise<void> {
  if (!codigosGuardados.value || enviando.value) return
  errorMensaje.value = null
  errorContinuar.value = null
  enviando.value = true
  let perfilCargado = null
  try {
    perfilCargado = await authStore.cargarPerfil()
  } catch (error) {
    errorContinuar.value = formatError(
      error,
      'No fue posible actualizar tu perfil. Reintenta antes de continuar.',
    )
    errorMensaje.value = errorContinuar.value
    return
  } finally {
    enviando.value = false
  }

  if (!perfilCargado && !authStore.requiereCambioPassword) {
    errorContinuar.value = 'No se pudo confirmar tu sesión activa. Reintenta o vuelve a iniciar sesión.'
    errorMensaje.value = errorContinuar.value
    return
  }

  if (authStore.requiereCambioPassword) {
    await router.push('/cuenta')
    return
  }
  if (authStore.esAdmin) {
    await router.push('/admin/venta-directa')
    return
  }
  await router.push('/cuenta')
}
</script>

<template>
  <AppShell surface="tienda">
    <div class="mx-auto max-w-lg py-4">
      <ArmorPlate hud class="space-y-6">
        <div class="space-y-2">
          <StatusTag :variant="modoEnrolamiento ? 'amber' : 'cyan'">
            {{ modoEnrolamiento ? 'Enrolamiento obligatorio (PS-39)' : '2FA / TOTP' }}
          </StatusTag>
          <h1 class="font-display text-3xl font-black uppercase tracking-[0.04em] text-bone-canvas">
            {{
              modoEnrolamiento
                ? 'Configurar verificación TOTP'
                : 'Verificación en dos pasos'
            }}
          </h1>
          <p class="font-body text-sm text-mist-dark">
            {{
              modoEnrolamiento
                ? 'Tu cuenta administrativa requiere activar TOTP antes de acceder al sistema. Carga la clave manualmente en tu app autenticadora (sin código QR).'
                : `Confirma tu acceso con ${metodoLabel}.`
            }}
          </p>
        </div>

        <div
          v-if="errorMensaje"
          role="alert"
          class="space-y-2 border-l-4 border-alert-dark bg-void-console px-4 py-3 font-body text-sm font-semibold text-alert-dark"
        >
          <p>{{ errorMensaje }}</p>
          <BaseButton
            v-if="errorContinuar"
            data-testid="btn-reintentar-perfil"
            variant="outline"
            compact
            :loading="enviando"
            @click="handleContinuarDespuesDeCodigos"
          >
            Reintentar
          </BaseButton>
        </div>

        <!-- Mandatory TOTP Enrollment Flow (PS-39) -->
        <div v-if="modoEnrolamiento" class="space-y-5">
          <!-- Step 3: Show 10 one-time recovery codes -->
          <div v-if="codigosRecuperacion.length > 0" class="space-y-4">
            <div class="border border-amber-core/60 bg-void-console p-4 space-y-3">
              <p class="font-mono text-xs font-bold uppercase tracking-[0.12em] text-amber-core">
                Guarda tus 10 códigos de recuperación (se muestran una sola vez)
              </p>
              <ul class="grid grid-cols-2 gap-2">
                <li
                  v-for="rec in codigosRecuperacion"
                  :key="rec"
                  class="border border-cyan-signal/20 bg-midnight-chassis px-2.5 py-1.5 font-mono text-xs font-bold tabular-nums text-holo-cyan"
                >
                  {{ rec }}
                </li>
              </ul>
              <BaseButton
                variant="outline"
                compact
                @click="copiarTexto(codigosRecuperacion.join('\n'), 'codigos')"
              >
                <Check v-if="copiadoTexto === 'codigos'" class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
                <Copy v-else class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
                <span>{{ copiadoTexto === 'codigos' ? 'Copiados' : 'Copiar los 10 códigos' }}</span>
              </BaseButton>
            </div>

            <label class="flex min-h-[44px] cursor-pointer items-center gap-3">
              <input
                v-model="codigosGuardados"
                type="checkbox"
                class="h-5 w-5 shrink-0 accent-amber-core"
              />
              <span class="font-body text-sm text-bone-canvas">
                Confirmo que ya guardé mis códigos de recuperación en un lugar seguro.
              </span>
            </label>

            <BaseButton
              data-testid="btn-confirmar-codigos"
              variant="primary"
              class="w-full"
              :loading="enviando"
              :disabled="!codigosGuardados"
              @click="handleContinuarDespuesDeCodigos"
            >
              Continuar
            </BaseButton>
          </div>

          <!-- Step 1: Request manual Base32 secret -->
          <form
            v-else-if="!totpSetup"
            data-testid="form-totp-configurar"
            class="space-y-4"
            @submit.prevent="handleConfigurarTotp"
          >
            <div class="space-y-1.5">
              <label
                for="enrol-pw"
                class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
              >
                Contraseña actual
              </label>
              <input
                id="enrol-pw"
                v-model="passwordActual"
                name="password_actual"
                type="password"
                autocomplete="current-password"
                required
                minlength="8"
                maxlength="128"
                class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>

            <BaseButton type="submit" variant="primary" class="w-full" :loading="enviando">
              Generar secreto TOTP
            </BaseButton>
          </form>

          <!-- Step 2: Display manual secret + otpauth:// link (NO QR!) and activate -->
          <div v-else class="space-y-4">
            <div class="space-y-3 border border-cyan-signal/25 bg-void-console p-4">
              <div class="space-y-1">
                <p class="font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark">
                  Clave secreta Base32 (carga manual)
                </p>
                <p class="break-all font-mono text-base font-bold tracking-[0.08em] text-holo-cyan">
                  {{ totpSetup.secreto_base32 }}
                </p>
              </div>
              <div class="flex flex-wrap gap-2">
                <BaseButton
                  variant="outline"
                  compact
                  @click="copiarTexto(totpSetup.secreto_base32, 'secreto')"
                >
                  <Check v-if="copiadoTexto === 'secreto'" class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
                  <Copy v-else class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
                  <span>{{ copiadoTexto === 'secreto' ? 'Copiada' : 'Copiar clave' }}</span>
                </BaseButton>
                <a
                  v-if="otpauthUriValida"
                  :href="otpauthUriValida"
                  class="inline-flex min-h-[44px] items-center border border-holo-cyan/40 px-3 font-mono text-[11px] font-bold uppercase tracking-[0.1em] text-holo-cyan hover:border-holo-cyan focus-visible:outline-2 focus-visible:outline-holo-cyan"
                >
                  Abrir enlace otpauth://
                </a>
              </div>
              <p class="font-body text-xs text-mist-dark">
                Por seguridad no se generan códigos QR. Registra la clave manualmente o usa el enlace otpauth:// en tu aplicación autenticadora.
              </p>
            </div>

            <form
              data-testid="form-totp-activar"
              class="space-y-4"
              @submit.prevent="handleActivarTotp"
            >
              <div class="space-y-1.5">
                <label
                  for="enrol-codigo"
                  class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
                >
                  Código de 6 dígitos generado por tu app
                </label>
                <input
                  id="enrol-codigo"
                  v-model="codigoTotp"
                  name="codigo_totp"
                  type="text"
                  inputmode="numeric"
                  autocomplete="one-time-code"
                  pattern="[0-9]{6}"
                  maxlength="6"
                  required
                  placeholder="000000"
                  class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-mono text-lg font-bold tracking-[0.25em] tabular-nums text-holo-cyan focus:border-holo-cyan focus:outline-none"
                />
              </div>

              <BaseButton type="submit" variant="primary" class="w-full" :loading="enviando">
                Activar TOTP
              </BaseButton>
            </form>
          </div>
        </div>

        <!-- Standard 2FA challenge -->
        <form v-else class="space-y-4" novalidate @submit.prevent="handleSegundoFactor">
          <div class="space-y-1.5">
            <label
              for="sf-codigo"
              class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
            >
              Código de verificación (6–10 caracteres)
            </label>
            <input
              id="sf-codigo"
              v-model="codigo"
              name="codigo"
              type="text"
              autocomplete="one-time-code"
              minlength="6"
              maxlength="10"
              required
              placeholder="Ej. 123456"
              class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-mono text-lg font-bold tracking-[0.18em] tabular-nums text-holo-cyan focus:border-holo-cyan focus:outline-none"
            />
          </div>

          <div class="space-y-2 border border-amber-core/45 bg-void-console p-3.5">
            <label class="flex min-h-[44px] cursor-pointer items-center gap-3">
              <input
                v-model="recordarDispositivo"
                name="recordar_dispositivo"
                type="checkbox"
                class="h-5 w-5 shrink-0 accent-amber-core"
              />
              <span class="font-body text-sm font-semibold text-bone-canvas">
                Recordar este dispositivo
              </span>
            </label>
            <p class="flex items-start gap-2 font-body text-xs text-amber-hot">
              <ShieldAlert class="mt-0.5 h-4 w-4 shrink-0 text-amber-core" :stroke-width="2" aria-hidden="true" />
              <span>
                Desmarca esta opción si estás usando una computadora pública o compartida.
              </span>
            </p>
          </div>

          <BaseButton type="submit" variant="primary" class="w-full" :loading="enviando">
            Confirmar acceso
          </BaseButton>
        </form>

        <div class="border-t border-cyan-signal/15 pt-4">
          <BaseButton to="/login" variant="outline" compact class="min-h-[44px]">
            Regresar al acceso
          </BaseButton>
        </div>
      </ArmorPlate>
    </div>
  </AppShell>
</template>
