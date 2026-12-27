<script setup lang="ts">
import AppShell from '@/shared/components/AppShell.vue'
import ArmorPlate from '@/shared/components/ArmorPlate.vue'
import BaseButton from '@/shared/components/BaseButton.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
</script>

<template>
  <AppShell surface="tienda">
    <div class="mx-auto max-w-md py-6">
      <ArmorPlate hud class="space-y-5">
        <div class="space-y-2">
          <StatusTag variant="amber">404</StatusTag>
          <h1 class="font-display text-3xl font-black uppercase tracking-[0.04em] text-bone-canvas">
            Página no encontrada
          </h1>
          <p class="font-body text-sm text-mist-dark">
            La ruta solicitada no existe o ya no está disponible en Harry´S.
          </p>
        </div>

        <BaseButton to="/" variant="primary">Volver al catálogo</BaseButton>
      </ArmorPlate>
    </div>
  </AppShell>
</template>
