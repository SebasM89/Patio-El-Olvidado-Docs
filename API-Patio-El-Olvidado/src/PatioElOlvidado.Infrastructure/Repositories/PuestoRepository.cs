using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Infrastructure.Persistence;

namespace PatioElOlvidado.Infrastructure.Repositories;

public class PuestoRepository : IPuestoRepository
{
    private readonly AppDbContext _db;

    public PuestoRepository(AppDbContext db) => _db = db;

    public Task<Puesto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => _db.Puestos.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<Puesto?> GetByNombreAsync(string nombre, CancellationToken cancellationToken = default)
        => _db.Puestos.FirstOrDefaultAsync(p => p.Nombre == nombre, cancellationToken);

    public async Task<IReadOnlyList<Puesto>> ListAsync(CancellationToken cancellationToken = default)
        => await _db.Puestos.OrderBy(p => p.Nombre).ToListAsync(cancellationToken);
}
