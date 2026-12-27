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
    const firstHeaders = firstPostInit.headers as Record<string, string>
    expect(firstHeaders['X-CSRF-TOKEN']).toBe('csrf-abc')
    expect(firstHeaders['Idempotency-Key']).toBe('idem-001')
    expect(firstHeaders['Content-Type']).toBe('application/json')

    const secondPostInit = fetchMock.mock.calls[2]?.[1] as RequestInit
    const secondHeaders = secondPostInit.headers as Record<string, string>
    expect(secondHeaders['X-CSRF-TOKEN']).toBe('csrf-abc')
    expect(secondHeaders['Idempotency-Key']).toBeUndefined()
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
    const secondLogoutHeaders = (fetchMock.mock.calls[3]?.[1] as RequestInit).headers as Record<
      string,
      string
    >
    expect(secondLogoutHeaders['X-CSRF-TOKEN']).toBe('token-2')
  })

  it('throws ApiError parsed from ErrorEnvelope', async () => {
    vi.spyOn(globalThis, 'fetch').mockResolvedValueOnce(
      jsonResponse(
        {
          code: 'STOCK_INSUFICIENTE',
          message: 'Sin stock disponible.',
          details: { producto_id: 7 },
        },
        { status: 409 },
      ),
    )

    try {
      await apiRequest('/api/v1/catalogo')
      expect.unreachable('Expected ApiError to be thrown')
    } catch (error) {
      expect(error).toBeInstanceOf(ApiError)
      const apiError = error as ApiError
      expect(apiError.status).toBe(409)
      expect(apiError.code).toBe('STOCK_INSUFICIENTE')
      expect(apiError.message).toBe('Sin stock disponible.')
      expect(apiError.details).toEqual({ producto_id: 7 })
    }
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
