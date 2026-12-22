namespace PatioElOlvidado.Domain.Entities;

/// <summary>CU08 — mesa del salón. Admin da de alta y edita. Sin Activo y sin baja.</summary>
public class Mesa
{
    public int Id { get; set; }
    public int Numero { get; set; }
    public int Capacidad { get; set; }
    public string? Ubicacion { get; set; }
    public int AmbienteId { get; set; }

    public Ambiente Ambiente { get; set; } = null!;
    public ICollection<Reserva> Reservas { get; set; } = new List<Reserva>();
    public ICollection<ReservaMesa> ReservaMesas { get; set; } = new List<ReservaMesa>();
    public ICollection<EventoMesa> EventoMesas { get; set; } = new List<EventoMesa>();
    public ICollection<Pedido> Pedidos { get; set; } = new List<Pedido>();
}
