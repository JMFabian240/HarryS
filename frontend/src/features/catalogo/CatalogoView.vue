<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import AppShell from '@/shared/components/AppShell.vue'
import ArmorPlate from '@/shared/components/ArmorPlate.vue'
import BaseButton from '@/shared/components/BaseButton.vue'
import PowerMeter from '@/shared/components/PowerMeter.vue'
import SearchInput from '@/shared/components/SearchInput.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import type { ProductoPublico } from '@/shared/api/types'
import { useCatalogoStore } from '@/shared/stores/catalogo'
import { formatFechaHoraMx } from '@/shared/utils/datetime'
import { formatMxnFromCentavos } from '@/shared/utils/money'

const catalogoStore = useCatalogoStore()
const busqueda = ref('')

function hasActiveRemate(producto: ProductoPublico): boolean {
  return Boolean(producto.remate && producto.remate.stock_remate_libre > 0)
}

function getStockTotalLibre(producto: ProductoPublico): number {
  return producto.stock_regular_libre + (producto.remate?.stock_remate_libre ?? 0)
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

const productosFiltrados = computed(() => {
  const term = busqueda.value.trim().toLowerCase()
  if (!term) {
    return catalogoStore.productos
  }
  return catalogoStore.productos.filter((item) => {
    const matchNombre = item.nombre.toLowerCase().includes(term)
    const matchDescripcion = item.descripcion?.toLowerCase().includes(term) ?? false
    const matchRemate = term.includes('remate') && hasActiveRemate(item)
    return matchNombre || matchDescripcion || matchRemate
  })
})

const actualizadoTexto = computed(() => {
  if (!catalogoStore.actualizadoEn) {
    return null
  }
  try {
    return `Actualizado el ${formatFechaHoraMx(catalogoStore.actualizadoEn)}`
  } catch {
    return null
  }
})

function reintentarTodo(): void {
  void Promise.all([catalogoStore.cargarEstadoTienda(), catalogoStore.cargarCatalogo()])
}

onMounted(() => {
  reintentarTodo()
})
</script>

<template>
  <AppShell surface="tienda" :estado-tienda="catalogoStore.estadoTienda?.estado ?? null">
    <div class="space-y-6">
      <header class="flex flex-col gap-4 md:flex-row md:items-end md:justify-between">
        <div class="min-w-0 space-y-1">
          <p class="font-mono text-[11px] font-bold uppercase tracking-[0.14em] text-cyan-bone">
            {{ actualizadoTexto ?? 'Catálogo estudiantil · MXN' }}
          </p>
          <h1 class="font-display text-[28px] font-black uppercase leading-none tracking-[0.04em] text-ink-bone lg:text-[40px]">
            Catálogo Harry´S
          </h1>
          <p v-if="catalogoStore.estadoTienda" class="font-body text-sm text-muted-bone">
            Punto fijo: {{ catalogoStore.estadoTienda.punto_fijo }}
          </p>
        </div>

        <div class="w-full md:max-w-sm">
          <SearchInput
            v-model="busqueda"
            label="Buscar productos"
            placeholder="Buscar snacks, bebidas o remate..."
            on-bone
          />
        </div>
      </header>

      <div
        v-if="catalogoStore.error"
        role="alert"
        class="flex flex-wrap items-center justify-between gap-3 border-[1.5px] border-alert-bone bg-bone-note px-4 py-3 text-alert-bone"
      >
        <p class="font-body text-sm font-semibold">{{ catalogoStore.error }}</p>
        <BaseButton variant="danger-outline" compact on-bone @click="reintentarTodo">
          Reintentar
        </BaseButton>
      </div>

      <div v-if="catalogoStore.cargando" class="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        <ArmorPlate v-for="n in 3" :key="n" class="animate-pulse space-y-3">
          <div class="h-4 w-24 bg-naval-hull-elevated" />
          <div class="h-6 w-3/4 bg-naval-hull-elevated" />
          <div class="h-4 w-1/2 bg-naval-hull-elevated" />
        </ArmorPlate>
      </div>

      <div
        v-else-if="productosFiltrados.length === 0 && !catalogoStore.errorCatalogo"
        class="border border-naval-hull/20 bg-bone-note p-6 text-center"
      >
        <StatusTag variant="neutral" on-bone>Sin resultados</StatusTag>
        <p class="mt-3 font-body text-sm text-ink-bone">
          No hay productos disponibles para mostrar en este momento.
        </p>
        <BaseButton
          v-if="busqueda"
          class="mt-4"
          variant="outline-bone"
          compact
          on-bone
          @click="busqueda = ''"
        >
          Limpiar búsqueda
        </BaseButton>
      </div>

      <section v-else-if="productosFiltrados.length > 0" class="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        <ArmorPlate
          v-for="(producto, index) in productosFiltrados"
          :key="producto.id"
          :hud="index === 0"
          class="flex flex-col justify-between gap-4"
        >
          <div class="space-y-2">
            <div class="flex flex-wrap items-center justify-between gap-2">
              <StatusTag :variant="hasActiveRemate(producto) ? 'amber' : 'cyan'">
                {{ hasActiveRemate(producto) ? 'Remate' : 'Regular' }}
              </StatusTag>
              <StatusTag :variant="getStockTotalLibre(producto) > 0 ? 'ok' : 'danger'">
                {{ getStockTotalLibre(producto) > 0 ? `${getStockTotalLibre(producto)} disp.` : 'Agotado' }}
              </StatusTag>
            </div>
            <h2 class="font-display text-2xl font-extrabold uppercase tracking-[0.04em] text-bone-canvas">
              {{ producto.nombre }}
            </h2>
            <p v-if="producto.descripcion" class="font-body text-sm text-mist-dark">
              {{ producto.descripcion }}
            </p>
            <p v-if="formatPromoLabel(producto)" class="font-mono text-xs font-bold uppercase text-amber-hot">
              Promo: {{ formatPromoLabel(producto) }}
            </p>
          </div>

          <div class="space-y-3">
            <div class="flex items-baseline justify-between gap-2">
              <span class="font-mono text-xl font-bold tabular-nums text-amber-core">
                {{ formatMxnFromCentavos(producto.precio_centavos) }}
              </span>
              <span v-if="hasActiveRemate(producto) && producto.remate" class="font-mono text-xs tabular-nums text-holo-cyan">
                Remate {{ formatMxnFromCentavos(producto.remate.precio_remate_centavos) }}
              </span>
            </div>
            <PowerMeter
              :value="Math.min(100, getStockTotalLibre(producto) * 10)"
              label="Disponibilidad"
              :variant="getStockTotalLibre(producto) <= 2 ? 'alert' : 'amber'"
            />
          </div>
        </ArmorPlate>
      </section>
    </div>
  </AppShell>
</template>
