namespace PatioElOlvidado.Application.DTOs.Reservas;

public class UpdateReservaRequest
{
    public int AmbienteId { get; set; }
    public DateOnly Fecha { get; set; }
    public TimeOnly HoraInicio { get; set; }
    public TimeOnly HoraFin { get; set; }
    public int Personas { get; set; }
    /// <summary>Obligatorio para Admin y Empleado. El Cliente no puede cambiarlo a otra ficha.</summary>
    public int? ClienteId { get; set; }
}
