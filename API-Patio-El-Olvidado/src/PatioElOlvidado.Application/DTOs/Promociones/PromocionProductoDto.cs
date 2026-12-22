namespace PatioElOlvidado.Application.DTOs.Promociones;

public class PromocionProductoDto
{
    public int ProductoId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    /// <summary>Precio de lista vigente (RN-13 pedido aparte).</summary>
    public decimal Precio { get; set; }
}
