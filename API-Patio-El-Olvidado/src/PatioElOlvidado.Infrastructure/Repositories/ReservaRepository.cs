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
        => QueryConDetalle()
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Reserva>> ListByAmbienteYFechaAsync(
        int ambienteId,
        DateOnly fecha,
        CancellationToken cancellationToken = default)
        => await _db.Reservas
            .Include(r => r.Pedido)
            .Where(r => r.AmbienteId == ambienteId && r.Fecha == fecha)
            .OrderBy(r => r.HoraInicio)
            .ThenBy(r => r.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Reserva>> ListByFechaAsync(
        DateOnly fecha,
        int? ambienteId,
        int? clienteId = null,
        CancellationToken cancellationToken = default)
    {
        var query = QueryConDetalle().Where(r => r.Fecha == fecha);

        if (ambienteId.HasValue)
            query = query.Where(r => r.AmbienteId == ambienteId.Value);

        if (clienteId.HasValue)
            query = query.Where(r => r.ClienteId == clienteId.Value);

        return await query
            .OrderBy(r => r.HoraInicio)
            .ThenBy(r => r.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Reserva>> ListByClienteIdAsync(
        int clienteId,
        CancellationToken cancellationToken = default)
        => await QueryConDetalle()
            .Where(r => r.ClienteId == clienteId)
            .OrderByDescending(r => r.Fecha)
            .ThenBy(r => r.HoraInicio)
            .ThenBy(r => r.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Reserva>> ListConfirmadasAsync(
        CancellationToken cancellationToken = default)
        => await _db.Reservas
            .Where(r => r.Estado == EstadoReserva.Confirmada)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Reserva>> ListConfirmadasSinPedidoByClienteYFechaAsync(
        int clienteId,
        DateOnly fecha,
        CancellationToken cancellationToken = default)
        => await _db.Reservas
            .Where(r =>
                r.ClienteId == clienteId
                && r.Fecha == fecha
                && r.Estado == EstadoReserva.Confirmada
                && r.PedidoId == null)
            .OrderBy(r => r.HoraInicio)
            .ThenBy(r => r.Id)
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

    private IQueryable<Reserva> QueryConDetalle()
        => _db.Reservas
            .Include(r => r.Cliente)
            .Include(r => r.Ambiente);
}
