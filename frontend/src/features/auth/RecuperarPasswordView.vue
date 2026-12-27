<script setup lang="ts">
import { ref } from 'vue'
import AppShell from '@/shared/components/AppShell.vue'
import ArmorPlate from '@/shared/components/ArmorPlate.vue'
import BaseButton from '@/shared/components/BaseButton.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import { ApiError } from '@/shared/api/client'
import { useAuthStore } from '@/shared/stores/auth'
import { restablecerPassword, solicitarRecuperacionPassword } from './api'

const authStore = useAuthStore()

const EMAIL_REGEX = /^\S+@\S+\.\S+$/

const email = ref('')
const token = ref('')
const passwordNueva = ref('')

const pasoRestablecer = ref(false)
const completado = ref(false)
const enviando = ref(false)
const errorMensaje = ref<string | null>(null)
const infoMensaje = ref<string | null>(null)

async function handleSolicitar(): Promise<void> {
  if (enviando.value) return
  errorMensaje.value = null
  infoMensaje.value = null

  const emailTrim = email.value.trim()
  if (!EMAIL_REGEX.test(emailTrim)) {
    errorMensaje.value = 'Ingresa un correo electrónico válido.'
    return
  }

  enviando.value = true
  try {
    const res = await solicitarRecuperacionPassword({
      email: emailTrim,
    })
    infoMensaje.value = res.message
    pasoRestablecer.value = true
  } catch (error) {
    if (error instanceof ApiError && error.status === 429 && error.retryAfterSeconds !== null) {
      errorMensaje.value = `${error.message} Espera ${error.retryAfterSeconds} segundos.`
    } else {
      errorMensaje.value =
        error instanceof Error ? error.message : 'No fue posible procesar la solicitud.'
    }
  } finally {
    enviando.value = false
  }
}

async function handleRestablecer(): Promise<void> {
  if (enviando.value) return
  errorMensaje.value = null
  infoMensaje.value = null

  const tokenTrim = token.value.trim()
  if (!tokenTrim) {
    errorMensaje.value = 'Ingresa el token de recuperación.'
    return
  }
  if (tokenTrim.length < 16) {
    errorMensaje.value = 'El token de recuperación debe tener al menos 16 caracteres.'
    return
  }
  if (passwordNueva.value.length < 8) {
    errorMensaje.value = 'La nueva contraseña debe tener al menos 8 caracteres.'
    return
  }

  enviando.value = true
  try {
    const res = await restablecerPassword({
      token: tokenTrim,
      password_nueva: passwordNueva.value,
    })
    authStore.limpiarSesion()
    token.value = ''
    passwordNueva.value = ''
    infoMensaje.value = res.message
    completado.value = true
  } catch (error) {
    if (error instanceof ApiError && error.status === 429 && error.retryAfterSeconds !== null) {
      errorMensaje.value = `${error.message} Espera ${error.retryAfterSeconds} segundos.`
    } else {
      errorMensaje.value =
        error instanceof Error ? error.message : 'No fue posible restablecer la contraseña.'
    }
  } finally {
    enviando.value = false
  }
}
</script>

<template>
  <AppShell surface="tienda">
    <div class="mx-auto max-w-md py-4">
      <ArmorPlate hud class="space-y-6">
        <div class="space-y-2">
          <StatusTag variant="neutral">Soporte de acceso</StatusTag>
          <h1 class="font-display text-3xl font-black uppercase tracking-[0.04em] text-bone-canvas">
            Recuperar contraseña
          </h1>
          <p class="font-body text-sm text-mist-dark">
            Solicita un token temporal y define una nueva contraseña para recuperar el acceso a tu cuenta.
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

        <div v-if="completado" class="space-y-4">
          <p class="font-body text-sm text-bone-canvas">
            Tus sesiones previas fueron revocadas por seguridad. Inicia sesión con tu nueva contraseña.
          </p>
          <BaseButton to="/login" variant="primary">Ir a iniciar sesión</BaseButton>
        </div>

        <div v-else class="space-y-6">
          <form
            data-testid="form-recuperar"
            class="space-y-4"
            novalidate
            @submit.prevent="handleSolicitar"
          >
            <div class="space-y-1.5">
              <label
                for="rec-email"
                class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
              >
                Correo electrónico
              </label>
              <input
                id="rec-email"
                v-model="email"
                name="email"
                type="email"
                autocomplete="email"
                required
                maxlength="160"
                class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>

            <BaseButton type="submit" variant="primary" class="w-full" :loading="enviando">
              Solicitar recuperación
            </BaseButton>
          </form>

          <form
            v-if="pasoRestablecer"
            data-testid="form-restablecer"
            class="space-y-4 border-t border-cyan-signal/15 pt-5"
            novalidate
            @submit.prevent="handleRestablecer"
          >
            <p class="font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-holo-cyan">
              Paso 2: Restablecer con token
            </p>
            <div class="space-y-1.5">
              <label
                for="rec-token"
                class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
              >
                Token de recuperación
              </label>
              <input
                id="rec-token"
                v-model="token"
                name="token"
                type="text"
                autocomplete="one-time-code"
                required
                minlength="16"
                maxlength="128"
                class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-mono text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>

            <div class="space-y-1.5">
              <label
                for="rec-password-nueva"
                class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
              >
                Nueva contraseña (mínimo 8 caracteres)
              </label>
              <input
                id="rec-password-nueva"
                v-model="passwordNueva"
                name="password_nueva"
                type="password"
                autocomplete="new-password"
                required
                minlength="8"
                maxlength="128"
                class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>

            <BaseButton type="submit" variant="secondary" class="w-full" :loading="enviando">
              Guardar nueva contraseña
            </BaseButton>
          </form>

          <button
            v-else
            type="button"
            class="min-h-[44px] font-mono text-[11px] font-bold uppercase tracking-[0.1em] text-holo-cyan underline underline-offset-4 hover:text-amber-core focus-visible:outline-2 focus-visible:outline-holo-cyan"
            @click="pasoRestablecer = true"
          >
            Ya tengo un token de recuperación
          </button>
        </div>

        <div class="border-t border-cyan-signal/15 pt-4">
          <BaseButton to="/login" variant="outline" compact class="min-h-[44px]">
            Volver al acceso
          </BaseButton>
        </div>
      </ArmorPlate>
    </div>
  </AppShell>
</template>
