using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;
using PatioElOlvidado.Infrastructure.Persistence;

namespace PatioElOlvidado.Infrastructure.Repositories;

public class EventoRepository : IEventoRepository
{
    private readonly AppDbContext _db;

    public EventoRepository(AppDbContext db) => _db = db;

    public Task<Evento?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => QueryConDetalle()
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Evento>> ListByFechaAsync(
        DateOnly fecha,
        int? ambienteId,
        CancellationToken cancellationToken = default)
    {
        var query = QueryConDetalle().Where(e => e.Fecha == fecha);
        if (ambienteId.HasValue)
            query = query.Where(e => e.AmbienteId == ambienteId.Value);

        return await query
            .OrderBy(e => e.HoraInicio)
            .ThenBy(e => e.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Evento>> ListByAmbienteYFechaAsync(
        int ambienteId,
        DateOnly fecha,
        CancellationToken cancellationToken = default)
        => await _db.Eventos
            .Where(e => e.AmbienteId == ambienteId && e.Fecha == fecha)
            .OrderBy(e => e.HoraInicio)
            .ThenBy(e => e.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Evento>> ListConfirmadasAsync(
        CancellationToken cancellationToken = default)
        => await _db.Eventos
            .Where(e => e.Estado == EstadoReserva.Confirmada)
            .ToListAsync(cancellationToken);

    public async Task AddAsync(Evento evento, CancellationToken cancellationToken = default)
    {
        await _db.Eventos.AddAsync(evento, cancellationToken);
    }

    public Task UpdateAsync(Evento evento, CancellationToken cancellationToken = default)
    {
        _db.Eventos.Update(evento);
        return Task.CompletedTask;
    }

    private IQueryable<Evento> QueryConDetalle()
        => _db.Eventos
            .Include(e => e.Cliente)
            .Include(e => e.Ambiente);
}
