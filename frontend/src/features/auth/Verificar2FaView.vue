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
          <StatusTag variant="cyan">2FA / TOTP</StatusTag>
          <h1 class="font-display text-3xl font-black uppercase tracking-[0.04em] text-bone-canvas">
            Verificación en dos pasos
          </h1>
          <p class="font-body text-sm text-mist-dark">
            Confirma el acceso desde un dispositivo nuevo usando TOTP, OTP por correo o código de recuperación.
          </p>
        </div>

        <RouterLink to="/login">
          <BaseButton variant="outline" compact>Regresar al acceso</BaseButton>
        </RouterLink>
      </ArmorPlate>
    </div>
  </AppShell>
</template>
