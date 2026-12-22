using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Application.Tests;

public class ReservaCupoRulesTests
{
    [Fact]
    public void OcupaCapacidad_ConfirmadaSinPedido_True()
    {
        var reserva = new Reserva { Estado = EstadoReserva.Confirmada, PedidoId = null };
        Assert.True(ReservaCupoRules.OcupaCapacidad(reserva));
    }

    [Fact]
    public void OcupaCapacidad_ConfirmadaConPedidoCobrado_False()
    {
        var reserva = new Reserva
        {
            Estado = EstadoReserva.Confirmada,
            PedidoId = 9,
            Pedido = new Pedido { Id = 9, Estado = PedidoEstado.Cobrado, Tipo = PedidoTipo.Local, Total = 1 }
        };
        Assert.False(ReservaCupoRules.OcupaCapacidad(reserva));
    }

    [Fact]
    public void OcupaCapacidad_ConfirmadaConPedidoEnPreparacion_True()
    {
        var reserva = new Reserva
        {
            Estado = EstadoReserva.Confirmada,
            PedidoId = 9,
            Pedido = new Pedido { Id = 9, Estado = PedidoEstado.EnPreparacion, Tipo = PedidoTipo.Local, Total = 1 }
        };
        Assert.True(ReservaCupoRules.OcupaCapacidad(reserva));
    }

    [Fact]
    public void OcupaCapacidad_Cancelada_False()
    {
        var reserva = new Reserva { Estado = EstadoReserva.Cancelada, Personas = 4 };
        Assert.False(ReservaCupoRules.OcupaCapacidad(reserva));
    }
}