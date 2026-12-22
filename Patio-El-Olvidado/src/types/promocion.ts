export interface PromocionProducto {
  productoId: number
  nombre: string
  precio: number
}

export interface Promocion {
  id: number
  nombre: string
  descripcion: string
  tipo: string
  alcance: 'Cliente' | 'General' | string
  comprasCada: number
  productos: PromocionProducto[]
  vigenteDesde: string
  vigenteHasta: string
  activo: boolean
  comprasCompletadas?: number | null
  comprasAlActivar?: number | null
  /** True si hay un pedido propio no cancelado con esta promo. Cancelado libera el reclamo. */
  yaReclamada?: boolean
  /** Por si el JSON llega en PascalCase. */
  YaReclamada?: boolean
}

export interface PromocionFilter {
  q?: string
  activo?: boolean
  vigente?: boolean
}

export interface CreatePromocionPayload {
  nombre: string
  descripcion: string
  tipo: string
  alcance: 'Cliente' | 'General'
  comprasCada: number
  productoIds: number[]
  vigenteDesde: string
  vigenteHasta: string
}

export interface UpdatePromocionPayload extends CreatePromocionPayload {
  activo: boolean
}
