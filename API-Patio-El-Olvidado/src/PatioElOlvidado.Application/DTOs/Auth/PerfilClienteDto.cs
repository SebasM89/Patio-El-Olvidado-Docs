namespace PatioElOlvidado.Application.DTOs.Auth;

public class PerfilClienteDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Rol { get; set; } = string.Empty;
    public string AuthProvider { get; set; } = string.Empty;
    public bool PuedeCambiarPassword { get; set; }
    public bool PuedeCambiarEmail { get; set; }
    public bool TieneFicha { get; set; }
    public string? Telefono { get; set; }
    public int? Visitas { get; set; }
}
