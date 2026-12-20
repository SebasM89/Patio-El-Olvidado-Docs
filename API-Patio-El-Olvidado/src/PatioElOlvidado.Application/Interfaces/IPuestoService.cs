using PatioElOlvidado.Application.DTOs.Puestos;

namespace PatioElOlvidado.Application.Interfaces;

public interface IPuestoService
{
    Task<IReadOnlyList<PuestoCatalogoDto>> ListAsync(CancellationToken cancellationToken = default);
}
