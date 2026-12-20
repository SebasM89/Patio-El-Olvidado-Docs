namespace PatioElOlvidado.Application.DTOs.Inventario;

public class StockItemFilterQuery
{
    public string? Q { get; set; }
    public bool? Activo { get; set; }
    public bool? EnAlerta { get; set; }
    /// <summary>Vacío = todas. Valor inválido se rechaza en el servicio.</summary>
    public string? Unidad { get; set; }
    /// <summary>Habitual o proveedor de alguna entrada. Null = todos.</summary>
    public int? ProveedorId { get; set; }
}
