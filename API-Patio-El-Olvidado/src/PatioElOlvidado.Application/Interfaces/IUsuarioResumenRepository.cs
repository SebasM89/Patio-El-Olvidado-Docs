using PatioElOlvidado.Application.DTOs.Usuarios;

namespace PatioElOlvidado.Application.Interfaces;

/// <summary>
/// Lecturas agregadas del resumen de actividad. Sin escrituras ni SaveChanges.
/// </summary>
public interface IUsuarioResumenRepository
{
    /// <summary>Arma el resumen. Null si el usuario no existe.</summary>
    Task<UsuarioResumenDto?> GetResumenAsync(int usuarioId, CancellationToken cancellationToken = default);
}
