using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;
using PatioElOlvidado.Infrastructure.Persistence;

namespace PatioElOlvidado.Infrastructure.Repositories;

public class ReservaRepository : IReservaRepository
{
    private readonly AppDbContext _db;

    public ReservaRepository(AppDbContext db) => _db = db;

    public Task<Reserva?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => _db.Reservas
            .Include(r => r.Cliente)
            .Include(r => r.Mesa)
            .Include(r => r.ReservaMesas)
            .ThenInclude(rm => rm.Mesa)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Reserva>> ListByMesaYFechaAsync(
        int mesaId,
        DateOnly fecha,
        CancellationToken cancellationToken = default)
        => await _db.Reservas
            .Where(r => r.Fecha == fecha && (r.MesaId == mesaId || r.ReservaMesas.Any(rm => rm.MesaId == mesaId)))
            .OrderBy(r => r.HoraInicio)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Reserva>> ListByFechaAsync(
        DateOnly fecha,
        int? mesaId,
        int? clienteId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Reservas
            .Include(r => r.Cliente)
            .Include(r => r.Mesa)
            .Include(r => r.ReservaMesas)
            .ThenInclude(rm => rm.Mesa)
            .Where(r => r.Fecha == fecha);

        if (mesaId.HasValue)
            query = query.Where(r => r.MesaId == mesaId.Value || r.ReservaMesas.Any(rm => rm.MesaId == mesaId.Value));

        if (clienteId.HasValue)
            query = query.Where(r => r.ClienteId == clienteId.Value);

        return await query
            .OrderBy(r => r.HoraInicio)
            .ThenBy(r => r.Mesa.Numero)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Reserva>> ListByClienteIdAsync(
        int clienteId,
        CancellationToken cancellationToken = default)
        => await _db.Reservas
            .Include(r => r.Cliente)
            .Include(r => r.Mesa)
            .Include(r => r.ReservaMesas)
            .ThenInclude(rm => rm.Mesa)
            .Where(r => r.ClienteId == clienteId)
            .OrderByDescending(r => r.Fecha)
            .ThenBy(r => r.HoraInicio)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Reserva>> ListConfirmadasAsync(
        CancellationToken cancellationToken = default)
        => await _db.Reservas
            .Where(r => r.Estado == EstadoReserva.Confirmada)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Reserva>> ListConfirmadasPorMesaAsync(
        int mesaId,
        CancellationToken cancellationToken = default)
        => await _db.Reservas
            .Include(r => r.Mesa)
            .Include(r => r.ReservaMesas)
            .ThenInclude(rm => rm.Mesa)
            .Where(r => r.Estado == EstadoReserva.Confirmada
                && (r.MesaId == mesaId || r.ReservaMesas.Any(rm => rm.MesaId == mesaId)))
            .ToListAsync(cancellationToken);

    public async Task AddAsync(Reserva reserva, CancellationToken cancellationToken = default)
    {
        await _db.Reservas.AddAsync(reserva, cancellationToken);
    }

    public Task UpdateAsync(Reserva reserva, CancellationToken cancellationToken = default)
    {
        _db.Reservas.Update(reserva);
        return Task.CompletedTask;
    }
}
