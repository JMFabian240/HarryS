<script setup lang="ts">
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import BaseButton from '@/shared/components/BaseButton.vue'
import { ApiError } from '@/shared/api/client'
import { useAuthStore } from '@/shared/stores/auth'
import { iniciarSesion } from '@/features/auth/api'

const props = withDefaults(
  defineProps<{
    disabled?: boolean
  }>(),
  { disabled: false },
)

const router = useRouter()
const authStore = useAuthStore()
const cargando = ref(false)
const errorLocal = ref<string | null>(null)

async function entrarComo(rol: 'ADMIN' | 'CLIENTE'): Promise<void> {
  if (props.disabled || cargando.value) return
  cargando.value = true
  errorLocal.value = null
  try {
    const identificador = rol === 'ADMIN' ? 'admin' : 'maria.gomez'
    const password = rol === 'ADMIN' ? 'AdminMock2026!' : 'ClienteMock2026!'
    const res = await iniciarSesion({ identificador, password })
    authStore.establecerUsuario(res.usuario ?? null, {
      requiereCambioPassword: res.requiere_cambio_password,
      requiereTotp: false,
    })
    await router.push(rol === 'ADMIN' ? '/admin/venta-directa' : '/cuenta')
  } catch (error) {
    errorLocal.value =
      error instanceof ApiError
        ? error.message
        : 'No fue posible iniciar sesión en modo mock.'
  } finally {
    cargando.value = false
  }
}
</script>

<template>
  <div class="space-y-2 border-t border-amber-core/30 pt-4">
    <p class="font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-amber-core">
      Acceso rápido (solo mock dev)
    </p>
    <p v-if="errorLocal" role="alert" class="font-body text-xs text-alert-dark">
      {{ errorLocal }}
    </p>
    <div class="grid gap-2 sm:grid-cols-2">
      <BaseButton
        type="button"
        variant="outline"
        compact
        class="min-h-[44px] w-full"
        :disabled="props.disabled || cargando"
        @click="entrarComo('ADMIN')"
      >
        Entrar como Admin (mock)
      </BaseButton>
      <BaseButton
        type="button"
        variant="outline"
        compact
        class="min-h-[44px] w-full"
        :disabled="props.disabled || cargando"
        @click="entrarComo('CLIENTE')"
      >
        Entrar como Cliente (mock)
      </BaseButton>
    </div>
  </div>
</template>
