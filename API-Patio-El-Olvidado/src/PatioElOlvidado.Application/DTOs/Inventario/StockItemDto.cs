namespace PatioElOlvidado.Application.DTOs.Inventario;

public class StockItemDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public string Unidad { get; set; } = string.Empty;
    public decimal CantidadActual { get; set; }
    public decimal StockMinimo { get; set; }
    public bool Activo { get; set; }
    public bool EnAlerta { get; set; }
    public int? ProveedorId { get; set; }
    public string? ProveedorNombre { get; set; }
    public bool? ProveedorActivo { get; set; }
    /// <summary>Proveedor de la última entrada con proveedor. No reemplaza el habitual.</summary>
    public int? UltimoProveedorEntradaId { get; set; }
    public string? UltimoProveedorEntradaNombre { get; set; }
    public bool? UltimoProveedorEntradaActivo { get; set; }
    /// <summary>Último precio de compra. Null en ítems previos.</summary>
    public decimal? PrecioCompra { get; set; }
}
