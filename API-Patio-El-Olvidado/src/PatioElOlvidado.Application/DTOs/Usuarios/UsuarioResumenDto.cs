namespace PatioElOlvidado.Application.DTOs.Usuarios;

/// <summary>
/// Resumen de actividad de una cuenta. Todos los bloques se devuelven siempre
/// (ceros y listas vacías). Cliente/empleado son null si no hay ficha vinculada.
/// </summary>
public class UsuarioResumenDto
{
    public int UsuarioId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string RolNombre { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
    public DateTime? UltimoAcceso { get; set; }
    public UsuarioResumenClienteDto? Cliente { get; set; }
    public UsuarioResumenEmpleadoDto? Empleado { get; set; }
    public UsuarioResumenPedidosDto Pedidos { get; set; } = new();
    public UsuarioResumenReservasDto Reservas { get; set; } = new();
    public UsuarioResumenFichajesDto Fichajes { get; set; } = new();
    public UsuarioResumenLiquidacionesRecibidasDto LiquidacionesRecibidas { get; set; } = new();
    public UsuarioResumenMovimientosStockDto MovimientosStock { get; set; } = new();
    public UsuarioResumenLiquidacionesGeneradasDto LiquidacionesGeneradas { get; set; } = new();
    public UsuarioResumenHistoriaDto Historia { get; set; } = new();
}

public class UsuarioResumenClienteDto
{
    public int ClienteId { get; set; }
    public int Visitas { get; set; }
    public bool Activo { get; set; }
}

public class UsuarioResumenEmpleadoDto
{
    public int EmpleadoId { get; set; }
    public string PuestoNombre { get; set; } = string.Empty;
    public decimal HorasTrabajadas { get; set; }
    public decimal TarifaHora { get; set; }
    public bool Activo { get; set; }
    public bool TieneFichajeAbierto { get; set; }
}

public class UsuarioResumenPedidosDto
{
    public int Total { get; set; }
    public int EnPreparacion { get; set; }
    public int Listo { get; set; }
    public int Entregado { get; set; }
    public int Cobrado { get; set; }
    public int Cancelado { get; set; }
    /// <summary>Suma de Pedido.Total de pedidos creados por esta cuenta. No atribuye cobros.</summary>
    public decimal SumaTotalPedidos { get; set; }
    public List<UsuarioResumenPedidoRecienteDto> Recientes { get; set; } = new();
}

public class UsuarioResumenPedidoRecienteDto
{
    public int Id { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public DateTime FechaCreacion { get; set; }
}

public class UsuarioResumenReservasDto
{
    public int Total { get; set; }
    public int Confirmada { get; set; }
    public int Cancelada { get; set; }
    public int Finalizada { get; set; }
    public List<UsuarioResumenReservaRecienteDto> Recientes { get; set; } = new();
}

public class UsuarioResumenReservaRecienteDto
{
    public int Id { get; set; }
    public DateOnly Fecha { get; set; }
    public TimeOnly HoraInicio { get; set; }
    public string AmbienteNombre { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
    public int Personas { get; set; }
    public string ClienteNombre { get; set; } = string.Empty;
}

public class UsuarioResumenFichajesDto
{
    public int Total { get; set; }
    public int Cerrados { get; set; }
    public int Abiertos { get; set; }
    public decimal HorasCerradas { get; set; }
    public List<UsuarioResumenFichajeRecienteDto> Recientes { get; set; } = new();
}

public class UsuarioResumenFichajeRecienteDto
{
    public int Id { get; set; }
    public DateTime EntradaUtc { get; set; }
    public DateTime? SalidaUtc { get; set; }
    public decimal? Horas { get; set; }
}

public class UsuarioResumenLiquidacionesRecibidasDto
{
    public int Total { get; set; }
    public decimal MontoTotal { get; set; }
    public List<UsuarioResumenLiquidacionRecibidaRecienteDto> Recientes { get; set; } = new();
}

public class UsuarioResumenLiquidacionRecibidaRecienteDto
{
    public int Id { get; set; }
    public DateOnly PeriodoDesde { get; set; }
    public DateOnly PeriodoHasta { get; set; }
    public decimal Horas { get; set; }
    public decimal Monto { get; set; }
    public DateTime GeneradaEnUtc { get; set; }
}

public class UsuarioResumenMovimientosStockDto
{
    public int Total { get; set; }
    public int Entradas { get; set; }
    public int Salidas { get; set; }
    public List<UsuarioResumenMovimientoRecienteDto> Recientes { get; set; } = new();
}

public class UsuarioResumenMovimientoRecienteDto
{
    public int Id { get; set; }
    public string StockItemNombre { get; set; } = string.Empty;
    public string Tipo { get; set; } = string.Empty;
    public decimal Cantidad { get; set; }
    public DateTime FechaUtc { get; set; }
}

public class UsuarioResumenLiquidacionesGeneradasDto
{
    public int Total { get; set; }
    public decimal MontoTotal { get; set; }
    public List<UsuarioResumenLiquidacionGeneradaRecienteDto> Recientes { get; set; } = new();
}

public class UsuarioResumenLiquidacionGeneradaRecienteDto
{
    public int Id { get; set; }
    public string EmpleadoNombre { get; set; } = string.Empty;
    public DateOnly PeriodoDesde { get; set; }
    public DateOnly PeriodoHasta { get; set; }
    public decimal Monto { get; set; }
    public DateTime GeneradaEnUtc { get; set; }
}

public class UsuarioResumenHistoriaDto
{
    public bool EsUltimoEditor { get; set; }
    public DateTime? ActualizadoUtc { get; set; }
}
