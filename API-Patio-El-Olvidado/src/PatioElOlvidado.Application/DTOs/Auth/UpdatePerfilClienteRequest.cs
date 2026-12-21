namespace PatioElOlvidado.Application.DTOs.Auth;

public class UpdatePerfilClienteRequest
{
    public string Nombre { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public string? PasswordActual { get; set; }
    public string? PasswordNueva { get; set; }
}
