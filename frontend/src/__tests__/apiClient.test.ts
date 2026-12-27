import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, apiRequest, resetCsrfCache } from '@/shared/api/client'

function jsonResponse(body: unknown, init: ResponseInit = {}): Response {
  return new Response(JSON.stringify(body), {
    status: init.status ?? 200,
    headers: {
      'content-type': 'application/json',
      ...init.headers,
    },
  })
}

describe('apiRequest client', () => {
  beforeEach(() => {
    resetCsrfCache()
  })

  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('sends GET with same-origin credentials and skips CSRF', async () => {
    const fetchMock = vi
      .spyOn(globalThis, 'fetch')
      .mockResolvedValueOnce(jsonResponse({ ok: true }))

    const result = await apiRequest<{ ok: boolean }>('/api/v1/catalogo')
    expect(result).toEqual({ ok: true })
    expect(fetchMock).toHaveBeenCalledTimes(1)
    expect(fetchMock).toHaveBeenCalledWith(
      '/api/v1/catalogo',
      expect.objectContaining({
        method: 'GET',
        credentials: 'same-origin',
      }),
    )
  })

  it('fetches, caches and sends X-CSRF-TOKEN on mutating requests', async () => {
    const fetchMock = vi
      .spyOn(globalThis, 'fetch')
      .mockResolvedValueOnce(jsonResponse({ token: 'csrf-abc' }))
      .mockResolvedValueOnce(jsonResponse({ created: 1 }, { status: 201 }))
      .mockResolvedValueOnce(jsonResponse({ created: 2 }, { status: 201 }))

    await apiRequest('/api/v1/admin/ventas-directas', {
      method: 'POST',
      body: { items: [] },
      idempotencyKey: 'idem-001',
    })

    await apiRequest('/api/v1/admin/ventas-directas', {
      method: 'POST',
      body: { items: [] },
    })

    expect(fetchMock).toHaveBeenCalledTimes(3)
    expect(fetchMock.mock.calls[0]?.[0]).toBe('/api/v1/auth/csrf')

    const firstPostInit = fetchMock.mock.calls[1]?.[1] as RequestInit
    const firstHeaders = new Headers(firstPostInit.headers)
    expect(firstHeaders.get('X-CSRF-TOKEN')).toBe('csrf-abc')
    expect(firstHeaders.get('Idempotency-Key')).toBe('idem-001')
    expect(firstHeaders.get('Content-Type')).toBe('application/json')

    const secondPostInit = fetchMock.mock.calls[2]?.[1] as RequestInit
    const secondHeaders = new Headers(secondPostInit.headers)
    expect(secondHeaders.get('X-CSRF-TOKEN')).toBe('csrf-abc')
    expect(secondHeaders.get('Idempotency-Key')).toBeNull()
  })

  it('deduplicates headers case-insensitively with Headers', async () => {
    const fetchMock = vi
      .spyOn(globalThis, 'fetch')
      .mockResolvedValueOnce(jsonResponse({ token: 'csrf-case' }))
      .mockResolvedValueOnce(jsonResponse({ ok: true }))

    await apiRequest('/api/v1/admin/ventas-directas', {
      method: 'POST',
      headers: {
        accept: 'application/json',
        'content-type': 'application/merge-patch+json',
      },
      body: { a: 1 },
    })

    const headers = new Headers((fetchMock.mock.calls[1]?.[1] as RequestInit).headers)
    expect(headers.get('accept')).toBe('application/json')
    expect(headers.get('content-type')).toBe('application/merge-patch+json')
  })

  it('rejects absolute or protocol-relative paths before sending CSRF', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch')

    await expect(
      apiRequest('https://evil.example/api/v1/auth/logout', { method: 'POST' }),
    ).rejects.toMatchObject({ code: 'RUTA_INVALIDA' })

    await expect(
      apiRequest('//evil.example/api/v1/auth/logout', { method: 'POST' }),
    ).rejects.toMatchObject({ code: 'RUTA_INVALIDA' })

    await expect(
      apiRequest('/\\evil.example/api/v1/auth/logout', { method: 'POST' }),
    ).rejects.toMatchObject({ code: 'RUTA_INVALIDA' })

    await expect(
      apiRequest('/api/\t/evil', { method: 'POST' }),
    ).rejects.toMatchObject({ code: 'RUTA_INVALIDA' })

    await expect(
      apiRequest('/login', { method: 'POST' }),
    ).rejects.toMatchObject({ code: 'RUTA_INVALIDA' })

    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('re-fetches CSRF token after resetCsrfCache()', async () => {
    const fetchMock = vi
      .spyOn(globalThis, 'fetch')
      .mockResolvedValueOnce(jsonResponse({ token: 'token-1' }))
      .mockResolvedValueOnce(new Response(null, { status: 204 }))
      .mockResolvedValueOnce(jsonResponse({ token: 'token-2' }))
      .mockResolvedValueOnce(new Response(null, { status: 204 }))

    await apiRequest<void>('/api/v1/auth/logout', { method: 'POST' })
    resetCsrfCache()
    await apiRequest<void>('/api/v1/auth/logout', { method: 'POST' })

    expect(fetchMock).toHaveBeenCalledTimes(4)
    const secondLogoutHeaders = new Headers((fetchMock.mock.calls[3]?.[1] as RequestInit).headers)
    expect(secondLogoutHeaders.get('X-CSRF-TOKEN')).toBe('token-2')
  })

  it('discards stale in-flight CSRF token if resetCsrfCache() runs mid-flight', async () => {
    let resolveFirst!: (res: Response) => void
    const firstPromise = new Promise<Response>((resolve) => {
      resolveFirst = resolve
    })

    const fetchMock = vi
      .spyOn(globalThis, 'fetch')
      .mockReturnValueOnce(firstPromise)
      .mockResolvedValueOnce(jsonResponse({ token: 'fresh-token' }))
      .mockResolvedValueOnce(new Response(null, { status: 204 }))

    const req1 = apiRequest<void>('/api/v1/auth/logout', { method: 'POST' })
    resetCsrfCache()
    resolveFirst(jsonResponse({ token: 'stale-token' }))
    await req1

    expect(fetchMock).toHaveBeenCalledTimes(3)
    const logoutHeaders = new Headers((fetchMock.mock.calls[2]?.[1] as RequestInit).headers)
    expect(logoutHeaders.get('X-CSRF-TOKEN')).toBe('fresh-token')
  })

  it('throws ApiError parsed from ErrorEnvelope preserving X-Request-ID and Retry-After', async () => {
    vi.spyOn(globalThis, 'fetch').mockResolvedValueOnce(
      jsonResponse(
        {
          code: 'LIMITE_EXCEDIDO',
          message: 'Demasiadas solicitudes.',
          details: { scope: 'login' },
        },
        {
          status: 429,
          headers: {
            'X-Request-ID': 'req-12345',
            'Retry-After': '45',
          },
        },
      ),
    )

    try {
      await apiRequest('/api/v1/catalogo')
      expect.unreachable('Expected ApiError to be thrown')
    } catch (error) {
      expect(error).toBeInstanceOf(ApiError)
      const apiError = error as ApiError
      expect(apiError.status).toBe(429)
      expect(apiError.code).toBe('LIMITE_EXCEDIDO')
      expect(apiError.message).toBe('Demasiadas solicitudes.')
      expect(apiError.details).toEqual({ scope: 'login' })
      expect(apiError.requestId).toBe('req-12345')
      expect(apiError.retryAfterSeconds).toBe(45)
    }
  })

  it('parses whitespace-only Retry-After as null and normalizes fetchCsrfToken TypeError (PR7-R2-W3)', async () => {
    vi.spyOn(globalThis, 'fetch')
      .mockResolvedValueOnce(
        jsonResponse(
          { code: 'LIMITE_EXCEDIDO', message: 'Espera.', details: null },
          { status: 429, headers: { 'Retry-After': '   ' } },
        ),
      )
      .mockRejectedValueOnce(new TypeError('Failed to fetch'))

    try {
      await apiRequest('/api/v1/catalogo')
      expect.unreachable('Expected ApiError')
    } catch (error) {
      expect(error).toBeInstanceOf(ApiError)
      expect((error as ApiError).retryAfterSeconds).toBeNull()
    }

    await expect(
      apiRequest('/api/v1/auth/logout', { method: 'POST' }),
    ).rejects.toMatchObject({
      name: 'ApiError',
      status: 0,
      code: 'ERROR_RED',
    })
  })

  it('normalizes network TypeError into ApiError ERROR_RED', async () => {
    vi.spyOn(globalThis, 'fetch').mockRejectedValueOnce(new TypeError('Failed to fetch'))

    await expect(apiRequest('/api/v1/catalogo')).rejects.toMatchObject({
      name: 'ApiError',
      status: 0,
      code: 'ERROR_RED',
    })
  })

  it('handles empty or malformed 200 application/json responses safely', async () => {
    vi.spyOn(globalThis, 'fetch')
      .mockResolvedValueOnce(
        new Response('', { status: 200, headers: { 'content-type': 'application/json' } }),
      )
      .mockResolvedValueOnce(
        new Response('{not-json', { status: 200, headers: { 'content-type': 'application/json' } }),
      )

    await expect(apiRequest('/api/v1/catalogo')).resolves.toBeUndefined()
    await expect(apiRequest('/api/v1/catalogo')).rejects.toMatchObject({
      name: 'ApiError',
      status: 502,
      code: 'RESPUESTA_INVALIDA',
    })
  })

  it('throws ApiError fallback when error body is not JSON', async () => {
    vi.spyOn(globalThis, 'fetch').mockResolvedValueOnce(
      new Response('Bad Gateway', { status: 502, statusText: 'Bad Gateway' }),
    )

    await expect(apiRequest('/api/v1/catalogo')).rejects.toMatchObject({
      name: 'ApiError',
      status: 502,
      code: 'HTTP_502',
    })
  })
})
