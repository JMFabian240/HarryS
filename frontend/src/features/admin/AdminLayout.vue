<script setup lang="ts">
import { RouterView } from 'vue-router'
import AppShell from '@/shared/components/AppShell.vue'
</script>

<template>
  <AppShell surface="admin">
    <RouterView />
  </AppShell>
</template>
