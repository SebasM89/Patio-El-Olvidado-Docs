import api from './api'
import type {
  CreateProveedorPayload,
  Proveedor,
  ProveedorFicha,
  ProveedorFilter,
  UpdateProveedorPayload,
} from '../types/proveedor'

export const proveedorService = {
  list(filter: ProveedorFilter = {}) {
    return api.get<Proveedor[]>('/api/proveedores', { params: filter })
  },
  getById(id: number) {
    return api.get<Proveedor>(`/api/proveedores/${id}`)
  },
  getFicha(id: number) {
    return api.get<ProveedorFicha>(`/api/proveedores/${id}/ficha`)
  },
  create(payload: CreateProveedorPayload) {
    return api.post<Proveedor>('/api/proveedores', payload)
  },
  update(id: number, payload: UpdateProveedorPayload) {
    return api.put<Proveedor>(`/api/proveedores/${id}`, payload)
  },
}
