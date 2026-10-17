namespace PatioElOlvidado.Domain.Entities;

public class Usuario
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    /// <summary>Obligatorio si AuthProvider es Local o LocalAndGoogle; null permitido solo para Google puro.</summary>
    public string? PasswordHash { get; set; }
    /// <summary>Subject (sub) de Google OpenID. Único cuando no es null.</summary>
    public string? GoogleSub { get; set; }
    /// <summary>Local | Google | LocalAndGoogle. Default Local.</summary>
    public string AuthProvider { get; set; } = Enums.AuthProvider.Local;
    public int RolId { get; set; }
    public string Estado { get; set; } = "Activo";
    public DateTime? UltimoAcceso { get; set; }
    public int IntentosFallidos { get; set; }
    public DateTime? BloqueadoHasta { get; set; }

    public Rol Rol { get; set; } = null!;
    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
    public ICollection<PasswordResetToken> PasswordResetTokens { get; set; } = new List<PasswordResetToken>();
}
