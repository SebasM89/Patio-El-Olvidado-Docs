using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;
using PatioElOlvidado.Infrastructure.Persistence;

namespace PatioElOlvidado.Infrastructure.Repositories;

public class StockItemRepository : IStockItemRepository
{
    private readonly AppDbContext _db;

    public StockItemRepository(AppDbContext db) => _db = db;

    public Task<StockItem?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => QueryWithProveedores().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<StockItem?> GetByNombreAsync(string nombre, CancellationToken cancellationToken = default)
        => QueryWithProveedores().FirstOrDefaultAsync(x => x.Nombre == nombre, cancellationToken);

    public async Task<IReadOnlyList<StockItem>> ListAsync(
        bool? activo,
        CancellationToken cancellationToken = default)
    {
        var query = QueryWithProveedores();
        if (activo.HasValue)
            query = query.Where(x => x.Activo == activo.Value);

        return await query.OrderBy(x => x.Nombre).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Habitual + entradas con proveedor, en una consulta. Sin N+1 al mapear fallback ni al buscar por proveedor.
    /// </summary>
    private IQueryable<StockItem> QueryWithProveedores()
        => _db.StockItems
            .Include(x => x.Proveedor)
            .Include(x => x.Movimientos.Where(m =>
                m.Tipo == TipoMovimientoStock.Entrada && m.ProveedorId != null))
            .ThenInclude(m => m.Proveedor);

    public async Task AddAsync(StockItem item, CancellationToken cancellationToken = default)
    {
        await _db.StockItems.AddAsync(item, cancellationToken);
    }

    public Task UpdateAsync(StockItem item, CancellationToken cancellationToken = default)
    {
        _db.StockItems.Update(item);
        return Task.CompletedTask;
    }
}
