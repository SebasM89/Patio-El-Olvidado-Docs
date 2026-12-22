namespace PatioElOlvidado.Application.DTOs.Eventos;

public class CambiarEstadoEventoRequest
{
    /// <summary>Cancelada | Finalizada</summary>
    public string Estado { get; set; } = string.Empty;
}
