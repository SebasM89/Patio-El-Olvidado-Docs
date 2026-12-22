using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Domain.Entities;

/// <summary>
/// Evento en un ambiente. <see cref="Fecha"/> es día civil (DATE), no UTC.
/// Estado reutiliza <see cref="EstadoReserva"/> (Confirmada | Cancelada | Finalizada).
/// Sin ReservaId y sin DELETE físico.
/// </summary>
public class Evento
{
    public int Id { get; set; }
    public int ClienteId { get; set; }
    public int AmbienteId { get; set; }
    /// <summary>Día civil del restaurante. No es un instante UTC.</summary>
    public DateOnly Fecha { get; set; }
    public TimeOnly HoraInicio { get; set; }
    public TimeOnly HoraFin { get; set; }
    public int Personas { get; set; }
    public EstadoReserva Estado { get; set; }
    public int CreadoPorUsuarioId { get; set; }
    public DateTime FechaCreacion { get; set; }

    public Cliente Cliente { get; set; } = null!;
    public Ambiente Ambiente { get; set; } = null!;
    public Usuario CreadoPorUsuario { get; set; } = null!;
    public ICollection<EventoMesa> EventoMesas { get; set; } = new List<EventoMesa>();
}
