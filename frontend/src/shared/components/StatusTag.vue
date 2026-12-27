<script setup lang="ts">
import { computed } from 'vue'

export type StatusTagVariant = 'amber' | 'cyan' | 'ok' | 'danger' | 'steel' | 'neutral'

interface Props {
  variant?: StatusTagVariant
  onBone?: boolean
}

const props = withDefaults(defineProps<Props>(), {
  variant: 'neutral',
  onBone: false,
})

const tagClasses = computed(() => {
  if (props.onBone) {
    switch (props.variant) {
      case 'amber':
        return 'bg-bone-note text-amber-bone border border-amber-bone/50'
      case 'cyan':
        return 'bg-bone-note text-cyan-bone border border-cyan-bone/50'
      case 'ok':
        return 'bg-bone-note text-ok-bone border border-ok-bone/50'
      case 'danger':
        return 'bg-bone-note text-alert-bone border border-alert-bone/50'
      case 'steel':
        return 'bg-naval-hull text-bone-canvas border border-naval-hull'
      case 'neutral':
      default:
        return 'bg-bone-well text-ink-bone border border-naval-hull/30'
    }
  }

  switch (props.variant) {
    case 'amber':
      return 'bg-amber-core text-void-console border border-amber-core'
    case 'cyan':
      return 'bg-naval-hull text-holo-cyan border border-holo-cyan/40'
    case 'ok':
      return 'bg-ok-dark/15 text-ok-dark border border-ok-dark/40'
    case 'danger':
      return 'bg-alert-dark/15 text-alert-dark border border-alert-dark/40'
    case 'steel':
      return 'bg-naval-hull-elevated text-bone-canvas border border-mist-dark/25'
    case 'neutral':
    default:
      return 'bg-transparent text-mist-dark border border-mist-dark/30'
  }
})
</script>

<template>
  <span
    class="inline-flex items-center px-[11px] py-[4px] font-mono text-[11px] font-bold uppercase tracking-[0.14em]"
    :class="tagClasses"
  >
    <slot />
  </span>
</template>
