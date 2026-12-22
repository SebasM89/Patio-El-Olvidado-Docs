using PatioElOlvidado.Domain.Entities;

namespace PatioElOlvidado.Application.Interfaces;

/// <summary>
/// Al cobro completo de un pedido (RN-17), vincula la reserva Confirmada del mismo cliente
/// para liberar cupo (RN-06) sin pasar a Finalizada.
/// </summary>
public interface IReservaCobroVinculoService
{
    Task VincularAlCobroPedidoAsync(Pedido pedido, CancellationToken cancellationToken = default);
}