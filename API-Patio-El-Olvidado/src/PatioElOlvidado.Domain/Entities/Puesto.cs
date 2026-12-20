namespace PatioElOlvidado.Domain.Entities;

/// <summary>Catálogo de puestos de empleados. Sin Activo y sin ABM.</summary>
public class Puesto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;

    public ICollection<Empleado> Empleados { get; set; } = new List<Empleado>();
}
