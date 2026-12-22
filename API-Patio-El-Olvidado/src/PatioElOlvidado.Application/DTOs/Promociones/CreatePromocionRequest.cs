using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Application.DTOs.Promociones;

public class CreatePromocionRequest
{
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public string Tipo { get; set; } = string.Empty;
    /// <summary>Cliente | General. Por defecto Cliente.</summary>
    public string Alcance { get; set; } = PromocionAlcance.Cliente;
    public int ComprasCada { get; set; }
    public List<int> ProductoIds { get; set; } = [];
    public DateOnly VigenteDesde { get; set; }
    public DateOnly VigenteHasta { get; set; }
}
