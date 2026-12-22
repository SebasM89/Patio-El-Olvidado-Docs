using PatioElOlvidado.Domain.Constants;
using PatioElOlvidado.Domain.Entities;

namespace PatioElOlvidado.Application.Tests;

public class PromocionPedidoRulesTests
{
    [Fact]
    public void CalcularTotalesPedidoApartado_AplicaCincuentaPorciento()
    {
        var promocion = new Promocion
        {
            Productos =
            [
                new PromocionProducto
                {
                    Producto = new Producto { Activo = true, Precio = 1000m }
                },
                new PromocionProducto
                {
                    Producto = new Producto { Activo = true, Precio = 2000m }
                }
            ]
        };

        var (subtotal, total) = PromocionPedidoRules.CalcularTotalesPedidoApartado(promocion);

        Assert.Equal(3000m, subtotal);
        Assert.Equal(1500m, total);
    }

    [Fact]
    public void CalcularSubtotalProductosIncluidos_IgnoraProductosInactivos()
    {
        var subtotal = PromocionPedidoRules.CalcularSubtotalProductosIncluidos(
        [
            new PromocionProducto { Producto = new Producto { Activo = true, Precio = 800m } },
            new PromocionProducto { Producto = new Producto { Activo = false, Precio = 5000m } }
        ]);

        Assert.Equal(800m, subtotal);
    }
}