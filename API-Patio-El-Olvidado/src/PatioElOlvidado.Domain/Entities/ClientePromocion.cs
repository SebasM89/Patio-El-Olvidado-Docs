namespace PatioElOlvidado.Domain.Entities;

/// <summary>
/// Vínculo materializado cuando el cliente cumple un múltiplo de ComprasCada.
/// No descuenta el pedido ni incrementa visitas. No se borra si luego deja de estar en el múltiplo.
/// </summary>
public class ClientePromocion
{
    public int Id { get; set; }
    public int ClienteId { get; set; }
    public int PromocionId { get; set; }
    /// <summary>Cantidad de compras cobradas del cliente en el último múltiplo materializado.</summary>
    public int ComprasAlActivar { get; set; }
    /// <summary>ComprasAlActivar / ComprasCada en ese momento. Siempre &gt;= 1.</summary>
    public int Ciclos { get; set; }
    public DateTime ActivadaUtc { get; set; }
    public DateTime ActualizadaUtc { get; set; }

    public Cliente? Cliente { get; set; }
    public Promocion? Promocion { get; set; }
}
