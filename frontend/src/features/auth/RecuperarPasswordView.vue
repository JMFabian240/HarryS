<script setup lang="ts">
import { RouterLink } from 'vue-router'
import AppShell from '@/shared/components/AppShell.vue'
import ArmorPlate from '@/shared/components/ArmorPlate.vue'
import BaseButton from '@/shared/components/BaseButton.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
</script>

<template>
  <AppShell surface="tienda">
    <div class="mx-auto max-w-md py-4">
      <ArmorPlate hud class="space-y-5">
        <div class="space-y-2">
          <StatusTag variant="neutral">Soporte de acceso</StatusTag>
          <h1 class="font-display text-3xl font-black uppercase tracking-[0.04em] text-bone-canvas">
            Recuperar contraseña
          </h1>
          <p class="font-body text-sm text-mist-dark">
            Solicita un enlace temporal para restablecer tu contraseña de forma segura.
          </p>
        </div>

        <RouterLink to="/login">
          <BaseButton variant="outline" compact>Volver al acceso</BaseButton>
        </RouterLink>
      </ArmorPlate>
    </div>
  </AppShell>
</template>
