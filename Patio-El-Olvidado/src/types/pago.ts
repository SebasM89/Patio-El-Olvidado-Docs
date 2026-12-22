export type PagoMetodo = 'Efectivo' | 'Tarjeta' | 'Transferencia'
export type PagoEstado = 'Completado' | 'Anulado'

export interface Pago {
  id: number
  pedidoId: number
  metodo: PagoMetodo | string
  estado: PagoEstado | string
  monto: number
  fechaPago: string
  cajaId: number
}

export interface CreatePagoPayload {
  pedidoId: number
  metodo: PagoMetodo
  monto: number
}

export interface CajaDia {
  fecha: string
  totalEfectivo: number
  totalTarjeta: number
  totalTransferencia: number
  total: number
}

export interface CajaProductoVendido {
  productoId: number
  nombre: string
  cantidadVendida: number
  importeLineas: number
}

export interface CajaVentaLinea {
  cantidad: number
  producto: string
  precioUnitario: number
  importe: number
}

export interface CajaVentaPago {
  metodo: PagoMetodo | string
  monto: number
  fecha: string
}

export interface CajaVentaCobrada {
  pedidoId: number
  tipo: string
  mesaNumero: number | null
  personas: number | null
  total: number
  fechaCobro: string
  lineas: CajaVentaLinea[]
  pagos: CajaVentaPago[]
}

export interface CajaDiaDetalle extends CajaDia {
  productos: CajaProductoVendido[]
  ventas: CajaVentaCobrada[]
}
