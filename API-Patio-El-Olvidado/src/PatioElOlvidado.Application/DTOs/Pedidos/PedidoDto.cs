namespace PatioElOlvidado.Application.DTOs.Pedidos;

public class PedidoDto
{
    public int Id { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
    public decimal Subtotal { get; set; }
    public decimal Total { get; set; }
    /// <summary>Suma de pagos Completado. Anulado no suma. 0 si no hay pagos.</summary>
    public decimal MontoCobrado { get; set; }
    /// <summary>max(0, Total − MontoCobrado), 2 decimales.</summary>
    public decimal Saldo { get; set; }
    /// <summary>Subtotal − Total (RN-05 fidelización).</summary>
    public decimal DescuentoMonto { get; set; }
    public bool DescuentoAplicado { get; set; }
    public DateTime FechaCreacion { get; set; }
    public int? ClienteId { get; set; }
    public int CreadoPorUsuarioId { get; set; }
    /// <summary>Null si no hay mesa (ParaLlevar, altas nuevas o Local legado sin mesa).</summary>
    public int? MesaId { get; set; }
    /// <summary>Número de catálogo. Null si no hay mesa. Legado.</summary>
    public int? MesaNumero { get; set; }
    /// <summary>Local 1..100. Null en ParaLlevar o Local legado sin personas.</summary>
    public int? Personas { get; set; }
    public int? PromocionId { get; set; }
    public string? PromocionNombre { get; set; }
    public string? PromocionAlcance { get; set; }
    public List<DetallePedidoDto> Detalles { get; set; } = new();
}
