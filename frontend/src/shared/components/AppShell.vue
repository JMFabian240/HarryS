<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import {
  ArrowLeft,
  Clock,
  LogIn,
  LogOut,
  Mail,
  Package,
  ShieldCheck,
  ShoppingBag,
  Sliders,
  Store,
  TrendingUp,
  User,
  Users,
} from 'lucide-vue-next'
import type { Component } from 'vue'
import { useAuthStore } from '@/shared/stores/auth'
import type { EstadoTienda } from '@/shared/api/types'
import StatusTag from './StatusTag.vue'

interface NavItem {
  label: string
  shortLabel: string
  to: string
  icon: Component
}

interface Props {
  surface: 'tienda' | 'admin'
  estadoTienda?: EstadoTienda | null
}

const props = withDefaults(defineProps<Props>(), {
  estadoTienda: null,
})

const route = useRoute()
const router = useRouter()
const authStore = useAuthStore()

const desktopNavItems = computed<NavItem[]>(() => {
  if (props.surface === 'admin') {
    return [
      { label: 'Venta directa', shortLabel: 'Venta', to: '/admin/venta-directa', icon: ShoppingBag },
      { label: 'Inventario', shortLabel: 'Stock', to: '/admin/inventario', icon: Package },
      { label: 'Horarios', shortLabel: 'Horarios', to: '/admin/horarios', icon: Clock },
      { label: 'Configuración', shortLabel: 'Config', to: '/admin/configuracion', icon: Sliders },
      { label: 'Cuentas', shortLabel: 'Cuentas', to: '/admin/cuentas', icon: Users },
      { label: 'Finanzas', shortLabel: 'Finanzas', to: '/admin/finanzas', icon: TrendingUp },
      { label: 'Outbox', shortLabel: 'Outbox', to: '/admin/outbox', icon: Mail },
    ]
  }
  const items: NavItem[] = [
    { label: 'Catálogo', shortLabel: 'Tienda', to: '/', icon: Store },
    { label: 'Mi cuenta', shortLabel: 'Cuenta', to: '/cuenta', icon: User },
  ]
  if (authStore.esAdmin) {
    items.push({
      label: 'Panel Admin',
      shortLabel: 'Admin',
      to: '/admin/venta-directa',
      icon: ShieldCheck,
    })
  }
  return items
})

const mobileNavItems = computed<NavItem[]>(() => {
  if (props.surface === 'admin') {
    return desktopNavItems.value.slice(0, 5)
  }
  if (authStore.estaAutenticado) {
    return desktopNavItems.value.slice(0, 5)
  }
  return [
    { label: 'Catálogo', shortLabel: 'Tienda', to: '/', icon: Store },
    { label: 'Acceso', shortLabel: 'Acceso', to: '/login', icon: LogIn },
    { label: 'Mi cuenta', shortLabel: 'Cuenta', to: '/cuenta', icon: User },
  ]
})

const statusTagVariant = computed(() => {
  if (props.estadoTienda === 'Abierta') {
    return 'ok' as const
  }
  if (props.estadoTienda === 'Fuera de horario (Solo pedidos)') {
    return 'amber' as const
  }
  return 'danger' as const
})

function isActive(targetPath: string): boolean {
  if (targetPath === '/') {
    return route.path === '/'
  }
  return route.path === targetPath || route.path.startsWith(`${targetPath}/`)
}

async function handleLogout(): Promise<void> {
  await authStore.cerrarSesion()
  await router.push('/login')
}
</script>

<template>
  <div class="flex min-h-screen min-w-0 flex-col overflow-x-clip bg-bone-canvas text-ink-bone">
    <a
      href="#main-content"
      class="sr-only focus:not-sr-only focus:fixed focus:top-2 focus:left-2 focus:z-50 focus:bg-void-console focus:px-4 focus:py-2 focus:font-mono focus:text-xs focus:font-bold focus:uppercase focus:text-holo-cyan focus:outline-2 focus:outline-holo-cyan"
    >
      Saltar al contenido principal
    </a>

    <!-- Desktop topbar (72px) -->
    <header class="sticky top-0 z-30 hidden bg-naval-hull text-bone-canvas lg:block">
      <div class="flex h-[72px] w-full items-center justify-between gap-4 px-7">
        <div class="flex min-w-0 items-center gap-6">
          <RouterLink
            :to="props.surface === 'admin' ? '/admin/venta-directa' : '/'"
            class="flex shrink-0 items-center gap-3 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-holo-cyan"
          >
            <span class="reactor-core inline-block h-7 w-7 shrink-0" aria-hidden="true" />
            <span class="font-display text-2xl font-black uppercase tracking-[0.06em] text-bone-canvas">
              Harry´S
            </span>
          </RouterLink>

          <nav
            class="flex min-w-0 items-center gap-1"
            :aria-label="props.surface === 'admin' ? 'Navegación administrativa' : 'Navegación principal'"
          >
            <RouterLink
              v-for="item in desktopNavItems"
              :key="item.to"
              :to="item.to"
              class="inline-flex h-[72px] items-center gap-1.5 border-b-2 px-3 font-body text-xs font-semibold uppercase tracking-[0.1em] transition-colors focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-holo-cyan"
              :class="
                isActive(item.to)
                  ? 'border-holo-cyan text-holo-cyan'
                  : 'border-transparent text-bone-canvas/85 hover:text-holo-cyan'
              "
            >
              <component :is="item.icon" class="h-4 w-4 shrink-0" :stroke-width="2" aria-hidden="true" />
              <span>{{ item.label }}</span>
            </RouterLink>
          </nav>
        </div>

        <div class="flex shrink-0 items-center gap-3">
          <StatusTag v-if="props.estadoTienda" :variant="statusTagVariant">
            {{ props.estadoTienda }}
          </StatusTag>

          <RouterLink
            v-if="props.surface === 'admin'"
            to="/"
            class="inline-flex min-h-[36px] items-center gap-1.5 border border-holo-cyan/35 px-3 font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-holo-cyan hover:border-holo-cyan focus-visible:outline-2 focus-visible:outline-holo-cyan"
          >
            <ArrowLeft class="h-3.5 w-3.5" :stroke-width="2" aria-hidden="true" />
            <span>Tienda</span>
          </RouterLink>

          <button
            v-if="authStore.estaAutenticado"
            type="button"
            class="inline-flex min-h-[36px] items-center gap-1.5 border border-mist-dark/35 px-3 font-mono text-[11px] font-bold uppercase tracking-[0.12em] text-bone-canvas hover:border-holo-cyan hover:text-holo-cyan focus-visible:outline-2 focus-visible:outline-holo-cyan"
            @click="handleLogout"
          >
            <LogOut class="h-3.5 w-3.5" :stroke-width="2" aria-hidden="true" />
            <span>Salir</span>
          </button>
          <RouterLink
            v-else
            to="/login"
            class="chamfer-btn inline-flex min-h-[38px] items-center gap-1.5 bg-amber-core px-4 font-body text-xs font-bold uppercase tracking-[0.1em] text-void-console hover:bg-amber-hot focus-visible:outline-2 focus-visible:outline-holo-cyan"
          >
            <LogIn class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
            <span>Acceder</span>
          </RouterLink>
        </div>
      </div>
      <div class="topbar-seam h-[2px] w-full" aria-hidden="true" />
    </header>

    <!-- Mobile header (phead) -->
    <header class="sticky top-0 z-30 bg-naval-hull text-bone-canvas lg:hidden">
      <div class="flex min-h-[56px] w-full items-center justify-between gap-3 px-4 py-2">
        <RouterLink
          :to="props.surface === 'admin' ? '/admin/venta-directa' : '/'"
          class="flex min-w-0 items-center gap-2.5 focus-visible:outline-2 focus-visible:outline-holo-cyan"
        >
          <span class="reactor-core inline-block h-6 w-6 shrink-0" aria-hidden="true" />
          <span class="truncate font-display text-xl font-black uppercase tracking-[0.06em]">
            Harry´S
          </span>
        </RouterLink>
        <div class="flex shrink-0 items-center gap-2">
          <StatusTag v-if="props.estadoTienda" :variant="statusTagVariant">
            {{ props.surface === 'admin' ? 'Admin' : props.estadoTienda === 'Abierta' ? 'Abierta' : 'Consulta' }}
          </StatusTag>
          <slot name="header-meta" />
        </div>
      </div>
      <div class="topbar-seam h-[2px] w-full" aria-hidden="true" />
    </header>

    <!-- Main Content -->
    <main
      id="main-content"
      class="mx-auto w-full max-w-[1440px] min-w-0 flex-1 px-4 pt-4 pb-[96px] lg:px-8 lg:pt-6 lg:pb-8"
    >
      <slot />
    </main>

    <!-- Mobile bottom navigation (bnav, 80px, max 5 items) -->
    <nav
      class="fixed right-0 bottom-0 left-0 z-30 flex h-[80px] items-stretch border-t border-holo-cyan/40 bg-void-console pb-[env(safe-area-inset-bottom)] text-bone-canvas lg:hidden"
      :aria-label="props.surface === 'admin' ? 'Navegación móvil administrativa' : 'Navegación móvil'"
    >
      <RouterLink
        v-for="item in mobileNavItems"
        :key="item.to"
        :to="item.to"
        class="flex min-w-0 flex-1 flex-col items-center justify-center gap-1 border-t-2 px-1 transition-colors focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-holo-cyan"
        :class="
          isActive(item.to)
            ? 'border-holo-cyan text-holo-cyan'
            : 'border-transparent text-mist-dark hover:text-bone-canvas'
        "
      >
        <component :is="item.icon" class="h-[22px] w-[22px] shrink-0" :stroke-width="2" aria-hidden="true" />
        <span class="truncate font-mono text-[10px] font-bold uppercase tracking-[0.08em]">
          {{ item.shortLabel }}
        </span>
      </RouterLink>
    </nav>
  </div>
</template>
