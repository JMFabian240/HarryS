import {
  createRouter,
  createWebHistory,
  type RouteRecordRaw,
  type Router,
  type RouterHistory,
} from 'vue-router'
import CatalogoView from '@/features/catalogo/CatalogoView.vue'
import LoginView from '@/features/auth/LoginView.vue'
import RegistroView from '@/features/auth/RegistroView.vue'
import Verificar2FaView from '@/features/auth/Verificar2FaView.vue'
import RecuperarPasswordView from '@/features/auth/RecuperarPasswordView.vue'
import CuentaView from '@/features/auth/CuentaView.vue'
import NotFoundView from '@/features/common/NotFoundView.vue'
import { useAuthStore } from '@/shared/stores/auth'

declare module 'vue-router' {
  interface RouteMeta {
    requiresAuth?: boolean
    requiresAdmin?: boolean
  }
}

const ASCII_CONTROL_REGEX = /[\u0000-\u001f\u007f]/

export function sanitizeRedirectPath(raw: unknown): string {
  if (
    typeof raw !== 'string' ||
    !raw.startsWith('/') ||
    raw.startsWith('//') ||
    raw.includes('\\') ||
    ASCII_CONTROL_REGEX.test(raw)
  ) {
    return '/'
  }
  return raw
}

export const routes: RouteRecordRaw[] = [
  {
    path: '/',
    name: 'catalogo',
    component: CatalogoView,
  },
  {
    path: '/login',
    name: 'login',
    component: LoginView,
  },
  {
    path: '/registro',
    name: 'registro',
    component: RegistroView,
  },
  {
    path: '/verificar-2fa',
    name: 'verificar-2fa',
    component: Verificar2FaView,
  },
  {
    path: '/recuperar-password',
    name: 'recuperar-password',
    component: RecuperarPasswordView,
  },
  {
    path: '/cuenta',
    name: 'cuenta',
    component: CuentaView,
    meta: { requiresAuth: true },
  },
  {
    path: '/admin',
    component: () => import('@/features/admin/AdminLayout.vue'),
    meta: { requiresAuth: true, requiresAdmin: true },
    redirect: { name: 'admin-venta-directa' },
    children: [
      {
        path: 'venta-directa',
        name: 'admin-venta-directa',
        component: () => import('@/features/admin/VentaDirectaView.vue'),
      },
      {
        path: 'inventario',
        name: 'admin-inventario',
        component: () => import('@/features/admin/InventarioView.vue'),
      },
      {
        path: 'horarios',
        name: 'admin-horarios',
        component: () => import('@/features/admin/HorariosView.vue'),
      },
      {
        path: 'configuracion',
        name: 'admin-configuracion',
        component: () => import('@/features/admin/ConfiguracionView.vue'),
      },
      {
        path: 'cuentas',
        name: 'admin-cuentas',
        component: () => import('@/features/admin/CuentasView.vue'),
      },
      {
        path: 'finanzas',
        name: 'admin-finanzas',
        component: () => import('@/features/admin/FinanzasView.vue'),
      },
      {
        path: 'outbox',
        name: 'admin-outbox',
        component: () => import('@/features/admin/OutboxView.vue'),
      },
    ],
  },
  {
    path: '/:pathMatch(.*)*',
    name: 'not-found',
    component: NotFoundView,
  },
]

export function attachAuthGuards(router: Router): void {
  router.beforeEach(async (to) => {
    const requiresAuth = to.matched.some((record) => record.meta.requiresAuth)
    const requiresAdmin = to.matched.some((record) => record.meta.requiresAdmin)

    if (!requiresAuth && !requiresAdmin) {
      return true
    }

    const authStore = useAuthStore()
    if (!authStore.inicializado) {
      try {
        await authStore.cargarPerfil()
      } catch (error) {
        console.error('Error al verificar sesión durante navegación:', error)
        // Do NOT call limpiarSesion() here so inicializado remains false for retries.
        return {
          name: 'login',
          query: { redirect: sanitizeRedirectPath(to.fullPath) },
        }
      }
    }

    // Precedence: PS-39 (TOTP setup) takes priority over PS-14 (mandatory password change).
    // Checked before !estaAutenticado so restricted sessions (403 with usuario=null) can reach their recovery route.
    if (authStore.requiereTotp) {
      return to.name === 'verificar-2fa' ? true : { name: 'verificar-2fa' }
    }

    if (authStore.requiereCambioPassword) {
      return to.name === 'cuenta' ? true : { name: 'cuenta' }
    }

    if (!authStore.estaAutenticado) {
      return {
        name: 'login',
        query: { redirect: sanitizeRedirectPath(to.fullPath) },
      }
    }

    if (requiresAdmin && !authStore.esAdmin) {
      return { name: 'catalogo' }
    }

    return true
  })
}

export function createAppRouter(history: RouterHistory = createWebHistory()): Router {
  const router = createRouter({
    history,
    routes,
  })
  attachAuthGuards(router)
  return router
}

export const router = createAppRouter()
