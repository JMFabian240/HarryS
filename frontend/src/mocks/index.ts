import { adminAvisosMock } from './admin-avisos'
import { adminConfiguracionMock } from './admin-configuracion'
import { adminCuentasMock } from './admin-cuentas'
import { adminHorariosMock } from './admin-horarios'
import { adminInventarioMock } from './admin-inventario'
import { adminReportesMock } from './admin-reportes'
import { adminVentasMock } from './admin-ventas'
import { authMock } from './auth'
import { catalogoMock } from './catalogo'
import type { MockModule } from './helpers'

const ALL_MODULES: MockModule[] = [
  catalogoMock,
  authMock,
  adminVentasMock,
  adminInventarioMock,
  adminHorariosMock,
  adminConfiguracionMock,
  adminCuentasMock,
  adminReportesMock,
  adminAvisosMock,
]

let originalFetch: typeof globalThis.fetch | null = null

function resolveEnabledModules(filterRaw: string | undefined): MockModule[] {
  const trimmed = filterRaw?.trim()
  if (!trimmed) {
    return ALL_MODULES
  }
  const names = new Set(
    trimmed
      .split(',')
      .map((name) => name.trim())
      .filter(Boolean),
  )
  return ALL_MODULES.filter((mod) => names.has(mod.name))
}

async function readBody(init?: RequestInit): Promise<unknown> {
  if (!init?.body) {
    return undefined
  }
  if (typeof init.body === 'string') {
    try {
      return JSON.parse(init.body) as unknown
    } catch {
      return init.body
    }
  }
  return init.body
}

export function installMocks(modulesCsv = import.meta.env.VITE_MOCK_MODULES): void {
  if (originalFetch !== null) {
    return
  }
  const enabledModules = resolveEnabledModules(modulesCsv)
  const nativeFetch = globalThis.fetch.bind(globalThis)
  originalFetch = globalThis.fetch

  globalThis.fetch = async (input: RequestInfo | URL, init?: RequestInit): Promise<Response> => {
    const rawUrl =
      typeof input === 'string' ? input : input instanceof URL ? input.toString() : input.url
    const url = new URL(rawUrl, globalThis.location?.origin ?? 'http://localhost')

    if (!url.pathname.startsWith('/api/v1/')) {
      return nativeFetch(input, init)
    }

    const method = (init?.method ?? (input instanceof Request ? input.method : 'GET')).toUpperCase()
    const body = await readBody(init)

    for (const mod of enabledModules) {
      const response = await mod.handle({
        method,
        url,
        path: url.pathname,
        body,
        rawInit: init,
      })
      if (response !== null) {
        return response
      }
    }

    return nativeFetch(input, init)
  }

  console.info(
    `[mocks] Active modules (${enabledModules.length}/${ALL_MODULES.length}): ${enabledModules.map((m) => m.name).join(', ')}`,
  )
}

export function uninstallMocks(): void {
  if (originalFetch === null) {
    return
  }
  globalThis.fetch = originalFetch
  originalFetch = null
}
