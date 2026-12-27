const mxnFormatter = new Intl.NumberFormat('es-MX', {
  style: 'currency',
  currency: 'MXN',
})

const MAX_FLOAT_SAFE_CENTAVOS = 90_071_992_547_409

export function assertSafeCentavos(value: number): number {
  if (!Number.isFinite(value) || !Number.isInteger(value) || !Number.isSafeInteger(value)) {
    throw new RangeError(`Se esperaba un entero seguro en centavos, se recibió: ${value}`)
  }
  return value
}

function groupDigits(digits: string): string {
  return digits.replace(/\B(?=(\d{3})+(?!\d))/g, ',')
}

export function formatMxnFromCentavos(centavos: number): string {
  const safe = assertSafeCentavos(centavos)
  const isNegative = safe < 0
  const abs = Math.abs(safe)

  if (abs <= MAX_FLOAT_SAFE_CENTAVOS) {
    const pesos = Math.trunc(abs / 100)
    const remainder = abs % 100
    const amount = Number(`${isNegative ? '-' : ''}${pesos}.${String(remainder).padStart(2, '0')}`)
    return mxnFormatter.format(amount)
  }

  // Exact BigInt path avoids IEEE-754 rounding near Number.MAX_SAFE_INTEGER.
  const absBig = BigInt(abs)
  const pesosStr = groupDigits((absBig / 100n).toString())
  const centsStr = (absBig % 100n).toString().padStart(2, '0')
  const parts = mxnFormatter.formatToParts(isNegative ? -1 : 1)
  const currency = parts.find((p) => p.type === 'currency')?.value ?? '$'
  const minus = isNegative ? (parts.find((p) => p.type === 'minusSign')?.value ?? '-') : ''
  return `${minus}${currency}${pesosStr}.${centsStr}`
}
