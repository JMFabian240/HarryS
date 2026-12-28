<script setup lang="ts">
import { defineAsyncComponent, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { sanitizeRedirectPath } from '@/app/router'
import AppShell from '@/shared/components/AppShell.vue'
import ArmorPlate from '@/shared/components/ArmorPlate.vue'
import BaseButton from '@/shared/components/BaseButton.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import { ApiError } from '@/shared/api/client'
import { useAuthStore } from '@/shared/stores/auth'
import { iniciarSesion } from './api'

const route = useRoute()
const router = useRouter()
const authStore = useAuthStore()

const identificador = ref('')
const password = ref('')
const codigoArranque = ref('')
const mostrarArranque = ref(false)
const enviando = ref(false)
const errorMensaje = ref<string | null>(null)
const retryAfterSeconds = ref<number | null>(null)
const cuentaNoVerificada = ref(false)

const MockQuickLogin =
  import.meta.env.DEV && import.meta.env.VITE_USE_MOCKS === 'true'
    ? defineAsyncComponent(() => import('@/mocks/MockQuickLogin.vue'))
    : null

async function handleSubmit(): Promise<void> {
  if (enviando.value) return
  errorMensaje.value = null
  retryAfterSeconds.value = null
  cuentaNoVerificada.value = false

  const idTrim = identificador.value.trim()
  if (idTrim.length < 3) {
    errorMensaje.value = 'Ingresa tu usuario o correo electrónico (mínimo 3 caracteres).'
    return
  }
  if (password.value.length < 8) {
    errorMensaje.value = 'Ingresa tu contraseña (mínimo 8 caracteres).'
    return
  }

  const arranqueTrim = codigoArranque.value.trim().toUpperCase()
  if (arranqueTrim.length > 0 && arranqueTrim.length !== 12) {
    errorMensaje.value = 'El código de arranque administrativo debe tener exactamente 12 caracteres.'
    return
  }

  enviando.value = true
  try {
    const res = await iniciarSesion({
      identificador: idTrim,
      password: password.value,
      ...(arranqueTrim ? { codigo_arranque: arranqueTrim } : {}),
    })

    if (res.enrolar_totp) {
      authStore.establecerUsuario(res.usuario ?? null, {
        requiereTotp: true,
        requiereCambioPassword: false,
      })
      await router.push({ path: '/verificar-2fa', query: { modo: 'enrolar' } })
      return
    }

    if (res.requiere_segundo_factor) {
      authStore.limpiarSesion()
      const redirect = sanitizeRedirectPath(route.query.redirect)
      await router.push({
        path: '/verificar-2fa',
        query: {
          ...(res.metodo ? { metodo: res.metodo } : {}),
          ...(redirect !== '/' ? { redirect } : {}),
        },
      })
      return
    }

    authStore.establecerUsuario(res.usuario ?? null, {
      requiereCambioPassword: res.requiere_cambio_password,
      requiereTotp: false,
    })

    if (res.requiere_cambio_password) {
      await router.push('/cuenta')
      return
    }

    await router.push(sanitizeRedirectPath(route.query.redirect))
  } catch (error) {
    if (error instanceof ApiError) {
      errorMensaje.value = error.message
      if (error.status === 403 && error.code === 'CUENTA_NO_VERIFICADA') {
        cuentaNoVerificada.value = true
      }
      if (error.status === 429 && error.retryAfterSeconds !== null) {
        retryAfterSeconds.value = error.retryAfterSeconds
      }
    } else {
      errorMensaje.value = 'No fue posible iniciar sesión. Intenta nuevamente.'
    }
  } finally {
    enviando.value = false
  }
}
function toggleArranque(): void {
  mostrarArranque.value = !mostrarArranque.value
  if (!mostrarArranque.value) {
    codigoArranque.value = ''
  }
}
</script>

<template>
  <AppShell surface="tienda">
    <div class="mx-auto max-w-md py-4">
      <ArmorPlate hud class="space-y-6">
        <div class="space-y-2">
          <StatusTag variant="cyan">Acceso seguro</StatusTag>
          <h1 class="font-display text-3xl font-black uppercase tracking-[0.04em] text-bone-canvas">
            Iniciar sesión
          </h1>
          <p class="font-body text-sm text-mist-dark">
            Ingresa con tu usuario o correo electrónico para gestionar tu cuenta.
          </p>
        </div>

        <div
          v-if="errorMensaje"
          role="alert"
          class="space-y-2 border-l-4 border-alert-dark bg-void-console px-4 py-3 text-alert-dark"
        >
          <p class="font-body text-sm font-semibold">{{ errorMensaje }}</p>
          <p v-if="retryAfterSeconds !== null" class="font-mono text-xs text-amber-core">
            Espera {{ retryAfterSeconds }} segundos antes de volver a intentarlo.
          </p>
          <p v-if="cuentaNoVerificada" class="pt-1">
            <RouterLink
              to="/registro"
              class="inline-flex min-h-[44px] items-center font-mono text-xs font-bold uppercase tracking-[0.1em] text-holo-cyan underline underline-offset-4 hover:text-amber-core focus-visible:outline-2 focus-visible:outline-holo-cyan"
            >
              Verificar mi correo en Registro
            </RouterLink>
          </p>
        </div>

        <form class="space-y-4" novalidate @submit.prevent="handleSubmit">
          <div class="space-y-1.5">
            <label
              for="login-identificador"
              class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
            >
              Usuario o correo
            </label>
            <input
              id="login-identificador"
              v-model="identificador"
              name="identificador"
              type="text"
              autocomplete="username"
              required
              minlength="3"
              maxlength="160"
              placeholder="usuario o correo@ejemplo.edu.mx"
              class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-body text-sm text-bone-canvas placeholder:text-mist-dark/70 focus:border-holo-cyan focus:outline-none"
            />
          </div>

          <div class="space-y-1.5">
            <label
              for="login-password"
              class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
            >
              Contraseña
            </label>
            <input
              id="login-password"
              v-model="password"
              name="password"
              type="password"
              autocomplete="current-password"
              required
              minlength="8"
              maxlength="128"
              placeholder="••••••••"
              class="min-h-[44px] w-full border-b border-holo-cyan/40 bg-void-console/70 px-3 font-body text-sm text-bone-canvas placeholder:text-mist-dark/70 focus:border-holo-cyan focus:outline-none"
            />
          </div>

          <div class="border-t border-cyan-signal/15 pt-3">
            <button
              type="button"
              class="inline-flex min-h-[44px] items-center font-mono text-[11px] font-bold uppercase tracking-[0.1em] text-cyan-signal hover:text-holo-cyan focus-visible:outline-2 focus-visible:outline-holo-cyan"
              :aria-expanded="mostrarArranque ? 'true' : 'false'"
              @click="toggleArranque"
            >
              {{ mostrarArranque ? 'Ocultar código de arranque' : '¿Tienes código de arranque admin?' }}
            </button>

            <div v-show="mostrarArranque" class="mt-2 space-y-1.5">
              <label
                for="login-codigo-arranque"
                class="block font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-mist-dark"
              >
                Código de arranque (opcional, 12 caracteres)
              </label>
              <input
                id="login-codigo-arranque"
                v-model="codigoArranque"
                name="codigo_arranque"
                type="text"
                autocomplete="one-time-code"
                maxlength="12"
                placeholder="Solo primer acceso admin"
                class="min-h-[44px] w-full border-b border-amber-core/50 bg-void-console/70 px-3 font-mono text-sm uppercase tracking-[0.1em] text-bone-canvas placeholder:font-body placeholder:normal-case placeholder:tracking-normal placeholder:text-mist-dark/70 focus:border-amber-core focus:outline-none"
              />
            </div>
          </div>

          <BaseButton type="submit" variant="primary" class="w-full" :loading="enviando">
            Entrar
          </BaseButton>
        </form>

        <component :is="MockQuickLogin" v-if="MockQuickLogin" :disabled="enviando" />

        <div class="flex flex-wrap gap-3 border-t border-cyan-signal/15 pt-4">
          <BaseButton to="/registro" variant="outline" compact class="min-h-[44px]">
            Crear cuenta
          </BaseButton>
          <BaseButton to="/recuperar-password" variant="outline" compact class="min-h-[44px]">
            Recuperar contraseña
          </BaseButton>
        </div>
      </ArmorPlate>
    </div>
  </AppShell>
</template>
