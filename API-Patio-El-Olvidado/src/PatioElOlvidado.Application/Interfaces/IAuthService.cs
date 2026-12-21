using PatioElOlvidado.Application.DTOs.Auth;

namespace PatioElOlvidado.Application.Interfaces;

public interface IAuthService
{
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<AuthResponse> LoginWithGoogleAsync(GoogleLoginRequest request, CancellationToken cancellationToken = default);
    Task<AuthResponse> RefreshAsync(RefreshRequest request, CancellationToken cancellationToken = default);
    Task LogoutAsync(LogoutRequest request, CancellationToken cancellationToken = default);
    Task<MessageResponse> ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken = default);
    Task<MessageResponse> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default);
    Task<PerfilClienteDto> GetPerfilClienteAsync(int usuarioId, CancellationToken cancellationToken = default);
    Task<PerfilClienteDto> UpdatePerfilClienteAsync(int usuarioId, UpdatePerfilClienteRequest request, CancellationToken cancellationToken = default);
}
