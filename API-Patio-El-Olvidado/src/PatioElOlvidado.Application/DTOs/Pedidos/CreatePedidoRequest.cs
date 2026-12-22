namespace PatioElOlvidado.Application.DTOs.Pedidos;

public class CreatePedidoRequest
{
    /// <summary>Local | ParaLlevar</summary>
    public string Tipo { get; set; } = string.Empty;
    public int? ClienteId { get; set; }
    /// <summary>Opcional en el body. RN-19: Local exige mesa del catálogo; ParaLlevar se persiste null.</summary>
    public int? MesaId { get; set; }
    /// <summary>Opcional. Solo personal. No cambia el total.</summary>
    public int? PromocionId { get; set; }
    public List<DetallePedidoLineRequest> Detalles { get; set; } = new();
}
