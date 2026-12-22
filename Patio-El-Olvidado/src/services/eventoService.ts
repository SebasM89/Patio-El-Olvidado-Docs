import api from './api'
import type { Ambiente, AsignacionEventoQuery, Evento, EventoFilter, EventoPayload } from '../types/evento'
import type { AsignacionMesas } from '../types/reserva'

export const ambienteService = {
  list() {
    return api.get<Ambiente[]>('/api/ambientes')
  },
}

export const eventoService = {
  list(filter: EventoFilter = {}) {
    return api.get<Evento[]>('/api/eventos', { params: filter })
  },
  getById(id: number) {
    return api.get<Evento>(`/api/eventos/${id}`)
  },
  asignacion(query: AsignacionEventoQuery) {
    return api.get<AsignacionMesas>('/api/eventos/asignacion', { params: query })
  },
  create(payload: EventoPayload) {
    return api.post<Evento>('/api/eventos', payload)
  },
  update(id: number, payload: EventoPayload) {
    return api.put<Evento>(`/api/eventos/${id}`, payload)
  },
  cambiarEstado(id: number, estado: 'Cancelada' | 'Finalizada') {
    return api.patch<Evento>(`/api/eventos/${id}/estado`, { estado })
  },
}
