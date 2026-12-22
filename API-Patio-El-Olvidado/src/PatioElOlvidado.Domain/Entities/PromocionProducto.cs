namespace PatioElOlvidado.Domain.Entities;

/// <summary>
/// Comida del menú incluida en una promoción. Una fila por par promoción–producto.
/// </summary>
public class PromocionProducto
{
    public int PromocionId { get; set; }
    public Promocion Promocion { get; set; } = null!;
    public int ProductoId { get; set; }
    public Producto Producto { get; set; } = null!;
}
