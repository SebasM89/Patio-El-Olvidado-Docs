using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Infrastructure.Persistence;

namespace PatioElOlvidado.Infrastructure.Repositories;

public class AmbienteRepository : IAmbienteRepository
{
    private readonly AppDbContext _db;

    public AmbienteRepository(AppDbContext db) => _db = db;

    public Task<Ambiente?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => _db.Ambientes.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Ambiente>> ListAsync(CancellationToken cancellationToken = default)
        => await _db.Ambientes.OrderBy(a => a.Nombre).ToListAsync(cancellationToken);
}
