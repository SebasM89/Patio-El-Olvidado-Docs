namespace PatioElOlvidado.Application.DTOs.Pedidos;

public class CreatePedidoRequest
{
    /// <summary>Local | ParaLlevar</summary>
    public string Tipo { get; set; } = string.Empty;
    public int? ClienteId { get; set; }
    /// <summary>Legado. Se ignora: altas persisten MesaId null.</summary>
    public int? MesaId { get; set; }
    /// <summary>Local: entero 1..100. ParaLlevar se persiste null aunque el body las traiga.</summary>
    public int? Personas { get; set; }
    /// <summary>Opcional. Staff en pedidos con líneas (no altera totales); Cliente en pedido aparte sin detalles (RN-13).</summary>
    public int? PromocionId { get; set; }
    public List<DetallePedidoLineRequest> Detalles { get; set; } = new();
}
