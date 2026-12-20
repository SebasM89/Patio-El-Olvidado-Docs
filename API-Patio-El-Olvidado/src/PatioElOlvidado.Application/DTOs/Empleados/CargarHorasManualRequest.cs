namespace PatioElOlvidado.Application.DTOs.Empleados;

/// <summary>RF-06 — Carga manual de horas (solo Admin). Fecha UTC y cantidad.</summary>
public class CargarHorasManualRequest
{
    public DateOnly Fecha { get; set; }
    public decimal Horas { get; set; }
}
