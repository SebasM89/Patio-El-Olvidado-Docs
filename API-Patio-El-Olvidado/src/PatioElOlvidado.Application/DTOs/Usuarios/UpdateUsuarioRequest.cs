namespace PatioElOlvidado.Application.DTOs.Usuarios;

public class UpdateUsuarioRequest
{
    public string Nombre { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int RolId { get; set; }
    public string? Password { get; set; }

    /// <summary>Obligatorio al promover a Empleado si la cuenta aún no tiene ficha vinculada.</summary>
    public int? PuestoId { get; set; }

    /// <summary>Obligatoria y &gt; 0 al promover a Empleado si la cuenta aún no tiene ficha vinculada.</summary>
    public decimal? TarifaHora { get; set; }

    public string? Telefono { get; set; }

    /// <summary>Ficha existente sin usuario a vincular al promover si la cuenta no tiene ficha. Si se omite, se crea una ficha nueva. Si ya hay ficha y el id es distinto → 409.</summary>
    public int? EmpleadoId { get; set; }
}
