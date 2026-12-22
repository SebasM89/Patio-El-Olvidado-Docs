export interface Ambiente {
  id: number
  nombre: string
  capacidadMaxima: number
}

export type EstadoEvento = 'Confirmada' | 'Cancelada' | 'Finalizada'

export interface MesaEnEvento {
  id: number
  numero: number
  capacidad: number
}

export interface Evento {
  id: number
  clienteId: number
  clienteNombre: string
  ambienteId: number
  ambienteNombre: string
  ambienteCapacidadMaxima: number
  personas: number
  mesas: MesaEnEvento[]
  capacidadTotal: number
  fecha: string
  horaInicio: string
  horaFin: string
  estado: EstadoEvento
  creadoPorUsuarioId: number
  fechaCreacion: string
}

export interface EventoPayload {
  clienteId: number
  ambienteId: number
  personas: number
  fecha: string
  horaInicio: string
  horaFin: string
}

export interface AsignacionEventoQuery {
  ambienteId: number
  personas: number
  fecha: string
  horaInicio: string
  horaFin: string
  eventoId?: number
}

export interface EventoFilter {
  fecha?: string
  ambienteId?: number
}
