<script setup lang="ts">
import AppShell from '@/shared/components/AppShell.vue'
import ArmorPlate from '@/shared/components/ArmorPlate.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import { useAuthStore } from '@/shared/stores/auth'

const authStore = useAuthStore()
</script>

<template>
  <AppShell surface="tienda">
    <div class="space-y-5">
      <header class="space-y-1">
        <p class="font-mono text-[11px] font-bold uppercase tracking-[0.14em] text-cyan-bone">
          Perfil y seguridad
        </p>
        <h1 class="font-display text-[28px] font-black uppercase leading-none tracking-[0.04em] text-ink-bone lg:text-[40px]">
          Mi cuenta
        </h1>
      </header>

      <ArmorPlate hud class="space-y-3">
        <div class="flex flex-wrap items-center justify-between gap-2">
          <h2 class="font-display text-2xl font-extrabold uppercase tracking-[0.04em]">
            {{ authStore.usuario?.username ?? 'Sesión activa' }}
          </h2>
          <StatusTag :variant="authStore.esAdmin ? 'amber' : 'cyan'">
            {{ authStore.usuario?.rol ?? 'CLIENTE' }}
          </StatusTag>
        </div>
        <p class="font-body text-sm text-mist-dark">
          Aquí se mostrarán tus dispositivos verificados, strikes, fiado y solicitudes ARCO.
        </p>
      </ArmorPlate>
    </div>
  </AppShell>
</template>
