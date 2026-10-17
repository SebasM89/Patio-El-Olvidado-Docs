namespace PatioElOlvidado.Application.DTOs.Auth;

/// <summary>Claims esenciales del id_token de Google tras validación.</summary>
public class GoogleIdTokenInfo
{
    public string Subject { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool EmailVerified { get; set; }
    public string? Name { get; set; }
}
