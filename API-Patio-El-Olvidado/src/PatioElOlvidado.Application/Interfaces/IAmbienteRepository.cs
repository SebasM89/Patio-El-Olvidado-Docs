using PatioElOlvidado.Domain.Entities;

namespace PatioElOlvidado.Application.Interfaces;

/// <summary>Catálogo fijo Ambientes. Sin ABM.</summary>
public interface IAmbienteRepository
{
    Task<Ambiente?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Ambiente>> ListAsync(CancellationToken cancellationToken = default);
}
