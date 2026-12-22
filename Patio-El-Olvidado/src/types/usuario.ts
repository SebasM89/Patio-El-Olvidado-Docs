export interface Usuario {
  id: number
  nombre: string
  email: string
  rolId: number
  rolNombre: string
  estado: string
  ultimoAcceso: string | null
  clienteId: number | null
  visitas: number | null
}

export interface RolCatalogo {
  id: number
  nombre: string
}

export interface UsuarioFilter {
  q?: string
  rol?: string
  estado?: string
}

export interface UsuarioPayload {
  nombre: string
  email: string
  rolId: number
  password?: string
  puestoId?: number | null
  tarifaHora?: number | null
  telefono?: string | null
  empleadoId?: number | null
}

export interface CambiarEstadoUsuarioPayload {
  estado: 'Activo' | 'Inactivo'
}

export interface UsuarioResumenCliente {
  clienteId: number
  visitas: number
  activo: boolean
}

export interface UsuarioResumenEmpleado {
  empleadoId: number
  puestoNombre: string
  horasTrabajadas: number
  tarifaHora: number
  activo: boolean
  tieneFichajeAbierto: boolean
}

export interface UsuarioResumenPedidoReciente {
  id: number
  tipo: string
  estado: string
  total: number
  fechaCreacion: string
}

export interface UsuarioResumenPedidos {
  total: number
  enPreparacion: number
  listo: number
  entregado: number
  cobrado: number
  cancelado: number
  sumaTotalPedidos: number
  recientes: UsuarioResumenPedidoReciente[]
}

export interface UsuarioResumenReservaReciente {
  id: number
  fecha: string
  horaInicio: string
  ambienteNombre: string
  estado: string
  personas: number
  clienteNombre: string
}

export interface UsuarioResumenReservas {
  total: number
  confirmada: number
  cancelada: number
  finalizada: number
  recientes: UsuarioResumenReservaReciente[]
}

export interface UsuarioResumenFichajeReciente {
  id: number
  entradaUtc: string
  salidaUtc: string | null
  horas: number | null
}

export interface UsuarioResumenFichajes {
  total: number
  cerrados: number
  abiertos: number
  horasCerradas: number
  recientes: UsuarioResumenFichajeReciente[]
}

export interface UsuarioResumenLiquidacionRecibidaReciente {
  id: number
  periodoDesde: string
  periodoHasta: string
  horas: number
  monto: number
  generadaEnUtc: string
}

export interface UsuarioResumenLiquidacionesRecibidas {
  total: number
  montoTotal: number
  recientes: UsuarioResumenLiquidacionRecibidaReciente[]
}

export interface UsuarioResumenMovimientoReciente {
  id: number
  stockItemNombre: string
  tipo: string
  cantidad: number
  fechaUtc: string
}

export interface UsuarioResumenMovimientosStock {
  total: number
  entradas: number
  salidas: number
  recientes: UsuarioResumenMovimientoReciente[]
}

export interface UsuarioResumenLiquidacionGeneradaReciente {
  id: number
  empleadoNombre: string
  periodoDesde: string
  periodoHasta: string
  monto: number
  generadaEnUtc: string
}

export interface UsuarioResumenLiquidacionesGeneradas {
  total: number
  montoTotal: number
  recientes: UsuarioResumenLiquidacionGeneradaReciente[]
}

export interface UsuarioResumenHistoria {
  esUltimoEditor: boolean
  actualizadoUtc: string | null
}

export interface UsuarioResumen {
  usuarioId: number
  nombre: string
  email: string
  rolNombre: string
  estado: string
  ultimoAcceso: string | null
  cliente: UsuarioResumenCliente | null
  empleado: UsuarioResumenEmpleado | null
  pedidos: UsuarioResumenPedidos
  reservas: UsuarioResumenReservas
  fichajes: UsuarioResumenFichajes
  liquidacionesRecibidas: UsuarioResumenLiquidacionesRecibidas
  movimientosStock: UsuarioResumenMovimientosStock
  liquidacionesGeneradas: UsuarioResumenLiquidacionesGeneradas
  historia: UsuarioResumenHistoria
}
