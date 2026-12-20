export type UnidadStock =
  | 'Unidad'
  | 'Kg'
  | 'g'
  | 'L'
  | 'ml'
  | 'Botella'
  | 'Lata'
  | 'Caja'
  | 'Docena'
  | 'Barril'
export type TipoMovimientoStock = 'Entrada' | 'Salida'

export interface StockItem {
  id: number
  nombre: string
  descripcion?: string | null
  unidad: UnidadStock
  cantidadActual: number
  stockMinimo: number
  activo: boolean
  enAlerta: boolean
  proveedorId?: number | null
  proveedorNombre?: string | null
  proveedorActivo?: boolean | null
  ultimoProveedorEntradaId?: number | null
  ultimoProveedorEntradaNombre?: string | null
  ultimoProveedorEntradaActivo?: boolean | null
  precioCompra?: number | null
}

export interface StockItemFilter {
  q?: string
  activo?: boolean
  enAlerta?: boolean
  unidad?: UnidadStock
  proveedorId?: number
}

export interface ProveedorInventario {
  id: number
  nombre: string
  activo: boolean
}

export interface CreateStockItemPayload {
  nombre: string
  descripcion?: string | null
  unidad: UnidadStock
  stockMinimo: number
  cantidadInicial: number
  activo: boolean
  proveedorId?: number | null
  precioCompra: number
}

export interface UpdateStockItemPayload {
  nombre: string
  descripcion?: string | null
  stockMinimo: number
  activo: boolean
  proveedorId?: number | null
}

export interface MovimientoStock {
  id: number
  stockItemId: number
  tipo: TipoMovimientoStock
  cantidad: number
  motivo?: string | null
  fechaUtc: string
  registradoPorUsuarioId: number
  registradoPorNombre?: string | null
  proveedorId?: number | null
  proveedorNombre?: string | null
  precioCompra?: number | null
}

export interface RegistrarMovimientoPayload {
  tipo: TipoMovimientoStock
  cantidad: number
  motivo?: string | null
  proveedorId?: number | null
  precioCompra?: number | null
}
