using PatioElOlvidado.Application.DTOs.Auth;

namespace PatioElOlvidado.Application.Interfaces;

public interface IGoogleIdTokenValidator
{
    /// <summary>Valida el id_token de Google. Devuelve null si es inválido o la audiencia no coincide.</summary>
    Task<GoogleIdTokenInfo?> ValidateAsync(string idToken, CancellationToken cancellationToken = default);
}
