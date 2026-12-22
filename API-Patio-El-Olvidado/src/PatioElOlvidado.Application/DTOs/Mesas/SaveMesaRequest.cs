namespace PatioElOlvidado.Application.DTOs.Mesas;

public class CreateMesaRequest
{
    public int Numero { get; set; }
    public int Capacidad { get; set; }
    public string? Ubicacion { get; set; }
    public int AmbienteId { get; set; }
}

public class UpdateMesaRequest
{
    public int Numero { get; set; }
    public int Capacidad { get; set; }
    public string? Ubicacion { get; set; }
    public int AmbienteId { get; set; }
}
