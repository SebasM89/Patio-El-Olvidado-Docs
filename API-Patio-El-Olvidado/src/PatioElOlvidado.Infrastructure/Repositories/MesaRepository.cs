using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Infrastructure.Persistence;

namespace PatioElOlvidado.Infrastructure.Repositories;

public class MesaRepository : IMesaRepository
{
    private readonly AppDbContext _db;

    public MesaRepository(AppDbContext db) => _db = db;

    public Task<Mesa?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => _db.Mesas.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

    public Task<Mesa?> GetByNumeroAsync(int numero, CancellationToken cancellationToken = default)
        => _db.Mesas.FirstOrDefaultAsync(m => m.Numero == numero, cancellationToken);

    public async Task<IReadOnlyList<Mesa>> ListAsync(
        int? ambienteId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Mesas.Include(m => m.Ambiente).AsQueryable();
        if (ambienteId.HasValue)
            query = query.Where(m => m.AmbienteId == ambienteId.Value);

        return await query.OrderBy(m => m.Numero).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Mesa>> ListByIdsAsync(
        IReadOnlyCollection<int> ids,
        CancellationToken cancellationToken = default)
        => await _db.Mesas.Where(m => ids.Contains(m.Id)).ToListAsync(cancellationToken);

    public async Task<int> SumCapacidadByAmbienteAsync(
        int ambienteId,
        int? excludeMesaId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Mesas.Where(m => m.AmbienteId == ambienteId);
        if (excludeMesaId.HasValue)
            query = query.Where(m => m.Id != excludeMesaId.Value);

        return await query.SumAsync(m => m.Capacidad, cancellationToken);
    }

    public async Task AddAsync(Mesa mesa, CancellationToken cancellationToken = default)
    {
        await _db.Mesas.AddAsync(mesa, cancellationToken);
    }

    public Task UpdateAsync(Mesa mesa, CancellationToken cancellationToken = default)
    {
        _db.Mesas.Update(mesa);
        return Task.CompletedTask;
    }
}
