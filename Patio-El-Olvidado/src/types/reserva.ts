export interface Mesa {
  id: number
  numero: number
  capacidad: number
  ubicacion: string | null
  ambienteId: number
  ambienteNombre: string
}

export type EstadoReserva = 'Confirmada' | 'Cancelada' | 'Finalizada'

export interface Reserva {
  id: number
  clienteId: number
  clienteNombre: string
  ambienteId: number
  ambienteNombre: string
  fecha: string
  horaInicio: string
  horaFin: string
  personas: number
  estado: EstadoReserva
  creadoPorUsuarioId: number
  fechaCreacion: string
}

export interface ReservaPayload {
  ambienteId: number
  fecha: string
  horaInicio: string
  horaFin: string
  personas: number
  clienteId?: number | null
}

export interface DisponibilidadAmbiente {
  ambienteId: number
  ambienteNombre: string
  capacidadMaxima: number
  personasOcupadas: number
  capacidadDisponible: number
  personasSolicitadas: number
  alcanza: boolean
}

export interface DisponibilidadReservaQuery {
  ambienteId: number
  personas: number
  fecha: string
  horaInicio: string
  horaFin: string
  reservaId?: number
}

export type ReservaUpdatePayload = ReservaPayload

export interface MesaPayload {
  numero: number
  capacidad: number
  ubicacion?: string | null
  ambienteId: number
}

export interface ReservaFilter {
  fecha?: string
  ambienteId?: number
  clienteId?: number
  horaDesde?: string
  horaHasta?: string
}
