namespace PatioElOlvidado.Application.DTOs.Reservas;

public class ReservaDto
{
    public int Id { get; set; }
    public int ClienteId { get; set; }
    public string ClienteNombre { get; set; } = string.Empty;
    /// <summary>Mesa de menor número del grupo.</summary>
    public int MesaId { get; set; }
    public int MesaNumero { get; set; }
    public IReadOnlyList<MesaEnReservaDto> Mesas { get; set; } = Array.Empty<MesaEnReservaDto>();
    public int CapacidadTotal { get; set; }
    public int AmbienteId { get; set; }
    public DateOnly Fecha { get; set; }
    public TimeOnly HoraInicio { get; set; }
    public TimeOnly HoraFin { get; set; }
    public int Personas { get; set; }
    public string Estado { get; set; } = string.Empty;
    public int CreadoPorUsuarioId { get; set; }
    public DateTime FechaCreacion { get; set; }
}
