using PatioElOlvidado.Application.DTOs.Proveedores;

namespace PatioElOlvidado.Application.Interfaces;

/// <summary>
/// Lecturas de la ficha de proveedor. Sin escrituras ni SaveChanges.
/// </summary>
public interface IProveedorFichaRepository
{
    /// <summary>Arma la ficha. Null si el proveedor no existe. Incluye inactivos.</summary>
    Task<ProveedorFichaDto?> GetFichaAsync(int proveedorId, CancellationToken cancellationToken = default);
}
