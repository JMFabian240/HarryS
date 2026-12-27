<script setup lang="ts">
import ArmorPlate from '@/shared/components/ArmorPlate.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
</script>

<template>
  <div class="space-y-5">
    <header class="space-y-1">
      <p class="font-mono text-[11px] font-bold uppercase tracking-[0.14em] text-cyan-bone">
        Consola administrativa · E1
      </p>
      <h1 class="font-display text-[28px] font-black uppercase leading-none tracking-[0.04em] text-ink-bone lg:text-[40px]">
        Venta directa
      </h1>
    </header>
    <ArmorPlate hud class="space-y-3">
      <StatusTag variant="amber">Operación presencial</StatusTag>
      <p class="font-body text-sm text-mist-dark">
        Cobro rápido de mostrador con descuento atómico de stock e idempotencia.
      </p>
    </ArmorPlate>
  </div>
</template>
