namespace PatioElOlvidado.Application.DTOs.Pedidos;

public class PromocionDisponibleDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Tipo { get; set; } = string.Empty;
    /// <summary>Cliente | General</summary>
    public string Alcance { get; set; } = string.Empty;
    public int ComprasCada { get; set; }
}
