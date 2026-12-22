import api from './api'
import type {
  DisponibilidadAmbiente,
  DisponibilidadReservaQuery,
  Mesa,
  MesaPayload,
  Reserva,
  ReservaFilter,
  ReservaPayload,
  ReservaUpdatePayload,
} from '../types/reserva'

export const mesaService = {
  list(ambienteId?: number) {
    return api.get<Mesa[]>('/api/mesas', {
      params: ambienteId ? { ambienteId } : undefined,
    })
  },
  create(payload: MesaPayload) {
    return api.post<Mesa>('/api/mesas', payload)
  },
  update(id: number, payload: MesaPayload) {
    return api.put<Mesa>(`/api/mesas/${id}`, payload)
  },
}

export const reservaService = {
  list(filter: ReservaFilter = {}) {
    return api.get<Reserva[]>('/api/reservas', { params: filter })
  },
  getById(id: number) {
    return api.get<Reserva>(`/api/reservas/${id}`)
  },
  disponibilidad(query: DisponibilidadReservaQuery) {
    return api.get<DisponibilidadAmbiente>('/api/reservas/disponibilidad', { params: query })
  },
  create(payload: ReservaPayload) {
    return api.post<Reserva>('/api/reservas', payload)
  },
  update(id: number, payload: ReservaUpdatePayload) {
    return api.put<Reserva>(`/api/reservas/${id}`, payload)
  },
  cambiarEstado(id: number, estado: 'Cancelada' | 'Finalizada') {
    return api.patch<Reserva>(`/api/reservas/${id}/estado`, { estado })
  },
}
