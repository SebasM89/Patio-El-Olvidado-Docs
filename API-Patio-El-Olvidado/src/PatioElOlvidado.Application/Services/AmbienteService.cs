using PatioElOlvidado.Application.DTOs.Ambientes;
using PatioElOlvidado.Application.Interfaces;

namespace PatioElOlvidado.Application.Services;

public class AmbienteService : IAmbienteService
{
    private readonly IAmbienteRepository _ambientes;

    public AmbienteService(IAmbienteRepository ambientes) => _ambientes = ambientes;

    public async Task<IReadOnlyList<AmbienteDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var items = await _ambientes.ListAsync(cancellationToken);
        return items.Select(a => new AmbienteDto
        {
            Id = a.Id,
            Nombre = a.Nombre,
            CapacidadMaxima = a.CapacidadMaxima
        }).ToList();
    }
}
