namespace PatioElOlvidado.Application.DTOs.Eventos;

public class UpdateEventoRequest
{
    public int ClienteId { get; set; }
    public int AmbienteId { get; set; }
    public int Personas { get; set; }
    public DateOnly Fecha { get; set; }
    public TimeOnly HoraInicio { get; set; }
    public TimeOnly HoraFin { get; set; }
}
