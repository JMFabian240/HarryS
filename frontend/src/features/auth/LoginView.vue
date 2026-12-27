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
          <StatusTag variant="cyan">Acceso seguro</StatusTag>
          <h1 class="font-display text-3xl font-black uppercase tracking-[0.04em] text-bone-canvas">
            Iniciar sesión
          </h1>
          <p class="font-body text-sm text-mist-dark">
            Ingresa con tu usuario o correo universitario para consultar tus órdenes y cuenta.
          </p>
        </div>

        <p class="border-l-2 border-holo-cyan pl-3 font-mono text-xs text-mist-dark">
          Formulario de autenticación disponible en la unidad de Auth E1.
        </p>

        <div class="flex flex-wrap gap-3">
          <RouterLink to="/registro">
            <BaseButton variant="primary" compact>Crear cuenta</BaseButton>
          </RouterLink>
          <RouterLink to="/recuperar-password">
            <BaseButton variant="outline" compact>Recuperar contraseña</BaseButton>
          </RouterLink>
        </div>
      </ArmorPlate>
    </div>
  </AppShell>
</template>
