<script setup lang="ts">
import { computed, useId } from 'vue'
import { Search, X } from 'lucide-vue-next'

interface Props {
  modelValue: string
  placeholder?: string
  label?: string
  onBone?: boolean
  id?: string
}

const props = withDefaults(defineProps<Props>(), {
  placeholder: 'Buscar...',
  label: 'Buscar',
  onBone: true,
  id: undefined,
})

const emit = defineEmits<{
  'update:modelValue': [value: string]
  clear: []
}>()

const generatedId = useId()
const inputId = computed(() => props.id ?? `search-${generatedId}`)

function onInput(event: Event): void {
  const target = event.target as HTMLInputElement
  emit('update:modelValue', target.value)
}

function clearValue(): void {
  emit('update:modelValue', '')
  emit('clear')
}

const containerClasses = computed(() =>
  props.onBone
    ? 'bg-naval-hull/6 border-b-2 border-naval-hull text-ink-bone focus-within:border-cyan-bone'
    : 'bg-transparent border-b border-holo-cyan/35 text-bone-canvas focus-within:border-holo-cyan',
)

const iconClasses = computed(() => (props.onBone ? 'text-cyan-bone' : 'text-holo-cyan'))

const inputClasses = computed(() =>
  props.onBone
    ? 'text-ink-bone placeholder:text-muted-bone'
    : 'text-bone-canvas placeholder:text-mist-dark',
)

const clearBtnClasses = computed(() =>
  props.onBone
    ? 'text-ink-bone hover:text-alert-bone focus-visible:outline-cyan-bone'
    : 'text-mist-dark hover:text-holo-cyan focus-visible:outline-holo-cyan',
)
</script>

<template>
  <div class="min-w-0">
    <label :for="inputId" class="sr-only">{{ props.label }}</label>
    <div
      class="flex h-[44px] w-full items-center gap-2 px-3 transition-colors"
      :class="containerClasses"
    >
      <Search class="h-5 w-5 shrink-0" :class="iconClasses" :stroke-width="2" aria-hidden="true" />
      <input
        :id="inputId"
        type="search"
        :value="props.modelValue"
        :placeholder="props.placeholder"
        class="h-full min-w-0 flex-1 bg-transparent font-body text-sm outline-none"
        :class="inputClasses"
        @input="onInput"
      />
      <button
        v-if="props.modelValue.length > 0"
        type="button"
        class="inline-flex h-8 w-8 shrink-0 items-center justify-center focus-visible:outline-2 focus-visible:outline-offset-1"
        :class="clearBtnClasses"
        aria-label="Limpiar búsqueda"
        @click="clearValue"
      >
        <X class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
      </button>
    </div>
  </div>
</template>
