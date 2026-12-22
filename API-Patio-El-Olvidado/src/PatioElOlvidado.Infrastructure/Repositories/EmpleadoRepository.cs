using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Empleados;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Infrastructure.Persistence;

namespace PatioElOlvidado.Infrastructure.Repositories;

public class EmpleadoRepository : IEmpleadoRepository
{
    private readonly AppDbContext _db;

    public EmpleadoRepository(AppDbContext db) => _db = db;

    public Task<Empleado?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => _db.Empleados.Include(e => e.Puesto).FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    public Task<Empleado?> GetByUsuarioIdAsync(int usuarioId, CancellationToken cancellationToken = default)
        => _db.Empleados.Include(e => e.Puesto).FirstOrDefaultAsync(e => e.UsuarioId == usuarioId, cancellationToken);

    public async Task<IReadOnlyList<Empleado>> SearchAsync(
        EmpleadoFilterQuery filter,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Empleados.Include(e => e.Puesto).AsQueryable();

        if (filter.Activo.HasValue)
            query = query.Where(e => e.Activo == filter.Activo.Value);

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            var q = filter.Q.Trim();
            query = query.Where(e =>
                e.Nombre.Contains(q) ||
                (e.Puesto != null && e.Puesto.Nombre.Contains(q)) ||
                (e.Telefono != null && e.Telefono.Contains(q)));
        }

        return await query
            .OrderBy(e => e.Nombre)
            .ThenBy(e => e.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(Empleado empleado, CancellationToken cancellationToken = default)
    {
        await _db.Empleados.AddAsync(empleado, cancellationToken);
    }

    public Task UpdateAsync(Empleado empleado, CancellationToken cancellationToken = default)
    {
        _db.Empleados.Update(empleado);
        return Task.CompletedTask;
    }

    public Task<bool> UsuarioIdExistsAsync(
        int usuarioId,
        int? excludeId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Empleados.Where(e => e.UsuarioId == usuarioId);
        if (excludeId.HasValue)
            query = query.Where(e => e.Id != excludeId.Value);
        return query.AnyAsync(cancellationToken);
    }

    public async Task<bool> TelefonoExistsAsync(
        string telefono,
        int? excludeId = null,
        CancellationToken cancellationToken = default)
    {
        var clave = TelefonoUnicidad.Clave(telefono);
        if (clave.Length == 0)
            return false;

        var query = _db.Empleados.AsQueryable();
        if (excludeId.HasValue)
            query = query.Where(e => e.Id != excludeId.Value);

        var telefonos = await query.Select(e => e.Telefono).ToListAsync(cancellationToken);
        return telefonos.Any(t => TelefonoUnicidad.Equivale(t, telefono));
    }
}
