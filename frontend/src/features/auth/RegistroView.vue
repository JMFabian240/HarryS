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
          <StatusTag variant="amber">Registro universitario</StatusTag>
          <h1 class="font-display text-3xl font-black uppercase tracking-[0.04em] text-bone-canvas">
            Crear cuenta
          </h1>
          <p class="font-body text-sm text-mist-dark">
            El alta requiere verificación mediante código OTP enviado a tu correo electrónico.
          </p>
        </div>

        <RouterLink to="/login">
          <BaseButton variant="outline" compact>Volver a iniciar sesión</BaseButton>
        </RouterLink>
      </ArmorPlate>
    </div>
  </AppShell>
</template>
