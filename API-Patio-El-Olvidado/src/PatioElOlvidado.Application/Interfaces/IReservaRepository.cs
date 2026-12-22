using PatioElOlvidado.Domain.Entities;

namespace PatioElOlvidado.Application.Interfaces;

/// <summary>Persistencia de Reservas. El cupo por ambiente (RN-06) no vive acá.</summary>
public interface IReservaRepository
{
    Task<Reserva?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    /// <summary>Filas del índice (AmbienteId, Fecha). Sin filtrar por estado.</summary>
    Task<IReadOnlyList<Reserva>> ListByAmbienteYFechaAsync(
        int ambienteId,
        DateOnly fecha,
        CancellationToken cancellationToken = default);
    /// <summary>Agenda del día. <paramref name="ambienteId"/> y <paramref name="clienteId"/> opcionales. Sin filtrar por estado. El recorte por horas vive en el servicio.</summary>
    Task<IReadOnlyList<Reserva>> ListByFechaAsync(
        DateOnly fecha,
        int? ambienteId,
        int? clienteId = null,
        CancellationToken cancellationToken = default);
    /// <summary>Reservas del cliente, cualquier fecha y estado.</summary>
    Task<IReadOnlyList<Reserva>> ListByClienteIdAsync(
        int clienteId,
        CancellationToken cancellationToken = default);
    /// <summary>Confirmadas, cualquier ambiente y fecha. El barrido de vencimiento vive en el servicio.</summary>
    Task<IReadOnlyList<Reserva>> ListConfirmadasAsync(CancellationToken cancellationToken = default);
    /// <summary>Confirmadas del cliente en un día, sin pedido vinculado aún.</summary>
    Task<IReadOnlyList<Reserva>> ListConfirmadasSinPedidoByClienteYFechaAsync(
        int clienteId,
        DateOnly fecha,
        CancellationToken cancellationToken = default);
    Task AddAsync(Reserva reserva, CancellationToken cancellationToken = default);
    Task UpdateAsync(Reserva reserva, CancellationToken cancellationToken = default);
}
