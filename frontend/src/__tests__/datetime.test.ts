import { describe, expect, it } from 'vitest'
import { formatFechaHoraMx, formatHoraMx } from '@/shared/utils/datetime'

describe('datetime utils', () => {
  it('formats date and time in America/Mexico_City', () => {
    // 2026-03-10T18:30:00Z -> 12:30 in America/Mexico_City (UTC-6)
    const iso = '2026-03-10T18:30:00Z'
    const formatted = formatFechaHoraMx(iso)
    expect(formatted).toContain('10/03/2026')
    expect(formatted).toContain('12:30')
  })

  it('formats only time in America/Mexico_City', () => {
    const iso = '2026-03-10T15:05:00Z'
    expect(formatHoraMx(iso)).toBe('09:05')
  })

  it('throws on invalid ISO string', () => {
    expect(() => formatFechaHoraMx('not-a-date')).toThrow(RangeError)
    expect(() => formatHoraMx('invalid')).toThrow(RangeError)
  })
})
