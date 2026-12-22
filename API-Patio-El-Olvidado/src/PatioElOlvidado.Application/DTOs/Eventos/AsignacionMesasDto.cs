namespace PatioElOlvidado.Application.DTOs.Eventos;

public class AsignacionMesasDto
{
    public IReadOnlyList<MesaEnEventoDto> Mesas { get; set; } = Array.Empty<MesaEnEventoDto>();
    public int CapacidadTotal { get; set; }
}
