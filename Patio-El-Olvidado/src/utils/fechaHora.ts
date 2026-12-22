/** Reloj del restaurante: San Francisco, Córdoba, Argentina. */
export const ZONA_RESTAURANTE = 'America/Argentina/Cordoba'

const formatoReloj: Intl.DateTimeFormatOptions = {
  timeZone: ZONA_RESTAURANTE,
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
  second: '2-digit',
  hour12: false,
}

/** La API guarda instantes UTC y a veces los serializa sin Z. */
export function parseUtcInstant(value: string): Date {
  const trimmed = value.trim()
  if (/[zZ]|[+-]\d{2}:?\d{2}$/.test(trimmed)) return new Date(trimmed)
  if (/^\d{4}-\d{2}-\d{2}T/.test(trimmed)) return new Date(`${trimmed}Z`)
  return new Date(trimmed)
}

export function formatFechaHora(value: string | null | undefined): string {
  if (!value) return '—'
  return parseUtcInstant(value).toLocaleString('es-AR', formatoReloj)
}

export function hoyIso(now = new Date()): string {
  const parts = new Intl.DateTimeFormat('en-CA', {
    timeZone: ZONA_RESTAURANTE,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).formatToParts(now)
  const get = (type: Intl.DateTimeFormatPartTypes) => parts.find((p) => p.type === type)?.value ?? '00'
  return `${get('year')}-${get('month')}-${get('day')}`
}

export function inicioMesIso(now = new Date()): string {
  return `${hoyIso(now).slice(0, 8)}01`
}

/** Hora civil HH:mm en America/Argentina/Cordoba. */
export function horaLocalHm(now = new Date()): string {
  const parts = new Intl.DateTimeFormat('en-GB', {
    timeZone: ZONA_RESTAURANTE,
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  }).formatToParts(now)
  const get = (type: Intl.DateTimeFormatPartTypes) => parts.find((p) => p.type === type)?.value ?? '00'
  return `${get('hour')}:${get('minute')}`
}
