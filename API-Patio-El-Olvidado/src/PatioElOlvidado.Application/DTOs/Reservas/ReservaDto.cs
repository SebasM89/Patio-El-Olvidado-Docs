namespace PatioElOlvidado.Application.DTOs.Reservas;

public class ReservaDto
{
    public int Id { get; set; }
    public int ClienteId { get; set; }
    public string ClienteNombre { get; set; } = string.Empty;
    public int AmbienteId { get; set; }
    public string AmbienteNombre { get; set; } = string.Empty;
    public DateOnly Fecha { get; set; }
    public TimeOnly HoraInicio { get; set; }
    public TimeOnly HoraFin { get; set; }
    public int Personas { get; set; }
    public string Estado { get; set; } = string.Empty;
    public int CreadoPorUsuarioId { get; set; }
    public DateTime FechaCreacion { get; set; }
}
