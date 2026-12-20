namespace PatioElOlvidado.Application.DTOs.Empleados;

public class UpdateEmpleadoRequest
{
    public string Nombre { get; set; } = string.Empty;
    /// <summary>FK a Puestos. Null solo si la ficha legado no tenía puesto. Texto libre no se acepta.</summary>
    public int? PuestoId { get; set; }
    public string? Telefono { get; set; }
    public decimal TarifaHora { get; set; }
    /// <summary>Reenviar el vínculo actual. Null solo si la ficha ya estaba sin cuenta; no desvincula.</summary>
    public int? UsuarioId { get; set; }
    public bool Activo { get; set; } = true;
}
