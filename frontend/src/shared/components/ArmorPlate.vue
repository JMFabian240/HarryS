<script setup lang="ts">
interface Props {
  hud?: boolean
  as?: string
}

const props = withDefaults(defineProps<Props>(), {
  hud: false,
  as: 'section',
})
</script>

<template>
  <component
    :is="props.as"
    class="plate min-w-0 p-4 sm:p-5"
    :class="{ 'plate-hud': props.hud }"
  >
    <slot />
  </component>
</template>
