import type { CsrfResponse, ErrorEnvelope } from './types'

const MUTATING_METHODS = new Set(['POST', 'PUT', 'PATCH', 'DELETE'])

let cachedCsrfToken: string | null = null
let pendingCsrfRequest: Promise<string> | null = null
let csrfGeneration = 0

export interface ApiErrorMeta {
  requestId?: string | null
  retryAfterSeconds?: number | null
}

export class ApiError extends Error {
  readonly status: number
  readonly code: string
  readonly details: Record<string, unknown> | null
  readonly requestId: string | null
  readonly retryAfterSeconds: number | null

  constructor(
    status: number,
    code: string,
    message: string,
    details: Record<string, unknown> | null = null,
    meta: ApiErrorMeta = {},
  ) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = code
    this.details = details
    this.requestId = meta.requestId ?? null
    this.retryAfterSeconds = meta.retryAfterSeconds ?? null
  }
}

export interface ApiRequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE'
  body?: unknown
  headers?: HeadersInit
  idempotencyKey?: string
  signal?: AbortSignal
  skipCsrf?: boolean
}

const ASCII_CONTROL_REGEX = /[\u0000-\u001f\u007f]/

function assertSafeRelativePath(path: string): void {
  if (
    !path.startsWith('/') ||
    path.startsWith('//') ||
    path.includes('\\') ||
    ASCII_CONTROL_REGEX.test(path)
  ) {
    throw new ApiError(0, 'RUTA_INVALIDA', 'La ruta de solicitud debe ser relativa al mismo origen.')
  }
}

function parseRetryAfter(headerValue: string | null): number | null {
  const trimmed = headerValue?.trim()
  if (!trimmed) {
    return null
  }
  const seconds = Number(trimmed)
  if (Number.isFinite(seconds) && seconds >= 0) {
    return seconds
  }
  return null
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
  const meta: ApiErrorMeta = {
    requestId: response.headers.get('X-Request-ID'),
    retryAfterSeconds: parseRetryAfter(response.headers.get('Retry-After')),
  }
  const payload = await parseJsonSafe(response)
  if (isErrorEnvelope(payload)) {
    return new ApiError(response.status, payload.code, payload.message, payload.details, meta)
  }
  return new ApiError(
    response.status,
    `HTTP_${response.status}`,
    response.statusText || 'Error en la comunicación con el servidor.',
    null,
    meta,
  )
}

export function resetCsrfCache(): void {
  csrfGeneration += 1
  cachedCsrfToken = null
  pendingCsrfRequest = null
}

async function fetchCsrfToken(): Promise<string> {
  if (cachedCsrfToken) {
    return cachedCsrfToken
  }
  const requestGen = csrfGeneration
  if (!pendingCsrfRequest) {
    const requestPromise = fetch('/api/v1/auth/csrf', {
      method: 'GET',
      credentials: 'same-origin',
      headers: new Headers({
        Accept: 'application/json',
      }),
    })
      .catch((error) => {
        if (error instanceof DOMException && error.name === 'AbortError') {
          throw error
        }
        if (error instanceof TypeError) {
          throw new ApiError(
            0,
            'ERROR_RED',
            'No fue posible conectar con el servidor. Verifica tu conexión.',
          )
        }
        throw error
      })
      .then(async (response) => {
        if (!response.ok) {
          throw await buildApiError(response)
        }
        const data = (await parseJsonSafe(response)) as Partial<CsrfResponse> | null
        if (!data || typeof data.token !== 'string' || !data.token.trim()) {
          throw new ApiError(500, 'CSRF_INVALIDO', 'El servidor devolvió un token CSRF inválido.')
        }
        if (requestGen === csrfGeneration) {
          cachedCsrfToken = data.token
        }
        return data.token
      })
      .finally(() => {
        if (pendingCsrfRequest === requestPromise) {
          pendingCsrfRequest = null
        }
      })
    pendingCsrfRequest = requestPromise
  }

  const token = await pendingCsrfRequest
  if (requestGen !== csrfGeneration) {
    return fetchCsrfToken()
  }
  return token
}

export async function apiRequest<T>(path: string, options: ApiRequestOptions = {}): Promise<T> {
  assertSafeRelativePath(path)

  const method = options.method ?? 'GET'
  const headers = new Headers(options.headers)
  if (!headers.has('Accept')) {
    headers.set('Accept', 'application/json')
  }

  if (options.idempotencyKey) {
    headers.set('Idempotency-Key', options.idempotencyKey)
  }

  if (MUTATING_METHODS.has(method) && !options.skipCsrf) {
    if (!path.startsWith('/api/')) {
      throw new ApiError(
        0,
        'RUTA_INVALIDA',
        'Solo se adjunta token CSRF a rutas relativas bajo /api/.',
      )
    }
    headers.set('X-CSRF-TOKEN', await fetchCsrfToken())
  }

  let body: BodyInit | undefined
  if (options.body !== undefined) {
    if (options.body instanceof FormData) {
      body = options.body
    } else {
      if (!headers.has('Content-Type')) {
        headers.set('Content-Type', 'application/json')
      }
      body = JSON.stringify(options.body)
    }
  }

  let response: Response
  try {
    response = await fetch(path, {
      method,
      credentials: 'same-origin',
      headers,
      body,
      signal: options.signal,
    })
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') {
      throw error
    }
    if (error instanceof TypeError) {
      throw new ApiError(0, 'ERROR_RED', 'No fue posible conectar con el servidor. Verifica tu conexión.')
    }
    throw error
  }

  if (!response.ok) {
    throw await buildApiError(response)
  }

  if (response.status === 204 || response.status === 205) {
    return undefined as T
  }

  const contentType = response.headers.get('content-type') ?? ''
  if (!contentType.includes('application/json')) {
    const text = await response.text()
    return (text ? text : undefined) as T
  }

  const text = await response.text()
  if (!text) {
    return undefined as T
  }

  try {
    return JSON.parse(text) as T
  } catch {
    throw new ApiError(
      502,
      'RESPUESTA_INVALIDA',
      'El servidor devolvió una respuesta JSON inválida.',
      null,
      { requestId: response.headers.get('X-Request-ID') },
    )
  }
}
