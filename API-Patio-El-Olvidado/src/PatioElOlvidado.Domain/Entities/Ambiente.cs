namespace PatioElOlvidado.Domain.Entities;

/// <summary>Catálogo fijo de ambientes. Sin Activo, sin ABM y sin ROWVERSION.</summary>
public class Ambiente
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public int CapacidadMaxima { get; set; }

    public ICollection<Mesa> Mesas { get; set; } = new List<Mesa>();
    public ICollection<Reserva> Reservas { get; set; } = new List<Reserva>();
    public ICollection<Evento> Eventos { get; set; } = new List<Evento>();
}
