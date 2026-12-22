using PatioElOlvidado.Application.DTOs.Pagos;

namespace PatioElOlvidado.Application.DTOs.Caja;

/// <summary>
/// GET /api/caja y GET /api/caja/hoy. Totales de <see cref="CajaDiaDto"/> más listados de solo lectura.
/// Reportes Caja y exports siguen usando <see cref="CajaDiaDto"/>.
/// </summary>
public class CajaDiaDetalleDto : CajaDiaDto
{
    public IReadOnlyList<CajaProductoVendidoDto> Productos { get; set; } = Array.Empty<CajaProductoVendidoDto>();
    public IReadOnlyList<CajaVentaCobradaDto> Ventas { get; set; } = Array.Empty<CajaVentaCobradaDto>();
}

/// <summary>Producto vendido en pedidos Cobrado del día. Sin ranking.</summary>
public class CajaProductoVendidoDto
{
    public int ProductoId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public int CantidadVendida { get; set; }
    public decimal ImporteLineas { get; set; }
}

/// <summary>Pedido Cobrado cuya fecha de cobro cae en el día UTC de caja.</summary>
public class CajaVentaCobradaDto
{
    public int PedidoId { get; set; }
    public string Tipo { get; set; } = string.Empty;
    /// <summary>Número de catálogo si Local legado con mesa. Null si ParaLlevar o sin mesa. Legado.</summary>
    public int? MesaNumero { get; set; }
    /// <summary>Local 1..100. Null en ParaLlevar o Local legado sin personas.</summary>
    public int? Personas { get; set; }
    public decimal Total { get; set; }
    public DateTime FechaCobro { get; set; }
    public IReadOnlyList<CajaVentaLineaDto> Lineas { get; set; } = Array.Empty<CajaVentaLineaDto>();
    public IReadOnlyList<CajaVentaPagoDto> Pagos { get; set; } = Array.Empty<CajaVentaPagoDto>();
}

public class CajaVentaLineaDto
{
    public int Cantidad { get; set; }
    public string Producto { get; set; } = string.Empty;
    public decimal PrecioUnitario { get; set; }
    public decimal Importe { get; set; }
}

/// <summary>Pago Completado del pedido. Anulado no se lista.</summary>
public class CajaVentaPagoDto
{
    public string Metodo { get; set; } = string.Empty;
    public decimal Monto { get; set; }
    public DateTime Fecha { get; set; }
}
