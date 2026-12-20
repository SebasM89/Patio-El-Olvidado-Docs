using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.DTOs.Proveedores;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Enums;
using PatioElOlvidado.Infrastructure.Persistence;

namespace PatioElOlvidado.Infrastructure.Repositories;

/// <summary>
/// Ficha de solo lectura. Unión habitual ∪ histórico de entradas, sin duplicar.
/// Ítems inactivos se incluyen si están asociados. No rellena habitual.
/// </summary>
public class ProveedorFichaRepository : IProveedorFichaRepository
{
    private readonly AppDbContext _db;

    public ProveedorFichaRepository(AppDbContext db) => _db = db;

    public async Task<ProveedorFichaDto?> GetFichaAsync(
        int proveedorId,
        CancellationToken cancellationToken = default)
    {
        var proveedor = await _db.Proveedores
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == proveedorId, cancellationToken);

        if (proveedor is null)
            return null;

        var habitualIds = await _db.StockItems
            .AsNoTracking()
            .Where(s => s.ProveedorId == proveedorId)
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);

        var historicoIds = await _db.MovimientosStock
            .AsNoTracking()
            .Where(m => m.ProveedorId == proveedorId && m.Tipo == TipoMovimientoStock.Entrada)
            .Select(m => m.StockItemId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var itemIds = habitualIds.Union(historicoIds).ToList();

        var items = itemIds.Count == 0
            ? new List<ProveedorFichaItemDto>()
            : await _db.StockItems
                .AsNoTracking()
                .Where(s => itemIds.Contains(s.Id))
                .OrderBy(s => s.Nombre)
                .ThenBy(s => s.Id)
                .Select(s => new ProveedorFichaItemDto
                {
                    StockItemId = s.Id,
                    Nombre = s.Nombre
                })
                .ToListAsync(cancellationToken);

        return new ProveedorFichaDto
        {
            Id = proveedor.Id,
            Nombre = proveedor.Nombre,
            Contacto = proveedor.Contacto,
            Telefono = proveedor.Telefono,
            Email = proveedor.Email,
            Notas = proveedor.Notas,
            Activo = proveedor.Activo,
            Items = items
        };
    }
}
