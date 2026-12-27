import { describe, expect, it } from 'vitest'
import { assertSafeCentavos, formatMxnFromCentavos } from '@/shared/utils/money'

describe('money utils', () => {
  it('accepts safe integer centavos', () => {
    expect(assertSafeCentavos(0)).toBe(0)
    expect(assertSafeCentavos(1250)).toBe(1250)
    expect(assertSafeCentavos(-500)).toBe(-500)
  })

  it('rejects floats, NaN, Infinity and unsafe integers', () => {
    expect(() => assertSafeCentavos(12.5)).toThrow(RangeError)
    expect(() => assertSafeCentavos(Number.NaN)).toThrow(RangeError)
    expect(() => assertSafeCentavos(Number.POSITIVE_INFINITY)).toThrow(RangeError)
    expect(() => assertSafeCentavos(Number.MAX_SAFE_INTEGER + 1)).toThrow(RangeError)
  })

  it('formats MXN currency without floating point drift', () => {
    expect(formatMxnFromCentavos(0)).toContain('0.00')
    expect(formatMxnFromCentavos(1999)).toContain('19.99')
    expect(formatMxnFromCentavos(125050)).toContain('1,250.50')
    expect(formatMxnFromCentavos(-350)).toContain('3.50')
    expect(formatMxnFromCentavos(-350)).toContain('-')
    expect(formatMxnFromCentavos(Number.MAX_SAFE_INTEGER)).toContain('90,071,992,547,409.91')
    expect(formatMxnFromCentavos(-Number.MAX_SAFE_INTEGER)).toContain('90,071,992,547,409.91')
    expect(formatMxnFromCentavos(-Number.MAX_SAFE_INTEGER)).toContain('-')
  })
})
