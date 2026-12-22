using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Application.Common;

/// <summary>RN-06: qué reservas suman al pico concurrente de personas.</summary>
public static class ReservaCupoRules
{
    /// <summary>
    /// Confirmada ocupa cupo salvo que esté vinculada a un pedido totalmente cobrado (consumo pagado).
    /// Cancelada y Finalizada no ocupan. Eventos usan solo estado Confirmada.
    /// </summary>
    public static bool OcupaCapacidad(Reserva reserva)
    {
        if (reserva.Estado != EstadoReserva.Confirmada)
            return false;

        if (!reserva.PedidoId.HasValue)
            return true;

        return reserva.Pedido is null || !string.Equals(reserva.Pedido.Estado, PedidoEstado.Cobrado, StringComparison.Ordinal);
    }
}