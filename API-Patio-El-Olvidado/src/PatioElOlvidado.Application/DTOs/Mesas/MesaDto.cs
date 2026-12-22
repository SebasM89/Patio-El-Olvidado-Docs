namespace PatioElOlvidado.Application.DTOs.Mesas;

public class MesaDto
{
    public int Id { get; set; }
    public int Numero { get; set; }
    public int Capacidad { get; set; }
    public string? Ubicacion { get; set; }
    public int AmbienteId { get; set; }
    public string AmbienteNombre { get; set; } = string.Empty;
}
