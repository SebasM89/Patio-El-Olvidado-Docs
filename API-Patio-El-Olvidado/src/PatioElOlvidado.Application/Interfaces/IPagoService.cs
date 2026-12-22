using PatioElOlvidado.Application.DTOs.Pagos;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Application.Interfaces;

public interface IPagoService
{
    Task<PagoDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PagoDto>> ListByPedidoIdAsync(int pedidoId, CancellationToken cancellationToken = default);
    Task<PagoDto> CreateAsync(
        CreatePagoRequest request,
        int usuarioId = 1,
        string rol = RolesSistema.Admin,
        CancellationToken cancellationToken = default);
    Task<PagoDto> AnularAsync(int id, CancellationToken cancellationToken = default);
}
