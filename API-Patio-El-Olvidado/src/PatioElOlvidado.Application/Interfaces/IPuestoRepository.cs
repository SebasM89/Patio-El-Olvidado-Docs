using PatioElOlvidado.Domain.Entities;

namespace PatioElOlvidado.Application.Interfaces;

/// <summary>Lectura del catálogo Puestos. Sin altas, bajas ni modificaciones.</summary>
public interface IPuestoRepository
{
    Task<Puesto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<Puesto?> GetByNombreAsync(string nombre, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Puesto>> ListAsync(CancellationToken cancellationToken = default);
}
