namespace PatioElOlvidado.Application.DTOs.Promociones;

public class PromocionDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public string Tipo { get; set; } = string.Empty;
    /// <summary>Cliente | General.</summary>
    public string Alcance { get; set; } = string.Empty;
    public int ComprasCada { get; set; }
    public List<PromocionProductoDto> Productos { get; set; } = [];
    public DateOnly VigenteDesde { get; set; }
    public DateOnly VigenteHasta { get; set; }
    public bool Activo { get; set; }
    /// <summary>Compras cobradas de la ficha. Null en el catálogo de Admin.</summary>
    public int? ComprasCompletadas { get; set; }
    /// <summary>Múltiplo en el que quedó activa para el cliente. Null en el catálogo de Admin.</summary>
    public int? ComprasAlActivar { get; set; }
    /// <summary>True si el Cliente ya tiene un pedido no cancelado con esta promoción. False en el catálogo de Admin.</summary>
    public bool YaReclamada { get; set; }
}
