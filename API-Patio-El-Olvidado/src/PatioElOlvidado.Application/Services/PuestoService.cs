using PatioElOlvidado.Application.DTOs.Puestos;
using PatioElOlvidado.Application.Interfaces;

namespace PatioElOlvidado.Application.Services;

/// <summary>Catálogo de puestos. Solo lectura; sin ABM.</summary>
public class PuestoService : IPuestoService
{
    private readonly IPuestoRepository _puestos;

    public PuestoService(IPuestoRepository puestos) => _puestos = puestos;

    public async Task<IReadOnlyList<PuestoCatalogoDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var items = await _puestos.ListAsync(cancellationToken);
        return items.Select(p => new PuestoCatalogoDto { Id = p.Id, Nombre = p.Nombre }).ToList();
    }
}
