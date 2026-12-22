namespace PatioElOlvidado.Application.DTOs.Reservas;

public class ReservaFilterQuery
{
    public DateOnly? Fecha { get; set; }
    public int? AmbienteId { get; set; }
    public int? ClienteId { get; set; }
    public TimeOnly? HoraDesde { get; set; }
    public TimeOnly? HoraHasta { get; set; }
}
