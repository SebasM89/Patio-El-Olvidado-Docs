export interface Mesa {
  id: number
  numero: number
  capacidad: number
  ubicacion: string | null
  ambienteId: number
  ambienteNombre: string
}

export type EstadoReserva = 'Confirmada' | 'Cancelada' | 'Finalizada'

export interface MesaEnReserva {
  id: number
  numero: number
  capacidad: number
}

export interface Reserva {
  id: number
  clienteId: number
  clienteNombre: string
  mesaId: number
  mesaNumero: number
  mesas: MesaEnReserva[]
  capacidadTotal: number
  ambienteId: number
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

export interface AsignacionMesas {
  mesas: MesaEnReserva[]
  capacidadTotal: number
}

export interface AsignacionReservaQuery {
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
  mesaId?: number
  clienteId?: number
  horaDesde?: string
  horaHasta?: string
}
