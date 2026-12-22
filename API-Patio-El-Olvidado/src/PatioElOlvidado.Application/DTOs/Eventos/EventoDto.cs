namespace PatioElOlvidado.Application.DTOs.Eventos;

public class EventoDto
{
    public int Id { get; set; }
    public int ClienteId { get; set; }
    public string ClienteNombre { get; set; } = string.Empty;
    public int AmbienteId { get; set; }
    public string AmbienteNombre { get; set; } = string.Empty;
    public int AmbienteCapacidadMaxima { get; set; }
    public int Personas { get; set; }
    public IReadOnlyList<MesaEnEventoDto> Mesas { get; set; } = Array.Empty<MesaEnEventoDto>();
    public int CapacidadTotal { get; set; }
    public DateOnly Fecha { get; set; }
    public TimeOnly HoraInicio { get; set; }
    public TimeOnly HoraFin { get; set; }
    public string Estado { get; set; } = string.Empty;
    public int CreadoPorUsuarioId { get; set; }
    public DateTime FechaCreacion { get; set; }
}
