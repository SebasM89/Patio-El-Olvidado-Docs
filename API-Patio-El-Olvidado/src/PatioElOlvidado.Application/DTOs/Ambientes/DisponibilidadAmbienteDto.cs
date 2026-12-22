namespace PatioElOlvidado.Application.DTOs.Ambientes;

public class DisponibilidadAmbienteDto
{
    public int AmbienteId { get; set; }
    public string AmbienteNombre { get; set; } = string.Empty;
    public int CapacidadMaxima { get; set; }
    public int PersonasOcupadas { get; set; }
    public int CapacidadDisponible { get; set; }
    public int PersonasSolicitadas { get; set; }
    public bool Alcanza { get; set; }
}
