using PatioElOlvidado.Application.DTOs.Usuarios;

namespace PatioElOlvidado.Application.Interfaces;

public interface IUsuarioResumenService
{
    /// <summary>Resumen de actividad de la cuenta. Null si el usuario no existe.</summary>
    Task<UsuarioResumenDto?> GetByUsuarioIdAsync(int usuarioId, CancellationToken cancellationToken = default);
}
