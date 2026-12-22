namespace PatioElOlvidado.Domain.Entities;

/// <summary>CU08 — mesa del salón. Admin da de alta y edita. Sin Activo y sin baja. Pedidos Local referencian Mesa; reservas y eventos no.</summary>
public class Mesa
{
    public int Id { get; set; }
    public int Numero { get; set; }
    public int Capacidad { get; set; }
    public string? Ubicacion { get; set; }
    public int AmbienteId { get; set; }

    public Ambiente Ambiente { get; set; } = null!;
    public ICollection<Pedido> Pedidos { get; set; } = new List<Pedido>();
}
