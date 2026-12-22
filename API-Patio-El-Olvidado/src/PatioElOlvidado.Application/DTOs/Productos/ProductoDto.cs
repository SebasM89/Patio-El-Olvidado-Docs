namespace PatioElOlvidado.Application.DTOs.Productos;

public class ProductoDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public decimal Precio { get; set; }
    public string Categoria { get; set; } = string.Empty;
    public string? Imagen { get; set; }
    public string? Etiquetas { get; set; }
    public bool Activo { get; set; }
    /// <summary>
    /// Cantidad de promociones activas pasadas a inactivas al desactivar este producto.
    /// 0 en consulta, alta y edición que no da de baja.
    /// </summary>
    public int PromocionesDesactivadas { get; set; }
}
