<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink, type RouteLocationRaw } from 'vue-router'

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
  to?: RouteLocationRaw
  onBone?: boolean
}

const props = withDefaults(defineProps<Props>(), {
  variant: 'primary',
  compact: false,
  loading: false,
  disabled: false,
  type: 'button',
  to: undefined,
  onBone: false,
})

const isDisabled = computed(() => props.disabled || props.loading)

const focusRingClass = computed(() => {
  switch (props.variant) {
    case 'danger-outline':
      return props.onBone ? 'focus-visible:outline-alert-bone' : 'focus-visible:outline-holo-cyan'
    case 'outline-bone':
    case 'ghost':
      return 'focus-visible:outline-cyan-bone'
    case 'outline':
    case 'secondary':
      return 'focus-visible:outline-holo-cyan'
    case 'primary':
    default:
      return props.onBone ? 'focus-visible:outline-cyan-bone' : 'focus-visible:outline-holo-cyan'
  }
})

const surfaceClasses = computed(() => {
  switch (props.variant) {
    case 'primary':
      return 'bg-amber-core text-void-console group-hover:bg-amber-hot'
    case 'secondary':
      return 'bg-naval-hull-elevated text-bone-canvas group-hover:bg-naval-hull'
    case 'outline':
      return 'bg-transparent text-holo-cyan border border-holo-cyan/40 group-hover:border-holo-cyan'
    case 'outline-bone':
      return 'bg-naval-hull/5 text-ink-bone border-[1.5px] border-naval-hull group-hover:bg-naval-hull/10'
    case 'danger-outline':
      return props.onBone
        ? 'bg-alert-bone/8 text-alert-bone border-[1.5px] border-alert-bone group-hover:bg-alert-bone/15'
        : 'bg-void-console text-alert-dark border-[1.5px] border-alert-dark/60 group-hover:border-alert-dark'
    case 'ghost':
      return 'bg-transparent text-ink-bone group-hover:bg-naval-hull/8'
    default:
      return 'bg-amber-core text-void-console'
  }
})

const wrapperTextColor = computed(() => {
  switch (props.variant) {
    case 'danger-outline':
      return props.onBone ? 'text-alert-bone' : 'text-alert-dark'
    case 'outline':
      return 'text-holo-cyan'
    case 'outline-bone':
    case 'ghost':
      return 'text-ink-bone'
    case 'secondary':
      return 'text-bone-canvas'
    case 'primary':
    default:
      return 'text-void-console'
  }
})

const hoverGlowClass = computed(() =>
  props.variant === 'outline' ? 'hover:shadow-holo-glow' : '',
)

const sizeClasses = computed(() =>
  props.compact ? 'min-h-[34px] px-4 text-xs' : 'min-h-[44px] px-[22px] text-[13px]',
)
</script>

<template>
  <RouterLink
    v-if="props.to !== undefined"
    :to="props.to"
    class="group relative inline-flex items-center justify-center font-body font-bold uppercase tracking-[0.1em] transition-shadow focus-visible:outline-2 focus-visible:outline-offset-2"
    :class="[focusRingClass, hoverGlowClass, wrapperTextColor, sizeClasses]"
  >
    <span
      class="chamfer-btn pointer-events-none absolute inset-0 transition-colors"
      :class="surfaceClasses"
      aria-hidden="true"
    />
    <span class="relative z-10 inline-flex items-center justify-center gap-2">
      <slot />
    </span>
  </RouterLink>

  <button
    v-else
    :type="props.type"
    :disabled="isDisabled"
    :aria-busy="props.loading ? 'true' : undefined"
    class="group relative inline-flex items-center justify-center font-body font-bold uppercase tracking-[0.1em] transition-shadow focus-visible:outline-2 focus-visible:outline-offset-2 disabled:cursor-not-allowed disabled:opacity-55"
    :class="[focusRingClass, hoverGlowClass, wrapperTextColor, sizeClasses]"
  >
    <span
      class="chamfer-btn pointer-events-none absolute inset-0 transition-colors"
      :class="surfaceClasses"
      aria-hidden="true"
    />
    <span class="relative z-10 inline-flex items-center justify-center gap-2">
      <span
        v-if="props.loading"
        class="inline-block h-3.5 w-3.5 animate-spin border-2 border-current border-t-transparent"
        aria-hidden="true"
      />
      <slot />
    </span>
  </button>
</template>
