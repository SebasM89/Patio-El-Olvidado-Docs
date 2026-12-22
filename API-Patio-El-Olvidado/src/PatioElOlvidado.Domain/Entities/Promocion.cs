namespace PatioElOlvidado.Domain.Entities;

/// <summary>
/// Catálogo de promociones por tipo y por cada cuántas compras cobradas se activan.
/// Sin ROWVERSION y sin lógica de descuento. La baja es lógica (Activo = false).
/// </summary>
public class Promocion
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    /// <summary>Comida | Bebida | Picada | Comida y bebida</summary>
    public string Tipo { get; set; } = string.Empty;
    /// <summary>Entero &gt;= 1. El cliente la ve cuando sus compras cobradas son múltiplo positivo de este valor.</summary>
    public int ComprasCada { get; set; }
    /// <summary>Comidas activas del menú incluidas. Vacío solo en filas anteriores a la edición.</summary>
    public ICollection<PromocionProducto> Productos { get; set; } = new List<PromocionProducto>();
    public DateOnly VigenteDesde { get; set; }
    public DateOnly VigenteHasta { get; set; }
    public bool Activo { get; set; } = true;
}
