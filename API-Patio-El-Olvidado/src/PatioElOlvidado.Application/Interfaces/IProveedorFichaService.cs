using PatioElOlvidado.Application.DTOs.Proveedores;

namespace PatioElOlvidado.Application.Interfaces;

public interface IProveedorFichaService
{
    /// <summary>Ficha de proveedor con productos asociados por nombre. Null si no existe.</summary>
    Task<ProveedorFichaDto?> GetByIdAsync(int proveedorId, CancellationToken cancellationToken = default);
}
