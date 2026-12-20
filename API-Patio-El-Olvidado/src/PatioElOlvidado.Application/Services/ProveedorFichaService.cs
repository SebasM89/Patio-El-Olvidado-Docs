using PatioElOlvidado.Application.DTOs.Proveedores;
using PatioElOlvidado.Application.Interfaces;

namespace PatioElOlvidado.Application.Services;

/// <summary>
/// Consulta de ficha de proveedor (solo Admin vía controller).
/// No infla ProveedorService. GET no escribe. Lista productos asociados por nombre.
/// </summary>
public class ProveedorFichaService : IProveedorFichaService
{
    private readonly IProveedorFichaRepository _ficha;

    public ProveedorFichaService(IProveedorFichaRepository ficha)
    {
        _ficha = ficha;
    }

    public Task<ProveedorFichaDto?> GetByIdAsync(
        int proveedorId,
        CancellationToken cancellationToken = default)
        => _ficha.GetFichaAsync(proveedorId, cancellationToken);
}
