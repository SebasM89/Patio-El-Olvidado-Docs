namespace PatioElOlvidado.Application.DTOs.Usuarios;

public class CreateUsuarioRequest
{
    public string Nombre { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public int RolId { get; set; }

    /// <summary>Obligatorio si el rol es Empleado. Debe existir en Puestos.</summary>
    public int? PuestoId { get; set; }

    /// <summary>Obligatoria y &gt; 0 si el rol es Empleado. La API no inventa default.</summary>
    public decimal? TarifaHora { get; set; }

    public string? Telefono { get; set; }

    /// <summary>Ficha existente sin usuario a vincular. Si se omite, se crea una ficha nueva.</summary>
    public int? EmpleadoId { get; set; }
}
