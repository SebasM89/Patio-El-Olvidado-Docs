using PatioElOlvidado.Domain.Entities;

namespace PatioElOlvidado.Application.Interfaces;

/// <summary>Persistencia de Eventos. El cupo cruzado con reservas (RN-06) no vive acá.</summary>
public interface IEventoRepository
{
    Task<Evento?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Evento>> ListByFechaAsync(
        DateOnly fecha,
        int? ambienteId,
        CancellationToken cancellationToken = default);
    /// <summary>Eventos de ese ambiente y fecha. Sin filtrar por estado.</summary>
    Task<IReadOnlyList<Evento>> ListByAmbienteYFechaAsync(
        int ambienteId,
        DateOnly fecha,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Evento>> ListConfirmadasAsync(CancellationToken cancellationToken = default);
    Task AddAsync(Evento evento, CancellationToken cancellationToken = default);
    Task UpdateAsync(Evento evento, CancellationToken cancellationToken = default);
}
