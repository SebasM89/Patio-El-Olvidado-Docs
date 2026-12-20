namespace PatioElOlvidado.Application.DTOs.Pedidos;

public class PedidoFilterQuery
{
    public string? Estado { get; set; }
    public string? Tipo { get; set; }
    public DateTime? Desde { get; set; }
    public DateTime? Hasta { get; set; }
    public int? ClienteId { get; set; }
    public int? ProductoId { get; set; }
    /// <summary>recientes (default) | antiguos. Omitido = recientes.</summary>
    public string? Orden { get; set; }
}
