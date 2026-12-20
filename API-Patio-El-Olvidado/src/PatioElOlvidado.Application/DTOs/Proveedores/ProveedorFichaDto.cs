namespace PatioElOlvidado.Application.DTOs.Proveedores;

/// <summary>
/// Ficha de proveedor: catálogo + nombres de productos asociados.
/// Sin datos de inventario (saldo, unidad, historial) ni precio o pagos.
/// </summary>
public class ProveedorFichaDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Contacto { get; set; }
    public string? Telefono { get; set; }
    public string? Email { get; set; }
    public string? Notas { get; set; }
    public bool Activo { get; set; }
    public IReadOnlyList<ProveedorFichaItemDto> Items { get; set; } = Array.Empty<ProveedorFichaItemDto>();
}

/// <summary>
/// Producto asociado por habitual (<c>StockItems.ProveedorId</c>) o por al menos una entrada de este proveedor.
/// </summary>
public class ProveedorFichaItemDto
{
    public int StockItemId { get; set; }
    public string Nombre { get; set; } = string.Empty;
}
