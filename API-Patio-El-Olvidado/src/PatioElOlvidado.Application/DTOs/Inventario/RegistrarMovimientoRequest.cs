namespace PatioElOlvidado.Application.DTOs.Inventario;

public class RegistrarMovimientoRequest
{
    public string Tipo { get; set; } = string.Empty;
    public decimal Cantidad { get; set; }
    public string? Motivo { get; set; }
    /// <summary>Opcional. Solo entradas. Null deja el movimiento sin proveedor; el servidor no copia el habitual.</summary>
    public int? ProveedorId { get; set; }
    /// <summary>Obligatorio y mayor a cero en Entrada. Salida: omitido o null; un valor se rechaza.</summary>
    public decimal? PrecioCompra { get; set; }
}
