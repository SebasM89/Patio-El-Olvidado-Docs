using PatioElOlvidado.Application.DTOs.Pedidos;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Application.Interfaces;

public interface IPedidoService
{
    Task<PedidoDto?> GetByIdAsync(
        int id,
        int usuarioId,
        string rol,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PedidoDto>> ListAsync(
        PedidoFilterQuery filter,
        int usuarioId,
        string rol,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PromocionDisponibleDto>> ListPromocionesDisponiblesAsync(
        int? clienteId,
        string rol,
        CancellationToken cancellationToken = default);

    Task<PedidoDto> CreateAsync(
        CreatePedidoRequest request,
        int creadoPorUsuarioId,
        string rol = RolesSistema.Admin,
        CancellationToken cancellationToken = default);

    Task<PedidoDto> UpdateAsync(
        int id,
        UpdatePedidoRequest request,
        int usuarioId,
        string rol,
        CancellationToken cancellationToken = default);

    Task<PedidoDto> CambiarEstadoAsync(
        int id,
        CambiarEstadoPedidoRequest request,
        int usuarioId,
        string rol,
        CancellationToken cancellationToken = default);
}
