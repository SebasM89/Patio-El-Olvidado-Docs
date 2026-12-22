using PatioElOlvidado.Application.DTOs.Promociones;

namespace PatioElOlvidado.Application.Interfaces;

/// <summary>
/// RN-13. El rol y, si es Cliente, el usuario llegan del claim.
/// Una promoción no escribe pedidos ni visitas. La consulta del cliente materializa el vínculo.
/// </summary>
public interface IPromocionService
{
    Task<IReadOnlyList<PromocionDto>> ListAsync(
        PromocionFilterQuery filter,
        string rol,
        int? usuarioId = null,
        CancellationToken cancellationToken = default);

    Task<PromocionDto?> GetByIdAsync(
        int id,
        string rol,
        int? usuarioId = null,
        CancellationToken cancellationToken = default);

    Task<PromocionDto> CreateAsync(
        CreatePromocionRequest request,
        string rol,
        CancellationToken cancellationToken = default);

    Task<PromocionDto> UpdateAsync(
        int id,
        UpdatePromocionRequest request,
        string rol,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(int id, string rol, CancellationToken cancellationToken = default);
}
