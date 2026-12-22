namespace PatioElOlvidado.Domain.Entities;

/// <summary>Mesa incluida en un evento. Un evento puede usar varias mesas del ambiente.</summary>
public class EventoMesa
{
    public int EventoId { get; set; }
    public int MesaId { get; set; }

    public Evento Evento { get; set; } = null!;
    public Mesa Mesa { get; set; } = null!;
}
