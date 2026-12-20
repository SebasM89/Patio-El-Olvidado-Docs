namespace PatioElOlvidado.Domain.Entities;

/// <summary>RF-06 — Empleado vinculado opcionalmente a un usuario de cualquier rol.</summary>
public class Empleado
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    /// <summary>FK opcional legado a Puestos; obligatorio en altas nuevas.</summary>
    public int? PuestoId { get; set; }
    public string? Telefono { get; set; }
    /// <summary>Tarifa horaria (solo Admin escribe).</summary>
    public decimal TarifaHora { get; set; }
    /// <summary>Acumulado denormalizado; se incrementa al cerrar fichaje o cargar horas manuales.</summary>
    public decimal HorasTrabajadas { get; set; }
    /// <summary>Usuario de cualquier rol; se conserva al cambiar de rol. /me exige rol Empleado.</summary>
    public int? UsuarioId { get; set; }
    public bool Activo { get; set; } = true;

    public Puesto? Puesto { get; set; }
    public Usuario? Usuario { get; set; }
    public ICollection<Fichaje> Fichajes { get; set; } = new List<Fichaje>();
    public ICollection<Liquidacion> Liquidaciones { get; set; } = new List<Liquidacion>();
}
