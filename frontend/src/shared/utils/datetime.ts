export const TIMEZONE_MX = 'America/Mexico_City'

const fechaHoraMxFormatter = new Intl.DateTimeFormat('es-MX', {
  timeZone: TIMEZONE_MX,
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
  hour12: false,
  hourCycle: 'h23',
})

const horaMxFormatter = new Intl.DateTimeFormat('es-MX', {
  timeZone: TIMEZONE_MX,
  hour: '2-digit',
  minute: '2-digit',
  hour12: false,
  hourCycle: 'h23',
})

function parseIsoDate(iso: string): Date {
  const date = new Date(iso)
  if (Number.isNaN(date.getTime())) {
    throw new RangeError(`Fecha ISO inválida: ${iso}`)
  }
  return date
}

export function formatFechaHoraMx(iso: string): string {
  return fechaHoraMxFormatter.format(parseIsoDate(iso))
}

export function formatHoraMx(iso: string): string {
  return horaMxFormatter.format(parseIsoDate(iso))
}
