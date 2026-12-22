using PatioElOlvidado.Application.DTOs.Ambientes;

namespace PatioElOlvidado.Application.Interfaces;

public interface IAmbienteService
{
    Task<IReadOnlyList<AmbienteDto>> ListAsync(CancellationToken cancellationToken = default);
}
