namespace PatioElOlvidado.Application.DTOs.Inventario;

public class CreateStockItemRequest
{
    public string Nombre { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public string Unidad { get; set; } = string.Empty;
    public decimal StockMinimo { get; set; }
    public decimal CantidadInicial { get; set; }
    public bool Activo { get; set; } = true;
    /// <summary>Proveedor habitual obligatorio en el alta. El movimiento Alta inicial lleva el mismo id. Otro vale para minorista o compra ocasional.</summary>
    public int? ProveedorId { get; set; }
    /// <summary>Precio unitario de compra en la unidad del ítem. Obligatorio y mayor a cero en el alta.</summary>
    public decimal? PrecioCompra { get; set; }
}
