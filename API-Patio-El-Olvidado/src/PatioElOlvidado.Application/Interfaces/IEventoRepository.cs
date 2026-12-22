using PatioElOlvidado.Domain.Entities;

namespace PatioElOlvidado.Application.Interfaces;

/// <summary>Persistencia de Eventos. El solape cruzado (RN-06) no vive acá.</summary>
public interface IEventoRepository
{
    Task<Evento?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Evento>> ListByFechaAsync(
        DateOnly fecha,
        int? ambienteId,
        CancellationToken cancellationToken = default);
    /// <summary>Eventos de esa fecha que incluyen la mesa. Sin filtrar por estado.</summary>
    Task<IReadOnlyList<Evento>> ListByMesaYFechaAsync(
        int mesaId,
        DateOnly fecha,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Evento>> ListConfirmadasAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Evento>> ListConfirmadasPorMesaAsync(
        int mesaId,
        CancellationToken cancellationToken = default);
    Task AddAsync(Evento evento, CancellationToken cancellationToken = default);
    Task UpdateAsync(Evento evento, CancellationToken cancellationToken = default);
}
