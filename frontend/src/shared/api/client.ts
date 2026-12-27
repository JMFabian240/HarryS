import type { CsrfResponse, ErrorEnvelope } from './types'

const MUTATING_METHODS = new Set(['POST', 'PUT', 'PATCH', 'DELETE'])

let cachedCsrfToken: string | null = null
let pendingCsrfRequest: Promise<string> | null = null

export class ApiError extends Error {
  readonly status: number
  readonly code: string
  readonly details: Record<string, unknown> | null

  constructor(
    status: number,
    code: string,
    message: string,
    details: Record<string, unknown> | null = null,
  ) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = code
    this.details = details
  }
}

export interface ApiRequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE'
  body?: unknown
  headers?: Record<string, string>
  idempotencyKey?: string
  signal?: AbortSignal
  skipCsrf?: boolean
}

function isErrorEnvelope(value: unknown): value is ErrorEnvelope {
  if (typeof value !== 'object' || value === null) {
    return false
  }
  const candidate = value as Record<string, unknown>
  return (
    typeof candidate.code === 'string' &&
    typeof candidate.message === 'string' &&
    (candidate.details === null ||
      (typeof candidate.details === 'object' && !Array.isArray(candidate.details)))
  )
}

async function parseJsonSafe(response: Response): Promise<unknown> {
  const text = await response.text()
  if (!text) {
    return null
  }
  try {
    return JSON.parse(text) as unknown
  } catch {
    return null
  }
}

async function buildApiError(response: Response): Promise<ApiError> {
  const payload = await parseJsonSafe(response)
  if (isErrorEnvelope(payload)) {
    return new ApiError(response.status, payload.code, payload.message, payload.details)
  }
  return new ApiError(
    response.status,
    `HTTP_${response.status}`,
    response.statusText || 'Error en la comunicación con el servidor.',
    null,
  )
}

export function resetCsrfCache(): void {
  cachedCsrfToken = null
  pendingCsrfRequest = null
}

async function fetchCsrfToken(): Promise<string> {
  if (cachedCsrfToken) {
    return cachedCsrfToken
  }
  if (!pendingCsrfRequest) {
    pendingCsrfRequest = fetch('/api/v1/auth/csrf', {
      method: 'GET',
      credentials: 'same-origin',
      headers: {
        Accept: 'application/json',
      },
    })
      .then(async (response) => {
        if (!response.ok) {
          throw await buildApiError(response)
        }
        const data = (await parseJsonSafe(response)) as Partial<CsrfResponse> | null
        if (!data || typeof data.token !== 'string' || !data.token.trim()) {
          throw new ApiError(500, 'CSRF_INVALIDO', 'El servidor devolvió un token CSRF inválido.')
        }
        cachedCsrfToken = data.token
        return data.token
      })
      .finally(() => {
        pendingCsrfRequest = null
      })
  }
  return pendingCsrfRequest
}

export async function apiRequest<T>(path: string, options: ApiRequestOptions = {}): Promise<T> {
  const method = options.method ?? 'GET'
  const headers: Record<string, string> = {
    Accept: 'application/json',
    ...options.headers,
  }

  if (options.idempotencyKey) {
    headers['Idempotency-Key'] = options.idempotencyKey
  }

  if (MUTATING_METHODS.has(method) && !options.skipCsrf) {
    headers['X-CSRF-TOKEN'] = await fetchCsrfToken()
  }

  let body: BodyInit | undefined
  if (options.body !== undefined) {
    if (options.body instanceof FormData) {
      body = options.body
    } else {
      headers['Content-Type'] = headers['Content-Type'] ?? 'application/json'
      body = JSON.stringify(options.body)
    }
  }

  const response = await fetch(path, {
    method,
    credentials: 'same-origin',
    headers,
    body,
    signal: options.signal,
  })

  if (!response.ok) {
    throw await buildApiError(response)
  }

  if (response.status === 204) {
    return undefined as T
  }

  const contentType = response.headers.get('content-type') ?? ''
  if (!contentType.includes('application/json')) {
    const text = await response.text()
    return (text ? text : undefined) as T
  }

  return (await response.json()) as T
}
