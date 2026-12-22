/** Alineado a PromocionPedidoRules.DescuentoPedidoApartadoPorcentaje (RN-13). */
export const DESCUENTO_PEDIDO_APARTADO = 0.5

export function subtotalProductosPromo(
  productos: { precio?: number }[] | null | undefined,
): number {
  if (!productos?.length) return 0
  const sum = productos.reduce((acc, item) => acc + (Number(item.precio) || 0), 0)
  return Math.round(sum * 100) / 100
}

export function totalPedidoApartadoPromo(subtotal: number): number {
  if (subtotal <= 0) return 0
  return Math.round(subtotal * (1 - DESCUENTO_PEDIDO_APARTADO) * 100) / 100
}