import api from './api'
import type { Ambiente, DisponibilidadEventoQuery, Evento, EventoFilter, EventoPayload } from '../types/evento'
import type { DisponibilidadAmbiente } from '../types/reserva'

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
  disponibilidad(query: DisponibilidadEventoQuery) {
    return api.get<DisponibilidadAmbiente>('/api/eventos/disponibilidad', { params: query })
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
