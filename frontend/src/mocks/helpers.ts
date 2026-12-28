export interface MockRequestContext {
  method: string
  url: URL
  path: string
  body: unknown
  rawInit?: RequestInit
}

export type MockHandler = (ctx: MockRequestContext) => Response | null | Promise<Response | null>

export interface MockModule {
  name: string
  handle: MockHandler
}

export function jsonResponse<T>(data: T, status = 200): Response {
  return new Response(JSON.stringify(data), {
    status,
    headers: { 'Content-Type': 'application/json' },
  })
}

export function emptyResponse(status = 204): Response {
  return new Response(null, { status })
}

export function errorResponse(
  status: number,
  code: string,
  message: string,
  details: Record<string, unknown> | null = null,
): Response {
  return jsonResponse({ code, message, details }, status)
}

export function matchPath(path: string, pattern: string): Record<string, string> | null {
  const pathParts = path.split('/')
  const patternParts = pattern.split('/')
  if (pathParts.length !== patternParts.length) {
    return null
  }
  const params: Record<string, string> = {}
  for (let i = 0; i < patternParts.length; i++) {
    const expected = patternParts[i]
    const actual = pathParts[i]
    if (expected === undefined || actual === undefined) {
      return null
    }
    if (expected.startsWith(':')) {
      params[expected.slice(1)] = decodeURIComponent(actual)
    } else if (expected !== actual) {
      return null
    }
  }
  return params
}

export function parseIntParam(value: string | undefined): number | null {
  if (!value) {
    return null
  }
  const parsed = Number.parseInt(value, 10)
  return Number.isFinite(parsed) && parsed > 0 ? parsed : null
}

export function paginate<T>(
  items: T[],
  url: URL,
): { items: T[]; total: number; page: number; page_size: number } {
  const rawPage = Number.parseInt(url.searchParams.get('page') ?? '1', 10)
  const rawPageSize = Number.parseInt(url.searchParams.get('page_size') ?? '20', 10)
  const page = Number.isFinite(rawPage) && rawPage > 0 ? rawPage : 1
  const pageSize = Number.isFinite(rawPageSize) && rawPageSize > 0 ? rawPageSize : 20
  const start = (page - 1) * pageSize
  return {
    items: items.slice(start, start + pageSize),
    total: items.length,
    page,
    page_size: pageSize,
  }
}

export function asRecord(value: unknown): Record<string, unknown> {
  if (typeof value === 'object' && value !== null && !Array.isArray(value)) {
    return value as Record<string, unknown>
  }
  return {}
}

export function nowIso(): string {
  return new Date().toISOString()
}

export function todayDateMx(): string {
  return new Intl.DateTimeFormat('en-CA', {
    timeZone: 'America/Mexico_City',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).format(new Date())
}
