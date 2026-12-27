<script setup lang="ts">
import { computed } from 'vue'

export type BaseButtonVariant =
  | 'primary'
  | 'secondary'
  | 'outline'
  | 'outline-bone'
  | 'danger-outline'
  | 'ghost'

interface Props {
  variant?: BaseButtonVariant
  compact?: boolean
  loading?: boolean
  disabled?: boolean
  type?: 'button' | 'submit' | 'reset'
}

const props = withDefaults(defineProps<Props>(), {
  variant: 'primary',
  compact: false,
  loading: false,
  disabled: false,
  type: 'button',
})

const isDisabled = computed(() => props.disabled || props.loading)

const variantClasses = computed(() => {
  switch (props.variant) {
    case 'primary':
      return 'bg-amber-core text-void-console hover:bg-amber-hot focus-visible:outline-cyan-bone'
    case 'secondary':
      return 'bg-naval-hull-elevated text-bone-canvas hover:bg-naval-hull focus-visible:outline-holo-cyan'
    case 'outline':
      return 'bg-transparent text-holo-cyan border border-holo-cyan/40 hover:border-holo-cyan hover:shadow-holo-glow focus-visible:outline-holo-cyan'
    case 'outline-bone':
      return 'bg-naval-hull/5 text-ink-bone border-[1.5px] border-naval-hull hover:bg-naval-hull/10 focus-visible:outline-cyan-bone'
    case 'danger-outline':
      return 'bg-alert-bone/8 text-alert-bone border-[1.5px] border-alert-bone hover:bg-alert-bone/15 focus-visible:outline-alert-bone'
    case 'ghost':
      return 'bg-transparent text-ink-bone hover:bg-naval-hull/8 focus-visible:outline-cyan-bone'
    default:
      return 'bg-amber-core text-void-console focus-visible:outline-cyan-bone'
  }
})

const sizeClasses = computed(() =>
  props.compact ? 'min-h-[34px] px-4 text-xs' : 'min-h-[44px] px-[22px] text-[13px]',
)
</script>

<template>
  <button
    :type="props.type"
    :disabled="isDisabled"
    :aria-busy="props.loading ? 'true' : undefined"
    class="chamfer-btn inline-flex items-center justify-center gap-2 font-body font-bold uppercase tracking-[0.1em] transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 disabled:cursor-not-allowed disabled:opacity-55"
    :class="[variantClasses, sizeClasses]"
  >
    <span
      v-if="props.loading"
      class="inline-block h-3.5 w-3.5 animate-spin border-2 border-current border-t-transparent"
      aria-hidden="true"
    />
    <slot />
  </button>
</template>
