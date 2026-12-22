using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;
using PatioElOlvidado.Infrastructure.Persistence;

namespace PatioElOlvidado.Infrastructure.Repositories;

public class PromocionRepository : IPromocionRepository
{
    private readonly AppDbContext _db;

    public PromocionRepository(AppDbContext db) => _db = db;

    public Task<Promocion?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => _db.Promociones
            .Include(x => x.Productos)
            .ThenInclude(x => x.Producto)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<int> CountComprasCompletadasAsync(int clienteId, CancellationToken cancellationToken = default)
        => _db.Pedidos.CountAsync(
            p => p.ClienteId == clienteId
                 && p.Estado == PedidoEstado.Cobrado
                 && (p.Tipo == PedidoTipo.Local || p.Tipo == PedidoTipo.ParaLlevar),
            cancellationToken);

    public Task<bool> ClienteYaReclamoPromocionAsync(
        int usuarioId,
        int promocionId,
        CancellationToken cancellationToken = default)
        => _db.Pedidos.AnyAsync(
            p => p.PromocionId == promocionId
                 && p.CreadoPorUsuarioId == usuarioId
                 && p.Estado != PedidoEstado.Cancelado,
            cancellationToken);

    public async Task<IReadOnlyList<int>> ListPromocionIdsReclamadasPorUsuarioAsync(
        int usuarioId,
        CancellationToken cancellationToken = default)
        => await _db.Pedidos
            .Where(p =>
                p.PromocionId != null
                && p.CreadoPorUsuarioId == usuarioId
                && p.Estado != PedidoEstado.Cancelado)
            .Select(p => p.PromocionId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);

    public Task<ClientePromocion?> GetVinculoAsync(
        int clienteId,
        int promocionId,
        CancellationToken cancellationToken = default)
        => _db.ClientePromociones.FirstOrDefaultAsync(
            x => x.ClienteId == clienteId && x.PromocionId == promocionId,
            cancellationToken);

    public async Task AddVinculoAsync(ClientePromocion vinculo, CancellationToken cancellationToken = default)
    {
        await _db.ClientePromociones.AddAsync(vinculo, cancellationToken);
    }

    public async Task<IReadOnlyList<Promocion>> ListAsync(
        string? q,
        bool? activo,
        bool? vigente,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Promociones
            .Include(x => x.Productos)
            .ThenInclude(x => x.Producto)
            .AsQueryable();

        if (activo.HasValue)
            query = query.Where(x => x.Activo == activo.Value);

        if (vigente.HasValue)
        {
            var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
            if (vigente.Value)
            {
                query = query.Where(x =>
                    x.Activo &&
                    x.VigenteDesde <= hoy &&
                    x.VigenteHasta >= hoy);
            }
            else
            {
                query = query.Where(x =>
                    !x.Activo ||
                    x.VigenteDesde > hoy ||
                    x.VigenteHasta < hoy);
            }
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(x =>
                x.Nombre.Contains(term) ||
                x.Descripcion.Contains(term) ||
                x.Tipo.Contains(term));
        }

        return await query
            .OrderBy(x => x.Nombre)
            .ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(Promocion promocion, CancellationToken cancellationToken = default)
    {
        await _db.Promociones.AddAsync(promocion, cancellationToken);
    }

    public Task UpdateAsync(Promocion promocion, CancellationToken cancellationToken = default)
    {
        _db.Promociones.Update(promocion);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<Promocion>> ListActivasQueIncluyenProductoAsync(
        int productoId,
        CancellationToken cancellationToken = default)
        => await _db.Promociones
            .Include(x => x.Productos)
            .Where(x => x.Activo && x.Productos.Any(p => p.ProductoId == productoId))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Promocion>> ListInactivasQueIncluyenProductoAsync(
        int productoId,
        CancellationToken cancellationToken = default)
        => await _db.Promociones
            .Include(x => x.Productos)
            .ThenInclude(x => x.Producto)
            .Where(x => !x.Activo && x.Productos.Any(p => p.ProductoId == productoId))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Promocion>> ListActivasSinComidaActivaAsync(
        CancellationToken cancellationToken = default)
        => await _db.Promociones
            .Include(x => x.Productos)
            .ThenInclude(x => x.Producto)
            .Where(x => x.Activo && !x.Productos.Any(p => p.Producto.Activo))
            .ToListAsync(cancellationToken);
}
