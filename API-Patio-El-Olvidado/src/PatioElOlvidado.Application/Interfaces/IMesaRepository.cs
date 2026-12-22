using PatioElOlvidado.Domain.Entities;

namespace PatioElOlvidado.Application.Interfaces;

/// <summary>Catálogo Mesas. Alta y edición; sin baja.</summary>
public interface IMesaRepository
{
    Task<Mesa?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<Mesa?> GetByNumeroAsync(int numero, CancellationToken cancellationToken = default);
    /// <summary><paramref name="ambienteId"/> omitido = todas.</summary>
    Task<IReadOnlyList<Mesa>> ListAsync(int? ambienteId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Mesa>> ListByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken = default);
    Task<int> SumCapacidadByAmbienteAsync(
        int ambienteId,
        int? excludeMesaId = null,
        CancellationToken cancellationToken = default);
    Task AddAsync(Mesa mesa, CancellationToken cancellationToken = default);
    Task UpdateAsync(Mesa mesa, CancellationToken cancellationToken = default);
}
