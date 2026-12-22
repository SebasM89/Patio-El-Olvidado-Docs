using Microsoft.EntityFrameworkCore;
using PatioElOlvidado.Application.DTOs.Usuarios;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Enums;
using PatioElOlvidado.Infrastructure.Persistence;

namespace PatioElOlvidado.Infrastructure.Repositories;

/// <summary>Agregaciones de solo lectura para el resumen de actividad de una cuenta.</summary>
public class UsuarioResumenRepository : IUsuarioResumenRepository
{
    private const int RecientesMax = 5;
    private readonly AppDbContext _db;

    public UsuarioResumenRepository(AppDbContext db) => _db = db;

    public async Task<UsuarioResumenDto?> GetResumenAsync(
        int usuarioId,
        CancellationToken cancellationToken = default)
    {
        var usuario = await _db.Usuarios
            .AsNoTracking()
            .Include(u => u.Rol)
            .FirstOrDefaultAsync(u => u.Id == usuarioId, cancellationToken);

        if (usuario is null)
            return null;

        var cliente = await _db.Clientes
            .AsNoTracking()
            .Where(c => c.UsuarioId == usuarioId)
            .Select(c => new UsuarioResumenClienteDto
            {
                ClienteId = c.Id,
                Visitas = c.Visitas,
                Activo = c.Activo
            })
            .FirstOrDefaultAsync(cancellationToken);

        var empleado = await _db.Empleados
            .AsNoTracking()
            .Where(e => e.UsuarioId == usuarioId)
            .Select(e => new
            {
                e.Id,
                PuestoNombre = e.Puesto != null ? e.Puesto.Nombre : string.Empty,
                e.HorasTrabajadas,
                e.TarifaHora,
                e.Activo
            })
            .FirstOrDefaultAsync(cancellationToken);

        UsuarioResumenEmpleadoDto? empleadoDto = null;
        UsuarioResumenFichajesDto fichajes;
        UsuarioResumenLiquidacionesRecibidasDto liquidacionesRecibidas;

        if (empleado is null)
        {
            fichajes = new UsuarioResumenFichajesDto();
            liquidacionesRecibidas = new UsuarioResumenLiquidacionesRecibidasDto();
        }
        else
        {
            var tieneFichajeAbierto = await _db.Fichajes
                .AsNoTracking()
                .AnyAsync(f => f.EmpleadoId == empleado.Id && f.SalidaUtc == null, cancellationToken);

            empleadoDto = new UsuarioResumenEmpleadoDto
            {
                EmpleadoId = empleado.Id,
                PuestoNombre = empleado.PuestoNombre,
                HorasTrabajadas = empleado.HorasTrabajadas,
                TarifaHora = empleado.TarifaHora,
                Activo = empleado.Activo,
                TieneFichajeAbierto = tieneFichajeAbierto
            };

            fichajes = await LoadFichajesAsync(empleado.Id, cancellationToken);
            liquidacionesRecibidas = await LoadLiquidacionesRecibidasAsync(empleado.Id, cancellationToken);
        }

        return new UsuarioResumenDto
        {
            UsuarioId = usuario.Id,
            Nombre = usuario.Nombre,
            Email = usuario.Email,
            RolNombre = usuario.Rol?.Nombre ?? string.Empty,
            Estado = usuario.Estado,
            UltimoAcceso = usuario.UltimoAcceso,
            Cliente = cliente,
            Empleado = empleadoDto,
            Pedidos = await LoadPedidosAsync(usuarioId, cancellationToken),
            Reservas = await LoadReservasAsync(usuarioId, cancellationToken),
            Fichajes = fichajes,
            LiquidacionesRecibidas = liquidacionesRecibidas,
            MovimientosStock = await LoadMovimientosAsync(usuarioId, cancellationToken),
            LiquidacionesGeneradas = await LoadLiquidacionesGeneradasAsync(usuarioId, cancellationToken),
            Historia = await LoadHistoriaAsync(usuarioId, cancellationToken)
        };
    }

    private async Task<UsuarioResumenPedidosDto> LoadPedidosAsync(
        int usuarioId,
        CancellationToken cancellationToken)
    {
        var query = _db.Pedidos.AsNoTracking().Where(p => p.CreadoPorUsuarioId == usuarioId);

        var total = await query.CountAsync(cancellationToken);
        var enPreparacion = await query.CountAsync(p => p.Estado == PedidoEstado.EnPreparacion, cancellationToken);
        var listo = await query.CountAsync(p => p.Estado == PedidoEstado.Listo, cancellationToken);
        var entregado = await query.CountAsync(p => p.Estado == PedidoEstado.Entregado, cancellationToken);
        var cobrado = await query.CountAsync(p => p.Estado == PedidoEstado.Cobrado, cancellationToken);
        var cancelado = await query.CountAsync(p => p.Estado == PedidoEstado.Cancelado, cancellationToken);
        var suma = total == 0
            ? 0m
            : await query.SumAsync(p => p.Total, cancellationToken);

        var recientes = await query
            .OrderByDescending(p => p.FechaCreacion)
            .ThenByDescending(p => p.Id)
            .Take(RecientesMax)
            .Select(p => new UsuarioResumenPedidoRecienteDto
            {
                Id = p.Id,
                Tipo = p.Tipo,
                Estado = p.Estado,
                Total = p.Total,
                FechaCreacion = p.FechaCreacion
            })
            .ToListAsync(cancellationToken);

        return new UsuarioResumenPedidosDto
        {
            Total = total,
            EnPreparacion = enPreparacion,
            Listo = listo,
            Entregado = entregado,
            Cobrado = cobrado,
            Cancelado = cancelado,
            SumaTotalPedidos = suma,
            Recientes = recientes
        };
    }

    private async Task<UsuarioResumenReservasDto> LoadReservasAsync(
        int usuarioId,
        CancellationToken cancellationToken)
    {
        var query = _db.Reservas.AsNoTracking().Where(r => r.CreadoPorUsuarioId == usuarioId);

        var total = await query.CountAsync(cancellationToken);
        var confirmada = await query.CountAsync(r => r.Estado == EstadoReserva.Confirmada, cancellationToken);
        var cancelada = await query.CountAsync(r => r.Estado == EstadoReserva.Cancelada, cancellationToken);
        var finalizada = await query.CountAsync(r => r.Estado == EstadoReserva.Finalizada, cancellationToken);

        var recientes = await query
            .OrderByDescending(r => r.FechaCreacion)
            .ThenByDescending(r => r.Id)
            .Take(RecientesMax)
            .Select(r => new UsuarioResumenReservaRecienteDto
            {
                Id = r.Id,
                Fecha = r.Fecha,
                HoraInicio = r.HoraInicio,
                AmbienteNombre = r.Ambiente.Nombre,
                Estado = r.Estado.ToString(),
                Personas = r.Personas,
                ClienteNombre = r.Cliente.Nombre
            })
            .ToListAsync(cancellationToken);

        return new UsuarioResumenReservasDto
        {
            Total = total,
            Confirmada = confirmada,
            Cancelada = cancelada,
            Finalizada = finalizada,
            Recientes = recientes
        };
    }

    private async Task<UsuarioResumenFichajesDto> LoadFichajesAsync(
        int empleadoId,
        CancellationToken cancellationToken)
    {
        var query = _db.Fichajes.AsNoTracking().Where(f => f.EmpleadoId == empleadoId);

        var total = await query.CountAsync(cancellationToken);
        var abiertos = await query.CountAsync(f => f.SalidaUtc == null, cancellationToken);
        var cerrados = total - abiertos;
        var horasCerradas = cerrados == 0
            ? 0m
            : await query.Where(f => f.SalidaUtc != null).SumAsync(f => f.Horas ?? 0m, cancellationToken);

        var recientes = await query
            .OrderByDescending(f => f.EntradaUtc)
            .ThenByDescending(f => f.Id)
            .Take(RecientesMax)
            .Select(f => new UsuarioResumenFichajeRecienteDto
            {
                Id = f.Id,
                EntradaUtc = f.EntradaUtc,
                SalidaUtc = f.SalidaUtc,
                Horas = f.Horas
            })
            .ToListAsync(cancellationToken);

        return new UsuarioResumenFichajesDto
        {
            Total = total,
            Cerrados = cerrados,
            Abiertos = abiertos,
            HorasCerradas = horasCerradas,
            Recientes = recientes
        };
    }

    private async Task<UsuarioResumenLiquidacionesRecibidasDto> LoadLiquidacionesRecibidasAsync(
        int empleadoId,
        CancellationToken cancellationToken)
    {
        var query = _db.Liquidaciones.AsNoTracking().Where(l => l.EmpleadoId == empleadoId);

        var total = await query.CountAsync(cancellationToken);
        var montoTotal = total == 0
            ? 0m
            : await query.SumAsync(l => l.Monto, cancellationToken);

        var recientes = await query
            .OrderByDescending(l => l.GeneradaEnUtc)
            .ThenByDescending(l => l.Id)
            .Take(RecientesMax)
            .Select(l => new UsuarioResumenLiquidacionRecibidaRecienteDto
            {
                Id = l.Id,
                PeriodoDesde = l.PeriodoDesde,
                PeriodoHasta = l.PeriodoHasta,
                Horas = l.Horas,
                Monto = l.Monto,
                GeneradaEnUtc = l.GeneradaEnUtc
            })
            .ToListAsync(cancellationToken);

        return new UsuarioResumenLiquidacionesRecibidasDto
        {
            Total = total,
            MontoTotal = montoTotal,
            Recientes = recientes
        };
    }

    private async Task<UsuarioResumenMovimientosStockDto> LoadMovimientosAsync(
        int usuarioId,
        CancellationToken cancellationToken)
    {
        var query = _db.MovimientosStock.AsNoTracking().Where(m => m.RegistradoPorUsuarioId == usuarioId);

        var total = await query.CountAsync(cancellationToken);
        var entradas = await query.CountAsync(m => m.Tipo == TipoMovimientoStock.Entrada, cancellationToken);
        var salidas = await query.CountAsync(m => m.Tipo == TipoMovimientoStock.Salida, cancellationToken);

        var recientes = await query
            .OrderByDescending(m => m.FechaUtc)
            .ThenByDescending(m => m.Id)
            .Take(RecientesMax)
            .Select(m => new UsuarioResumenMovimientoRecienteDto
            {
                Id = m.Id,
                StockItemNombre = m.StockItem.Nombre,
                Tipo = m.Tipo.ToString(),
                Cantidad = m.Cantidad,
                FechaUtc = m.FechaUtc
            })
            .ToListAsync(cancellationToken);

        return new UsuarioResumenMovimientosStockDto
        {
            Total = total,
            Entradas = entradas,
            Salidas = salidas,
            Recientes = recientes
        };
    }

    private async Task<UsuarioResumenLiquidacionesGeneradasDto> LoadLiquidacionesGeneradasAsync(
        int usuarioId,
        CancellationToken cancellationToken)
    {
        var query = _db.Liquidaciones.AsNoTracking().Where(l => l.GeneradaPorUsuarioId == usuarioId);

        var total = await query.CountAsync(cancellationToken);
        var montoTotal = total == 0
            ? 0m
            : await query.SumAsync(l => l.Monto, cancellationToken);

        var recientes = await query
            .OrderByDescending(l => l.GeneradaEnUtc)
            .ThenByDescending(l => l.Id)
            .Take(RecientesMax)
            .Select(l => new UsuarioResumenLiquidacionGeneradaRecienteDto
            {
                Id = l.Id,
                EmpleadoNombre = l.Empleado != null ? l.Empleado.Nombre : string.Empty,
                PeriodoDesde = l.PeriodoDesde,
                PeriodoHasta = l.PeriodoHasta,
                Monto = l.Monto,
                GeneradaEnUtc = l.GeneradaEnUtc
            })
            .ToListAsync(cancellationToken);

        return new UsuarioResumenLiquidacionesGeneradasDto
        {
            Total = total,
            MontoTotal = montoTotal,
            Recientes = recientes
        };
    }

    private async Task<UsuarioResumenHistoriaDto> LoadHistoriaAsync(
        int usuarioId,
        CancellationToken cancellationToken)
    {
        var historia = await _db.HistoriaRestaurante
            .AsNoTracking()
            .Where(h => h.Id == 1)
            .Select(h => new { h.ActualizadoPorUsuarioId, h.ActualizadoUtc })
            .FirstOrDefaultAsync(cancellationToken);

        var esUltimoEditor = historia?.ActualizadoPorUsuarioId == usuarioId;
        return new UsuarioResumenHistoriaDto
        {
            EsUltimoEditor = esUltimoEditor,
            ActualizadoUtc = esUltimoEditor ? historia?.ActualizadoUtc : null
        };
    }
}
