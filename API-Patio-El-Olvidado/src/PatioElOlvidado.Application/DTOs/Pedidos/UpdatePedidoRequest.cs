namespace PatioElOlvidado.Application.DTOs.Pedidos;

public class UpdatePedidoRequest
{
    /// <summary>Local | ParaLlevar</summary>
    public string Tipo { get; set; } = string.Empty;
    public int? ClienteId { get; set; }
    /// <summary>Legado. Se ignora: la edición persiste MesaId null.</summary>
    public int? MesaId { get; set; }
    /// <summary>Local: entero 1..100. ParaLlevar se persiste null aunque el body las traiga.</summary>
    public int? Personas { get; set; }
    /// <summary>Opcional. Solo personal. No cambia el total.</summary>
    public int? PromocionId { get; set; }
    public List<DetallePedidoLineRequest> Detalles { get; set; } = new();
}
