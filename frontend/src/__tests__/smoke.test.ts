import { describe, expect, it } from 'vitest'

describe('bootstrap', () => {
  it('formats MXN currency without floating point drift', () => {
    const formatted = new Intl.NumberFormat('es-MX', {
      style: 'currency',
      currency: 'MXN',
    }).format(1250 / 100)
    expect(formatted).toContain('12.50')
  })
})
