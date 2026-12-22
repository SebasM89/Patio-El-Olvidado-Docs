import api from './api'
import type {
  CreatePromocionPayload,
  Promocion,
  PromocionFilter,
  UpdatePromocionPayload,
} from '../types/promocion'

function leerYaReclamada(item: Promocion): boolean {
  return item.yaReclamada === true || item.YaReclamada === true
}

function normalizarPromocion(item: Promocion): Promocion {
  return { ...item, yaReclamada: leerYaReclamada(item) }
}

export const promocionService = {
  async list(filter: PromocionFilter = {}) {
    const response = await api.get<Promocion[]>('/api/promociones', {
      params: { ...filter, _: Date.now() },
    })
    response.data = (response.data ?? []).map(normalizarPromocion)
    return response
  },
  async getById(id: number) {
    const response = await api.get<Promocion>(`/api/promociones/${id}`)
    if (response.data) response.data = normalizarPromocion(response.data)
    return response
  },
  create(payload: CreatePromocionPayload) {
    return api.post<Promocion>('/api/promociones', payload)
  },
  update(id: number, payload: UpdatePromocionPayload) {
    return api.put<Promocion>(`/api/promociones/${id}`, payload)
  },
  remove(id: number) {
    return api.delete(`/api/promociones/${id}`)
  },
}
