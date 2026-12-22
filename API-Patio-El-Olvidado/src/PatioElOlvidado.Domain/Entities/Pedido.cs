namespace PatioElOlvidado.Domain.Entities;

public class Pedido
{
    public int Id { get; set; }
    /// <summary>Local | ParaLlevar</summary>
    public string Tipo { get; set; } = string.Empty;
    /// <summary>EnPreparacion | Listo | Entregado | Cobrado | Cancelado</summary>
    public string Estado { get; set; } = string.Empty;
    /// <summary>Interno: EnPreparacion | Listo | Entregado. Snapshot al pasar a Cobrado. No va a PedidoDto.</summary>
    public string? EstadoAntesDeCobrado { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Total { get; set; }
    /// <summary>Opcional: pedido anónimo / sin fidelizar.</summary>
    public int? ClienteId { get; set; }
    /// <summary>True cuando el cobro completo ya incrementó Cliente.Visitas (idempotente).</summary>
    public bool VisitaContabilizada { get; set; }
    public int CreadoPorUsuarioId { get; set; }
    public DateTime FechaCreacion { get; set; }
    /// <summary>Legado: pedidos nuevos persisten null. Local legado puede tener mesa; ParaLlevar siempre null.</summary>
    public int? MesaId { get; set; }
    /// <summary>Local: 1..100 en altas nuevas; legado Local puede quedar null. ParaLlevar siempre null.</summary>
    public int? Personas { get; set; }
    /// <summary>Opcional. No modifica subtotal ni total.</summary>
    public int? PromocionId { get; set; }

    public Cliente? Cliente { get; set; }
    public Promocion? Promocion { get; set; }
    public Usuario CreadoPorUsuario { get; set; } = null!;
    public Mesa? Mesa { get; set; }
    public ICollection<DetallePedido> Detalles { get; set; } = new List<DetallePedido>();
    public ICollection<Pago> Pagos { get; set; } = new List<Pago>();
}
