namespace PatioElOlvidado.Application.DTOs.Inventario;

/// <summary>Nombre de proveedor visible en el filtro de Inventario. No es el catálogo.</summary>
public class ProveedorInventarioDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public bool Activo { get; set; }
}
