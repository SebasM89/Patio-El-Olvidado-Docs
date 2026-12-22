using PatioElOlvidado.Domain.Entities;

namespace PatioElOlvidado.Domain.Constants;

/// <summary>
/// RN-13: pedido aparte del Cliente (solo <see cref="Promocion"/>, sin líneas de menú).
/// </summary>
public static class PromocionPedidoRules
{
    /// <summary>Descuento sobre el subtotal de productos incluidos en la promoción.</summary>
    public const decimal DescuentoPedidoApartadoPorcentaje = 0.50m;

    public static decimal CalcularSubtotalProductosIncluidos(IEnumerable<PromocionProducto> productos)
    {
        var subtotal = productos
            .Where(item => item.Producto?.Activo == true)
            .Sum(item => item.Producto!.Precio);

        return decimal.Round(subtotal, 2, MidpointRounding.AwayFromZero);
    }

    public static decimal CalcularTotalPedidoApartado(decimal subtotal)
    {
        if (subtotal <= 0)
            return 0m;

        var total = subtotal * (1m - DescuentoPedidoApartadoPorcentaje);
        return decimal.Round(total, 2, MidpointRounding.AwayFromZero);
    }

    public static (decimal Subtotal, decimal Total) CalcularTotalesPedidoApartado(Promocion promocion)
    {
        var subtotal = CalcularSubtotalProductosIncluidos(promocion.Productos);
        var total = CalcularTotalPedidoApartado(subtotal);
        return (subtotal, total);
    }
}