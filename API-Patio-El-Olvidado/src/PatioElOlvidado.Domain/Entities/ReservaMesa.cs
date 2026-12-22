namespace PatioElOlvidado.Domain.Entities;

/// <summary>Mesa incluida en una reserva. Una reserva puede juntar varias.</summary>
public class ReservaMesa
{
    public int ReservaId { get; set; }
    public int MesaId { get; set; }

    public Reserva Reserva { get; set; } = null!;
    public Mesa Mesa { get; set; } = null!;
}
