using PatioElOlvidado.Application.DTOs.Usuarios;
using PatioElOlvidado.Application.Interfaces;

namespace PatioElOlvidado.Application.Services;

/// <summary>
/// Consulta de resumen de actividad por cuenta (solo Admin vía controller).
/// No infla UsuarioService. Atribución por CreadoPorUsuarioId / RegistradoPor / GeneradaPor.
/// </summary>
public class UsuarioResumenService : IUsuarioResumenService
{
    private readonly IUsuarioResumenRepository _resumen;

    public UsuarioResumenService(IUsuarioResumenRepository resumen)
    {
        _resumen = resumen;
    }

    public Task<UsuarioResumenDto?> GetByUsuarioIdAsync(
        int usuarioId,
        CancellationToken cancellationToken = default)
        => _resumen.GetResumenAsync(usuarioId, cancellationToken);
}
