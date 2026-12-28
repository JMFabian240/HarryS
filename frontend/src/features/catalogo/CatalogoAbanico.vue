<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { ChevronLeft, ChevronRight, Package } from 'lucide-vue-next'
import StatusTag from '@/shared/components/StatusTag.vue'
import type { ProductoPublico } from '@/shared/api/types'
import { formatMxnFromCentavos } from '@/shared/utils/money'

const props = defineProps<{
  productos: ProductoPublico[]
}>()

const VISIBLE_PER_SIDE = 2
const WHEEL_THRESHOLD = 42
const WHEEL_COOLDOWN_MS = 220
const SWIPE_THRESHOLD_PX = 40

const activeIndex = ref(0)
const isCompact = ref(false)
const imageErrors = ref<Record<number, boolean>>({})
const prevOffsets = new Map<number, number>()
const noTransitionIds = ref<Set<number>>(new Set())

let wheelAccum = 0
let lastWheelStepAt = 0
let pointerStartX: number | null = null
let dragMoved = false
let mediaQuery: MediaQueryList | null = null

function updateCompact(): void {
  if (typeof window === 'undefined' || !window.matchMedia) return
  isCompact.value = window.matchMedia('(max-width: 639px)').matches
}

function getStockTotalLibre(producto: ProductoPublico): number {
  return producto.stock_regular_libre + (producto.remate?.stock_remate_libre ?? 0)
}

function hasActiveRemate(producto: ProductoPublico): boolean {
  return Boolean(producto.remate && producto.remate.stock_remate_libre > 0)
}

function formatPromoLabel(producto: ProductoPublico): string | null {
  const remate = producto.remate
  if (!remate || remate.stock_remate_libre <= 0 || !remate.promo_tipo) {
    return null
  }
  if (remate.promo_tipo === 'NX1' && remate.promo_cantidad) {
    return `${remate.promo_cantidad}x1`
  }
  if (
    remate.promo_tipo === 'N_POR_PRECIO' &&
    remate.promo_cantidad &&
    remate.promo_precio_total_centavos !== null &&
    remate.promo_precio_total_centavos !== undefined
  ) {
    return `${remate.promo_cantidad} por ${formatMxnFromCentavos(remate.promo_precio_total_centavos)}`
  }
  return null
}

function computeOffset(index: number, center: number, total: number): number {
  if (total <= 1) return 0
  let offset = (((index - center) % total) + total) % total
  if (offset > total / 2) {
    offset -= total
  }
  return offset
}

const geo = computed(() =>
  isCompact.value
    ? { spread: 88, drop: 9, angle: 11, visible: VISIBLE_PER_SIDE }
    : { spread: 162, drop: 15, angle: 11, visible: VISIBLE_PER_SIDE },
)

const activeProducto = computed<ProductoPublico | null>(() => {
  const list = props.productos
  if (list.length === 0) return null
  const safeIndex = ((activeIndex.value % list.length) + list.length) % list.length
  return list[safeIndex] ?? null
})

function syncWrapTransitions(newCenter: number): void {
  const list = props.productos
  const total = list.length
  const jumping = new Set<number>()

  list.forEach((producto, i) => {
    const nextOffset = computeOffset(i, newCenter, total)
    const prevOffset = prevOffsets.get(producto.id)
    if (prevOffset !== undefined && Math.abs(nextOffset - prevOffset) > geo.value.visible + 1) {
      jumping.add(producto.id)
    }
    prevOffsets.set(producto.id, nextOffset)
  })

  noTransitionIds.value = jumping
}

function selectIndex(index: number): void {
  const total = props.productos.length
  if (total <= 1) return
  const normalized = ((index % total) + total) % total
  if (normalized === activeIndex.value) return
  syncWrapTransitions(normalized)
  activeIndex.value = normalized
}

function step(delta: number): void {
  selectIndex(activeIndex.value + delta)
}

function handleCardClick(index: number): void {
  if (dragMoved) {
    dragMoved = false
    return
  }
  if (index !== activeIndex.value) {
    selectIndex(index)
  }
}

function handleKeydown(event: KeyboardEvent): void {
  if (event.key === 'ArrowLeft') {
    event.preventDefault()
    step(-1)
  } else if (event.key === 'ArrowRight') {
    event.preventDefault()
    step(1)
  } else if (event.key === 'Home') {
    event.preventDefault()
    selectIndex(0)
  } else if (event.key === 'End') {
    event.preventDefault()
    selectIndex(props.productos.length - 1)
  }
}

function handleWheel(event: WheelEvent): void {
  if (props.productos.length <= 1) return
  const primaryDelta = Math.abs(event.deltaX) > Math.abs(event.deltaY) ? event.deltaX : event.deltaY
  if (primaryDelta === 0) return

  event.preventDefault()
  const now = Date.now()
  if (now - lastWheelStepAt < WHEEL_COOLDOWN_MS) {
    return
  }

  wheelAccum += primaryDelta
  if (Math.abs(wheelAccum) >= WHEEL_THRESHOLD) {
    step(wheelAccum > 0 ? 1 : -1)
    wheelAccum = 0
    lastWheelStepAt = now
  }
}

function handlePointerDown(event: PointerEvent): void {
  if (props.productos.length <= 1) return
  pointerStartX = event.clientX
  dragMoved = false
}

function handlePointerUp(event: PointerEvent): void {
  if (pointerStartX === null) return
  const dx = event.clientX - pointerStartX
  pointerStartX = null
  if (Math.abs(dx) >= SWIPE_THRESHOLD_PX) {
    dragMoved = true
    step(dx < 0 ? 1 : -1)
  }
}

function handlePointerCancel(): void {
  pointerStartX = null
  dragMoved = false
}

function cardStyle(producto: ProductoPublico, index: number): Record<string, string> {
  const total = props.productos.length
  const o = computeOffset(index, activeIndex.value, total)
  const a = Math.abs(o)
  const hidden = a > geo.value.visible
  const scale = Math.max(0.68, 1 - a * 0.13)
  const brightness = Math.max(0.5, 1 - a * 0.2)
  const saturate = Math.max(0.45, 1 - a * 0.24)
  const isJumping = noTransitionIds.value.has(producto.id)

  return {
    zIndex: String(20 - a),
    transform: `translateX(${o * geo.value.spread}px) translateY(${o * o * geo.value.drop}px) rotate(${o * geo.value.angle}deg) scale(${scale})`,
    filter: o === 0 ? '' : `brightness(${brightness}) saturate(${saturate})`,
    opacity: hidden ? '0' : String(Math.max(0.6, 1 - a * 0.1)),
    transition: isJumping ? 'none' : '',
  }
}

function isCenter(index: number): boolean {
  return computeOffset(index, activeIndex.value, props.productos.length) === 0
}

function isOut(index: number): boolean {
  return Math.abs(computeOffset(index, activeIndex.value, props.productos.length)) > geo.value.visible
}

function markImageError(productoId: number): void {
  imageErrors.value = { ...imageErrors.value, [productoId]: true }
}

watch(
  () => props.productos.map((p) => p.id).join(','),
  () => {
    const total = props.productos.length
    prevOffsets.clear()
    noTransitionIds.value = new Set()
    const initialCenter = total >= 3 ? Math.floor(total / 2) : 0
    activeIndex.value = initialCenter
    props.productos.forEach((p, i) => {
      prevOffsets.set(p.id, computeOffset(i, initialCenter, total))
    })
  },
  { immediate: true },
)

onMounted(() => {
  if (typeof window !== 'undefined' && window.matchMedia) {
    mediaQuery = window.matchMedia('(max-width: 639px)')
    isCompact.value = mediaQuery.matches
    mediaQuery.addEventListener('change', updateCompact)
  }
})

onBeforeUnmount(() => {
  mediaQuery?.removeEventListener('change', updateCompact)
})
</script>

<template>
  <section aria-label="Productos del catálogo" class="space-y-4">
    <div class="fan-shell relative">
      <button
        v-if="productos.length > 1"
        type="button"
        class="fan-nav fan-nav-prev"
        aria-label="Producto anterior"
        @click="step(-1)"
      >
        <ChevronLeft class="h-5 w-5" :stroke-width="2.2" aria-hidden="true" />
      </button>

      <div
        class="fan"
        :class="{ sm: isCompact }"
        role="listbox"
        aria-label="Catálogo de productos en abanico"
        tabindex="0"
        @keydown="handleKeydown"
        @wheel="handleWheel"
        @pointerdown="handlePointerDown"
        @pointerup="handlePointerUp"
        @pointercancel="handlePointerCancel"
      >
        <button
          v-for="(producto, index) in productos"
          :key="producto.id"
          type="button"
          role="option"
          class="fan-card"
          :class="{
            center: isCenter(index),
            out: isOut(index),
            soldout: getStockTotalLibre(producto) <= 0,
            noimg: !producto.imagen_url || imageErrors[producto.id],
          }"
          :style="cardStyle(producto, index)"
          :aria-selected="isCenter(index)"
          :aria-label="`${producto.nombre}, ${formatMxnFromCentavos(hasActiveRemate(producto) && producto.remate ? producto.remate.precio_remate_centavos : producto.precio_centavos)}${getStockTotalLibre(producto) <= 0 ? ', agotado' : ''}`"
          :tabindex="isCenter(index) ? 0 : -1"
          :data-product-id="producto.id"
          @click="handleCardClick(index)"
        >
          <img
            v-if="producto.imagen_url && !imageErrors[producto.id]"
            :src="producto.imagen_url"
            :alt="producto.nombre"
            draggable="false"
            @error="markImageError(producto.id)"
          />
          <div class="ph">
            <Package class="ph-ico" :stroke-width="1.8" aria-hidden="true" />
            <span class="ph-sku">SKU-{{ producto.id }}</span>
            <b class="ph-name">{{ producto.nombre }}</b>
            <span class="ph-price">
              {{ formatMxnFromCentavos(producto.precio_centavos) }}
            </span>
            <span
              v-if="hasActiveRemate(producto) && producto.remate"
              class="ph-remate"
            >
              Remate {{ formatMxnFromCentavos(producto.remate.precio_remate_centavos) }}
            </span>
            <span v-if="formatPromoLabel(producto)" class="ph-promo">
              {{ formatPromoLabel(producto) }}
            </span>
          </div>

          <span v-if="getStockTotalLibre(producto) <= 0" class="cta soldout-label">
            Agotado
          </span>
          <span v-else-if="hasActiveRemate(producto)" class="cta remate-label">
            Remate · {{ formatPromoLabel(producto) ?? formatMxnFromCentavos(producto.remate!.precio_remate_centavos) }}
          </span>
          <span v-else class="cta">
            {{ formatMxnFromCentavos(producto.precio_centavos) }}
          </span>
        </button>
      </div>

      <button
        v-if="productos.length > 1"
        type="button"
        class="fan-nav fan-nav-next"
        aria-label="Siguiente producto"
        @click="step(1)"
      >
        <ChevronRight class="h-5 w-5" :stroke-width="2.2" aria-hidden="true" />
      </button>
    </div>

    <div v-if="activeProducto" class="fan-info" aria-live="polite">
      <div class="fi-main">
        <div class="flex flex-wrap items-center justify-center gap-2">
          <StatusTag :variant="hasActiveRemate(activeProducto) ? 'amber' : 'cyan'" on-bone>
            {{ hasActiveRemate(activeProducto) ? 'Remate' : 'Regular' }}
          </StatusTag>
          <StatusTag :variant="getStockTotalLibre(activeProducto) > 0 ? 'ok' : 'danger'" on-bone>
            {{
              getStockTotalLibre(activeProducto) > 0
                ? `${getStockTotalLibre(activeProducto)} disp.`
                : 'Agotado'
            }}
          </StatusTag>
        </div>

        <h2 class="fi-title">{{ activeProducto.nombre }}</h2>

        <p v-if="activeProducto.descripcion" class="fi-desc">
          {{ activeProducto.descripcion }}
        </p>

        <div class="fi-meta">
          <span class="price">{{ formatMxnFromCentavos(activeProducto.precio_centavos) }}</span>
          <span
            v-if="hasActiveRemate(activeProducto) && activeProducto.remate"
            class="remate-price"
          >
            Remate {{ formatMxnFromCentavos(activeProducto.remate.precio_remate_centavos) }}
          </span>
          <span v-if="formatPromoLabel(activeProducto)" class="promo-badge">
            {{ formatPromoLabel(activeProducto) }}
          </span>
        </div>

        <p v-if="activeProducto.elegible_puntos" class="fi-points">
          Elegible para puntos
        </p>
      </div>

      <div v-if="productos.length > 1" class="fi-dots" role="tablist" aria-label="Seleccionar producto">
        <button
          v-for="(producto, index) in productos"
          :key="producto.id"
          type="button"
          class="fi-dot"
          :class="{ on: isCenter(index) }"
          :aria-label="`Ver ${producto.nombre}`"
          :aria-current="isCenter(index) ? 'true' : undefined"
          @click="selectIndex(index)"
        />
      </div>

      <p v-if="productos.length > 1" class="fi-hint">
        Haz clic en un producto lateral, desliza o usa las flechas para girar el abanico.
      </p>
    </div>
  </section>
</template>

<style scoped>
.fan-shell {
  width: 100%;
  overflow: hidden;
}

.fan {
  --cw: 264px;
  --ch: 332px;
  --top: 16px;
  position: relative;
  height: 410px;
  width: 100%;
  overflow: hidden;
  outline: none;
  touch-action: pan-y;
  user-select: none;
}

.fan.sm {
  --cw: 158px;
  --ch: 204px;
  --top: 14px;
  height: 278px;
}

.fan::before {
  content: '';
  position: absolute;
  left: 6%;
  right: 6%;
  top: calc(var(--top) + var(--ch) - 34px);
  height: 70px;
  border-bottom: 1px solid rgba(17, 38, 59, 0.28);
  border-radius: 0 0 50% 50% / 0 0 100% 100%;
  pointer-events: none;
}

.fan:focus-visible {
  box-shadow: inset 0 0 0 1px #0e6274;
}

.fan-nav {
  position: absolute;
  top: 50%;
  z-index: 30;
  display: grid;
  height: 44px;
  width: 44px;
  transform: translateY(-60%);
  place-items: center;
  border: 1px solid rgba(17, 38, 59, 0.35);
  background: rgba(244, 240, 229, 0.92);
  color: #11263b;
  cursor: pointer;
  transition:
    background-color 0.2s,
    color 0.2s,
    border-color 0.2s;
}

.fan-nav:hover {
  border-color: #11263b;
  background: #11263b;
  color: #8ee8ff;
}

.fan-nav:focus-visible {
  outline: 2px solid #0e6274;
  outline-offset: 2px;
}

.fan-nav-prev {
  left: 8px;
}

.fan-nav-next {
  right: 8px;
}

.fan-card {
  --cut: 14px;
  position: absolute;
  left: 50%;
  top: var(--top);
  width: var(--cw);
  height: var(--ch);
  margin-left: calc(var(--cw) / -2);
  padding: 0;
  border: 0;
  cursor: pointer;
  background: #060e18;
  color: #f4f0e5;
  transform-origin: 50% 100%;
  box-shadow: inset 0 0 0 1px rgba(121, 207, 209, 0.16);
  clip-path: polygon(0 0, calc(100% - var(--cut)) 0, 100% var(--cut), 100% 100%, 0 100%);
  transition:
    transform 0.48s cubic-bezier(0.2, 0.8, 0.2, 1),
    opacity 0.34s,
    filter 0.34s,
    box-shadow 0.3s;
}

.fan-card img {
  width: 100%;
  height: 100%;
  object-fit: cover;
  display: block;
}

.fan-card .ph {
  display: none;
  position: absolute;
  inset: 0 0 36px 0;
  place-content: center;
  justify-items: center;
  gap: 6px;
  padding: 16px 14px;
  text-align: center;
  background: radial-gradient(circle at 50% 35%, rgba(26, 53, 80, 0.55), #060e18 75%);
}

.fan-card.noimg img {
  display: none;
}

.fan-card.noimg .ph {
  display: grid;
}

.ph-ico {
  width: 34px;
  height: 34px;
  color: #9ab0bd;
}

.fan.sm .ph-ico {
  width: 24px;
  height: 24px;
}

.ph-sku {
  font-family: var(--font-mono, 'JetBrains Mono', monospace);
  font-size: 11px;
  letter-spacing: 0.12em;
  color: #9ab0bd;
}

.ph-name {
  font-family: var(--font-display, 'Big Shoulders Stencil Display', sans-serif);
  font-size: 20px;
  font-weight: 800;
  line-height: 1.05;
  text-transform: uppercase;
  letter-spacing: 0.04em;
  color: #f4f0e5;
}

.fan.sm .ph-name {
  font-size: 15px;
}

.ph-price {
  font-family: var(--font-mono, 'JetBrains Mono', monospace);
  font-size: 13px;
  font-weight: 700;
  color: #ffae55;
  font-variant-numeric: tabular-nums;
}

.ph-remate {
  font-family: var(--font-mono, 'JetBrains Mono', monospace);
  font-size: 11px;
  font-weight: 700;
  color: #8ee8ff;
}

.ph-promo {
  font-family: var(--font-mono, 'JetBrains Mono', monospace);
  font-size: 11px;
  font-weight: 700;
  text-transform: uppercase;
  color: #ffd08a;
}

.fan-card .cta {
  position: absolute;
  left: 0;
  right: 0;
  bottom: 0;
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 9px 10px;
  background: rgba(6, 14, 24, 0.88);
  color: #8ee8ff;
  font-family: var(--font-mono, 'JetBrains Mono', monospace);
  font-size: 11px;
  font-weight: 700;
  letter-spacing: 0.1em;
  text-transform: uppercase;
  font-variant-numeric: tabular-nums;
}

.fan-card .cta.remate-label {
  color: #ffae55;
}

.fan-card.center {
  box-shadow:
    inset 0 0 0 1px #8ee8ff,
    0 0 26px rgba(142, 232, 255, 0.24);
}

.fan-card.center::before,
.fan-card.center::after {
  content: '';
  position: absolute;
  width: 16px;
  height: 16px;
  z-index: 2;
  pointer-events: none;
  filter: drop-shadow(0 0 6px rgba(142, 232, 255, 0.55));
}

.fan-card.center::before {
  top: 8px;
  left: 8px;
  border-top: 2px solid #8ee8ff;
  border-left: 2px solid #8ee8ff;
}

.fan-card.center::after {
  top: 8px;
  right: 22px;
  border-top: 2px solid #8ee8ff;
  border-right: 2px solid #8ee8ff;
}

.fan-card.out {
  opacity: 0;
  pointer-events: none;
}

.fan-card.soldout img,
.fan-card.soldout .ph {
  filter: grayscale(1) brightness(0.45);
}

.fan-card.soldout .cta.soldout-label {
  color: #ff5c78;
  background: rgba(6, 14, 24, 0.94);
}

.fan-card.soldout.center {
  box-shadow: inset 0 0 0 1px rgba(255, 92, 120, 0.55);
}

.fan-card.soldout.center::before,
.fan-card.soldout.center::after {
  display: none;
}

.fan-info {
  display: grid;
  gap: 10px;
  text-align: center;
}

.fi-main {
  display: grid;
  justify-items: center;
  gap: 6px;
  min-height: 104px;
  align-content: center;
}

.fi-title {
  margin: 0;
  font-family: var(--font-display, 'Big Shoulders Stencil Display', sans-serif);
  font-size: 32px;
  font-weight: 900;
  line-height: 0.95;
  text-transform: uppercase;
  letter-spacing: 0.04em;
  color: #11263b;
}

.fi-desc {
  margin: 0;
  max-width: 560px;
  font-size: 14px;
  color: #465866;
}

.fi-meta {
  display: flex;
  flex-wrap: wrap;
  align-items: baseline;
  justify-content: center;
  gap: 12px;
}

.fi-meta .price {
  font-family: var(--font-display, 'Big Shoulders Stencil Display', sans-serif);
  font-size: 28px;
  font-weight: 800;
  line-height: 1;
  color: #9a4b04;
  font-variant-numeric: tabular-nums;
}

.fi-meta .remate-price {
  font-family: var(--font-mono, 'JetBrains Mono', monospace);
  font-size: 13px;
  font-weight: 700;
  color: #0e6274;
  font-variant-numeric: tabular-nums;
}

.fi-meta .promo-badge {
  font-family: var(--font-mono, 'JetBrains Mono', monospace);
  font-size: 11px;
  font-weight: 700;
  text-transform: uppercase;
  letter-spacing: 0.08em;
  color: #9a4b04;
}

.fi-points {
  margin: 0;
  font-family: var(--font-mono, 'JetBrains Mono', monospace);
  font-size: 11px;
  font-weight: 700;
  text-transform: uppercase;
  letter-spacing: 0.1em;
  color: #0e6274;
}

.fi-dots {
  display: flex;
  justify-content: center;
  align-items: center;
  gap: 10px;
}

.fi-dot {
  width: 10px;
  height: 10px;
  padding: 0;
  border: 0;
  background: rgba(17, 38, 59, 0.28);
  transform: rotate(45deg);
  cursor: pointer;
  transition: background-color 0.2s, transform 0.2s;
}

.fi-dot.on {
  background: #11263b;
  transform: rotate(45deg) scale(1.2);
}

.fi-dot:focus-visible {
  outline: 2px solid #0e6274;
  outline-offset: 4px;
}

.fi-hint {
  margin: 0;
  font-size: 12px;
  color: #465866;
}

@media (max-width: 639px) {
  .fi-title {
    font-size: 24px;
  }

  .fan-nav-prev {
    left: 2px;
  }

  .fan-nav-next {
    right: 2px;
  }
}

@media (prefers-reduced-motion: reduce) {
  .fan-card {
    transition: none;
  }
}
</style>
