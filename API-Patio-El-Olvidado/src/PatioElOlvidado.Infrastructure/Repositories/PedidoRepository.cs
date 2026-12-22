using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.DTOs.Pedidos;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;
using PatioElOlvidado.Infrastructure.Persistence;

namespace PatioElOlvidado.Infrastructure.Repositories;

public class PedidoRepository : IPedidoRepository
{
    private readonly AppDbContext _db;

    public PedidoRepository(AppDbContext db) => _db = db;

    public Task<Pedido?> GetByIdWithDetallesAsync(int id, CancellationToken cancellationToken = default)
        => _db.Pedidos
            .Include(p => p.Detalles)
            .ThenInclude(d => d.Producto)
            .Include(p => p.Pagos)
            .Include(p => p.Mesa)
            .Include(p => p.Promocion)
            .ThenInclude(pr => pr!.Productos)
            .ThenInclude(pp => pp.Producto)
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Pedido>> SearchAsync(
        PedidoFilterQuery filter,
        int? soloCreadoPorUsuarioId,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Pedidos
            .Include(p => p.Detalles)
            .ThenInclude(d => d.Producto)
            .Include(p => p.Pagos)
            .Include(p => p.Mesa)
            .Include(p => p.Promocion)
            .ThenInclude(pr => pr!.Productos)
            .ThenInclude(pp => pp.Producto)
            .AsSplitQuery()
            .AsQueryable();

        if (soloCreadoPorUsuarioId.HasValue)
            query = query.Where(p => p.CreadoPorUsuarioId == soloCreadoPorUsuarioId.Value);

        if (!string.IsNullOrWhiteSpace(filter.Estado))
        {
            var estado = filter.Estado.Trim();
            query = query.Where(p => p.Estado == estado);
        }

        if (!string.IsNullOrWhiteSpace(filter.Tipo))
        {
            var tipo = filter.Tipo.Trim();
            query = query.Where(p => p.Tipo == tipo);
        }

        if (filter.Desde.HasValue)
        {
            var desde = filter.Desde.Value;
            query = query.Where(p => p.FechaCreacion >= desde);
        }

        if (filter.Hasta.HasValue)
        {
            var hasta = filter.Hasta.Value;
            query = query.Where(p => p.FechaCreacion <= hasta);
        }

        if (filter.ClienteId.HasValue)
            query = query.Where(p => p.ClienteId == filter.ClienteId.Value);

        if (filter.ProductoId.HasValue)
        {
            var productoId = filter.ProductoId.Value;
            query = query.Where(p => p.Detalles.Any(d => d.ProductoId == productoId));
        }

        var antiguos = string.Equals(filter.Orden, "antiguos", StringComparison.Ordinal);
        query = antiguos
            ? query.OrderBy(p => p.FechaCreacion).ThenBy(p => p.Id)
            : query.OrderByDescending(p => p.FechaCreacion).ThenByDescending(p => p.Id);

        return await query.ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Pedido>> ListByClienteIdAsync(
        int clienteId,
        CancellationToken cancellationToken = default)
    {
        return await _db.Pedidos
            .Include(p => p.Pagos)
            .Where(p => p.ClienteId == clienteId)
            .OrderByDescending(p => p.FechaCreacion)
            .ThenByDescending(p => p.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Pedido>> ListCobradosByFechaCobroRangoAsync(
        DateOnly desde,
        DateOnly hasta,
        CancellationToken cancellationToken = default)
    {
        var fromUtc = desde.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var toExclusiveUtc = hasta.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        var cobrados = await _db.Pedidos
            .Include(p => p.Detalles)
            .ThenInclude(d => d.Producto)
            .Include(p => p.Pagos)
            .Include(p => p.Mesa)
            .AsSplitQuery()
            .Where(p => p.Estado == PedidoEstado.Cobrado)
            .ToListAsync(cancellationToken);

        return cobrados
            .Where(p =>
            {
                var completados = p.Pagos.Where(pg => pg.Estado == PagoEstado.Completado).ToList();
                if (completados.Count == 0)
                    return false;
                var fechaCobro = completados.Max(pg => pg.FechaPago);
                return fechaCobro >= fromUtc && fechaCobro < toExclusiveUtc;
            })
            .ToList();
    }

    public async Task<IReadOnlyList<Pedido>> ListVencidosParaCancelarAsync(
        DateTime limiteUtc,
        CancellationToken cancellationToken = default)
    {
        return await _db.Pedidos
            .Where(p =>
                (p.Estado == PedidoEstado.EnPreparacion || p.Estado == PedidoEstado.Listo)
                && p.FechaCreacion <= limiteUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Pedido>> ListPromocionSinDetallesAsync(
        CancellationToken cancellationToken = default)
    {
        return await _db.Pedidos
            .Include(p => p.Detalles)
            .ThenInclude(d => d.Producto)
            .Include(p => p.Promocion)
            .ThenInclude(pr => pr!.Productos)
            .ThenInclude(pp => pp.Producto)
            .AsSplitQuery()
            .Where(p => p.PromocionId != null && !p.Detalles.Any())
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(Pedido pedido, CancellationToken cancellationToken = default)
    {
        await _db.Pedidos.AddAsync(pedido, cancellationToken);
    }

    public Task UpdateAsync(Pedido pedido, CancellationToken cancellationToken = default)
    {
        _db.Pedidos.Update(pedido);
        return Task.CompletedTask;
    }

    public void RemoveDetalles(IEnumerable<DetallePedido> detalles)
    {
        _db.DetallePedidos.RemoveRange(detalles);
    }
}
