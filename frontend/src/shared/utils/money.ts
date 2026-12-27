const mxnFormatter = new Intl.NumberFormat('es-MX', {
  style: 'currency',
  currency: 'MXN',
})

export function assertSafeCentavos(value: number): number {
  if (!Number.isFinite(value) || !Number.isInteger(value) || !Number.isSafeInteger(value)) {
    throw new RangeError(`Se esperaba un entero seguro en centavos, se recibió: ${value}`)
  }
  return value
}

export function formatMxnFromCentavos(centavos: number): string {
  const safe = assertSafeCentavos(centavos)
  const isNegative = safe < 0
  const abs = Math.abs(safe)
  const pesos = Math.trunc(abs / 100)
  const remainder = abs % 100
  const amount = Number(`${isNegative ? '-' : ''}${pesos}.${String(remainder).padStart(2, '0')}`)
  return mxnFormatter.format(amount)
}
