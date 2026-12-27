<script setup lang="ts">
import { computed } from 'vue'

export type PowerMeterVariant = 'amber' | 'cyan' | 'alert'

interface Props {
  value: number
  label: string
  variant?: PowerMeterVariant
  onBone?: boolean
}

const props = withDefaults(defineProps<Props>(), {
  variant: 'amber',
  onBone: false,
})

const clampedValue = computed(() => {
  if (!Number.isFinite(props.value)) {
    return 0
  }
  return Math.max(0, Math.min(100, Math.round(props.value)))
})

const colorClass = computed(() => {
  if (props.onBone) {
    switch (props.variant) {
      case 'cyan':
        return 'text-cyan-bone'
      case 'alert':
        return 'text-alert-bone'
      case 'amber':
      default:
        return 'text-amber-bone'
    }
  }
  switch (props.variant) {
    case 'cyan':
      return 'text-holo-cyan'
    case 'alert':
      return 'text-alert-dark'
    case 'amber':
    default:
      return 'text-amber-core'
  }
})

const trackBgClass = computed(() => (props.onBone ? 'bg-bone-well' : 'bg-void-console'))
const labelColorClass = computed(() => (props.onBone ? 'text-muted-bone' : 'text-mist-dark'))
</script>

<template>
  <div class="min-w-0 space-y-1.5">
    <div class="flex items-center justify-between gap-2 font-mono text-[11px] font-bold uppercase tracking-[0.12em]">
      <span :class="labelColorClass">{{ props.label }}</span>
      <span class="tabular-nums" :class="colorClass">{{ clampedValue }}%</span>
    </div>
    <div
      role="progressbar"
      :aria-label="props.label"
      aria-valuemin="0"
      aria-valuemax="100"
      :aria-valuenow="clampedValue"
      class="power-meter-track"
      :class="trackBgClass"
    >
      <div
        class="power-meter-fill transition-[width] duration-200"
        :class="colorClass"
        :style="{ width: `${clampedValue}%` }"
      />
    </div>
  </div>
</template>
