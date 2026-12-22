using PatioElOlvidado.Application.DTOs.Pedidos;
using PatioElOlvidado.Domain.Entities;

namespace PatioElOlvidado.Application.Interfaces;

public interface IPedidoRepository
{
    Task<Pedido?> GetByIdWithDetallesAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Pedido>> SearchAsync(
        PedidoFilterQuery filter,
        int? soloCreadoPorUsuarioId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Pedido>> ListByClienteIdAsync(int clienteId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Pedidos Cobrado con detalles, producto, pagos y mesa, cuya fecha de cobro
    /// (Max FechaPago Completado) cae en [desde 00:00 UTC, hasta+1 00:00).
    /// No filtra por FechaCreacion ni Caja.Fecha. No persiste FechaCobro.
    /// </summary>
    Task<IReadOnlyList<Pedido>> ListCobradosByFechaCobroRangoAsync(
        DateOnly desde,
        DateOnly hasta,
        CancellationToken cancellationToken = default);
    /// <summary>
    /// Pedidos EnPreparacion o Listo cuya FechaCreacion UTC es anterior o igual al límite.
    /// </summary>
    Task<IReadOnlyList<Pedido>> ListVencidosParaCancelarAsync(
        DateTime limiteUtc,
        CancellationToken cancellationToken = default);
    /// <summary>
    /// Pedidos con PromocionId y sin DetallePedidos. Incluye promoción y productos.
    /// </summary>
    Task<IReadOnlyList<Pedido>> ListPromocionSinDetallesAsync(
        CancellationToken cancellationToken = default);
    Task AddAsync(Pedido pedido, CancellationToken cancellationToken = default);
    Task UpdateAsync(Pedido pedido, CancellationToken cancellationToken = default);
    void RemoveDetalles(IEnumerable<DetallePedido> detalles);
}
