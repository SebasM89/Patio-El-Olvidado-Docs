import type { DisponibilidadAmbiente } from '../types/reserva'

export type NivelOcupacion = 'ok' | 'warn' | 'danger'

export function porcentajeOcupacion(item: DisponibilidadAmbiente) {
  if (!item.capacidadMaxima) return 0
  return Math.min(100, Math.round((item.personasOcupadas / item.capacidadMaxima) * 100))
}

export function nivelOcupacion(item: DisponibilidadAmbiente): NivelOcupacion {
  if (item.capacidadDisponible <= 0) return 'danger'
  const pct = porcentajeOcupacion(item)
  if (pct >= 90) return 'danger'
  if (pct >= 70) return 'warn'
  return 'ok'
}

export function etiquetaOcupacion(item: DisponibilidadAmbiente) {
  if (item.capacidadDisponible <= 0) return 'Sin cupo'
  const nivel = nivelOcupacion(item)
  if (nivel === 'danger') return 'Casi lleno'
  if (nivel === 'warn') return 'Ocupación media'
  return 'Cupo holgado'
}

export function severidadOcupacion(item: DisponibilidadAmbiente) {
  const nivel = nivelOcupacion(item)
  if (nivel === 'ok') return 'success'
  if (nivel === 'warn') return 'warn'
  return 'danger'
}

export function fechaLabelOcupacion(iso: string) {
  const day = iso.slice(0, 10)
  const [y, m, d] = day.split('-')
  if (!y || !m || !d) return iso
  return `${d}/${m}/${y}`
}

export function horaCortaOcupacion(value: string) {
  return value?.slice(0, 5) ?? ''
}