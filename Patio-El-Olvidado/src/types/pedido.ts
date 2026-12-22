export type PedidoTipo = 'Local' | 'ParaLlevar'
export type PedidoEstado = 'EnPreparacion' | 'Listo' | 'Entregado' | 'Cobrado' | 'Cancelado'

export interface DetallePedido {
  id: number
  productoId: number
  productoNombre: string | null
  cantidad: number
  precioUnitario: number
  subtotal: number
}

export interface Pedido {
  id: number
  tipo: PedidoTipo | string
  estado: PedidoEstado | string
  subtotal: number
  total: number
  montoCobrado: number
  saldo: number
  descuentoMonto?: number
  descuentoAplicado?: boolean
  fechaCreacion: string
  clienteId: number | null
  creadoPorUsuarioId: number
  mesaId: number | null
  mesaNumero: number | null
  personas: number | null
  promocionId: number | null
  promocionNombre: string | null
  promocionAlcance: string | null
  detalles: DetallePedido[]
}

export type PedidoOrden = 'recientes' | 'antiguos'

export interface PedidoFilter {
  estado?: string
  tipo?: string
  desde?: string
  hasta?: string
  clienteId?: number
  productoId?: number
  orden?: PedidoOrden
}

export interface DetallePedidoLinePayload {
  productoId: number
  cantidad: number
}

export interface PromocionDisponible {
  id: number
  nombre: string
  tipo: string
  alcance: 'Cliente' | 'General' | string
  comprasCada: number
}

export interface PedidoPayload {
  tipo: PedidoTipo
  clienteId?: number | null
  personas?: number | null
  promocionId?: number | null
  detalles: DetallePedidoLinePayload[]
}

export interface CambiarEstadoPayload {
  estado: Exclude<PedidoEstado, 'EnPreparacion' | 'Cobrado'>
}
