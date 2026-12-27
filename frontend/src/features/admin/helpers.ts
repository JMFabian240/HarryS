import { ApiError } from '@/shared/api/client'
import { TIMEZONE_MX } from '@/shared/utils/datetime'
import { assertSafeCentavos } from '@/shared/utils/money'

const PESOS_INPUT_REGEX = /^\d+(?:\.\d{1,2})?$/

export function parsePesosToCentavos(raw: string): number | null {
  const trimmed = raw.trim()
  if (!PESOS_INPUT_REGEX.test(trimmed)) {
    return null
  }
  const parts = trimmed.split('.')
  const wholePart = parts[0] ?? '0'
  const fracPart = (parts[1] ?? '').padEnd(2, '0')
  const whole = Number.parseInt(wholePart, 10)
  const frac = Number.parseInt(fracPart, 10)
  if (!Number.isSafeInteger(whole) || !Number.isSafeInteger(frac)) {
    return null
  }
  const total = whole * 100 + frac
  if (!Number.isSafeInteger(total)) {
    return null
  }
  return total
}

export function formatCentavosToInput(centavos: number): string {
  const safe = assertSafeCentavos(centavos)
  const isNegative = safe < 0
  const abs = Math.abs(safe)
  const whole = Math.trunc(abs / 100)
  const remainder = String(abs % 100).padStart(2, '0')
  return `${isNegative ? '-' : ''}${whole}.${remainder}`
}

export function lineTotalCentavos(unitCentavos: number, cantidad: number): number {
  const safeUnit = assertSafeCentavos(unitCentavos)
  if (!Number.isInteger(cantidad) || cantidad < 0) {
    throw new RangeError(`Cantidad inválida: ${cantidad}`)
  }
  const total = safeUnit * cantidad
  return assertSafeCentavos(total)
}

export function generateIdempotencyKey(): string {
  if (typeof globalThis.crypto !== 'undefined' && typeof globalThis.crypto.randomUUID === 'function') {
    return globalThis.crypto.randomUUID()
  }
  const bytes = new Uint8Array(16)
  if (typeof globalThis.crypto !== 'undefined' && typeof globalThis.crypto.getRandomValues === 'function') {
    globalThis.crypto.getRandomValues(bytes)
  } else {
    for (let i = 0; i < bytes.length; i += 1) {
      bytes[i] = Math.floor(Math.random() * 256)
    }
  }
  // RFC 4122 version 4 and variant 1 bits
  bytes[6] = ((bytes[6] ?? 0) & 0x0f) | 0x40
  bytes[8] = ((bytes[8] ?? 0) & 0x3f) | 0x80
  const hex = Array.from(bytes, (b) => b.toString(16).padStart(2, '0')).join('')
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20, 32)}`
}

export function todayMxDate(baseDate: Date = new Date()): string {
  const parts = new Intl.DateTimeFormat('en-CA', {
    timeZone: TIMEZONE_MX,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).formatToParts(baseDate)
  const year = parts.find((p) => p.type === 'year')?.value ?? '2026'
  const month = parts.find((p) => p.type === 'month')?.value ?? '01'
  const day = parts.find((p) => p.type === 'day')?.value ?? '01'
  return `${year}-${month}-${day}`
}

export function addDaysIsoDate(isoDate: string, days: number): string {
  const parts = isoDate.split('-')
  const year = Number.parseInt(parts[0] ?? '2026', 10)
  const month = Number.parseInt(parts[1] ?? '1', 10)
  const day = Number.parseInt(parts[2] ?? '1', 10)
  const dt = new Date(Date.UTC(year, month - 1, day + days))
  const y = String(dt.getUTCFullYear()).padStart(4, '0')
  const m = String(dt.getUTCMonth() + 1).padStart(2, '0')
  const d = String(dt.getUTCDate()).padStart(2, '0')
  return `${y}-${m}-${d}`
}

export function extractErrorMessage(error: unknown, fallback = 'Ocurrió un error al procesar la solicitud.'): string {
  if (error instanceof ApiError) {
    return error.message || fallback
  }
  if (error instanceof Error && error.message) {
    return error.message
  }
  return fallback
}

export function safeFormatDateTime(iso: string | null | undefined, formatter: (val: string) => string): string {
  if (!iso) {
    return '—'
  }
  try {
    return formatter(iso)
  } catch {
    return iso
  }
}

export function buildQueryString(params: Record<string, string | number | boolean | null | undefined>): string {
  const search = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== null && value !== '') {
      search.set(key, String(value))
    }
  }
  const encoded = search.toString()
  return encoded ? `?${encoded}` : ''
}
