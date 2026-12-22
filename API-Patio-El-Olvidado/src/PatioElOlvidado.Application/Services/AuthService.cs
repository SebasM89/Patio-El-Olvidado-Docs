using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Auth;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Application.Options;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Application.Services;

public class AuthService : IAuthService
{
    private const int MaxFailedAttempts = 3;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PasswordResetTokenLifetime = TimeSpan.FromHours(1);
    private const string TelefonoPlaceholderGoogle = "N/A";

    private readonly IUsuarioRepository _usuarios;
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IPasswordResetTokenRepository _passwordResetTokens;
    private readonly IClienteRepository _clientes;
    private readonly IProveedorRepository _proveedores;
    private readonly IEmpleadoRepository _empleados;
    private readonly IRolRepository _roles;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly IEmailSender _emailSender;
    private readonly IGoogleIdTokenValidator _googleIdTokenValidator;
    private readonly JwtOptions _jwtOptions;

    public AuthService(
        IUsuarioRepository usuarios,
        IRefreshTokenRepository refreshTokens,
        IPasswordResetTokenRepository passwordResetTokens,
        IClienteRepository clientes,
        IProveedorRepository proveedores,
        IEmpleadoRepository empleados,
        IRolRepository roles,
        IUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        IJwtTokenService jwtTokenService,
        IEmailSender emailSender,
        IGoogleIdTokenValidator googleIdTokenValidator,
        IOptions<JwtOptions> jwtOptions)
    {
        _usuarios = usuarios;
        _refreshTokens = refreshTokens;
        _passwordResetTokens = passwordResetTokens;
        _clientes = clientes;
        _proveedores = proveedores;
        _empleados = empleados;
        _roles = roles;
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _jwtTokenService = jwtTokenService;
        _emailSender = emailSender;
        _googleIdTokenValidator = googleIdTokenValidator;
        _jwtOptions = jwtOptions.Value;
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var usuario = await _usuarios.GetByEmailAsync(email, cancellationToken)
            ?? throw new AuthException("Credenciales inválidas.", 401);

        if (usuario.Estado == UsuarioEstado.Inactivo)
            throw new AuthException("Usuario inactivo.", 403);

        if (usuario.BloqueadoHasta is not null && usuario.BloqueadoHasta > DateTime.UtcNow)
            throw new AuthException("Cuenta bloqueada temporalmente. Intente nuevamente en unos segundos.", 423);

        if (string.IsNullOrEmpty(usuario.PasswordHash))
            throw new AuthException("Credenciales inválidas.", 401);

        if (!_passwordHasher.Verify(request.Password, usuario.PasswordHash))
        {
            usuario.IntentosFallidos++;
            if (usuario.IntentosFallidos >= MaxFailedAttempts)
            {
                usuario.BloqueadoHasta = DateTime.UtcNow.Add(LockoutDuration);
                usuario.IntentosFallidos = 0;
            }

            await _usuarios.UpdateAsync(usuario, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            throw new AuthException("Credenciales inválidas.", 401);
        }

        usuario.IntentosFallidos = 0;
        usuario.BloqueadoHasta = null;
        usuario.UltimoAcceso = DateTime.UtcNow;
        await _usuarios.UpdateAsync(usuario, cancellationToken);

        return await IssueTokensAsync(usuario, cancellationToken);
    }

    public async Task<AuthResponse> LoginWithGoogleAsync(GoogleLoginRequest request, CancellationToken cancellationToken = default)
    {
        var payload = await _googleIdTokenValidator.ValidateAsync(request.IdToken, cancellationToken)
            ?? throw new AuthException("Token de Google inválido.", 401);

        if (!payload.EmailVerified)
            throw new AuthException("El email de Google no está verificado.", 401);

        if (string.IsNullOrWhiteSpace(payload.Email) || string.IsNullOrWhiteSpace(payload.Subject))
            throw new AuthException("Token de Google inválido.", 401);

        var email = payload.Email.Trim().ToLowerInvariant();
        var googleSub = payload.Subject.Trim();

        var usuario = await _usuarios.GetByGoogleSubAsync(googleSub, cancellationToken);

        if (usuario is null)
        {
            usuario = await _usuarios.GetByEmailAsync(email, cancellationToken);
            if (usuario is not null)
            {
                LinkGoogleAccount(usuario, googleSub);
                await _usuarios.UpdateAsync(usuario, cancellationToken);
            }
            else
            {
                usuario = await RegisterGoogleClienteAsync(payload, email, googleSub, cancellationToken);
            }
        }

        if (usuario.Estado == UsuarioEstado.Inactivo)
            throw new AuthException("Usuario inactivo.", 403);

        // RN-02 no aplica a fallos Google: no incrementar IntentosFallidos ni bloquear.
        usuario.IntentosFallidos = 0;
        usuario.BloqueadoHasta = null;
        usuario.UltimoAcceso = DateTime.UtcNow;
        await _usuarios.UpdateAsync(usuario, cancellationToken);

        return await IssueTokensAsync(usuario, cancellationToken);
    }

    public async Task<AuthResponse> RefreshAsync(RefreshRequest request, CancellationToken cancellationToken = default)
    {
        var stored = await _refreshTokens.GetByTokenAsync(request.RefreshToken, cancellationToken)
            ?? throw new AuthException("Refresh token inválido.", 401);

        if (!stored.IsActive)
            throw new AuthException("Refresh token expirado o revocado.", 401);

        var usuario = stored.Usuario;
        if (usuario.Estado == UsuarioEstado.Inactivo)
            throw new AuthException("Usuario inactivo.", 403);

        stored.RevokedAt = DateTime.UtcNow;
        var newRefreshValue = _jwtTokenService.CreateRefreshTokenValue();
        stored.ReplacedByToken = newRefreshValue;
        await _refreshTokens.UpdateAsync(stored, cancellationToken);

        var (accessToken, accessExpires) = _jwtTokenService.CreateAccessToken(usuario);
        var refreshEntity = new RefreshToken
        {
            UsuarioId = usuario.Id,
            Token = newRefreshValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(_jwtOptions.RefreshTokenDays)
        };
        await _refreshTokens.AddAsync(refreshEntity, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new AuthResponse
        {
            AccessToken = accessToken,
            RefreshToken = newRefreshValue,
            AccessTokenExpiresAt = accessExpires,
            Usuario = MapUsuario(usuario)
        };
    }

    public async Task LogoutAsync(LogoutRequest request, CancellationToken cancellationToken = default)
    {
        var stored = await _refreshTokens.GetByTokenAsync(request.RefreshToken, cancellationToken);
        if (stored is null || !stored.IsActive)
            return;

        stored.RevokedAt = DateTime.UtcNow;
        await _refreshTokens.UpdateAsync(stored, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<MessageResponse> ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken = default)
    {
        const string genericMessage = "Si el email existe, recibirás instrucciones para restablecer la contraseña.";
        var email = request.Email.Trim().ToLowerInvariant();
        var usuario = await _usuarios.GetByEmailAsync(email, cancellationToken);

        // Google-only: no hay contraseña local; respuesta genérica sin enviar correo.
        if (usuario is not null
            && usuario.Estado != UsuarioEstado.Inactivo
            && !string.Equals(usuario.AuthProvider, AuthProvider.Google, StringComparison.Ordinal))
        {
            await _passwordResetTokens.InvalidateActiveTokensAsync(usuario.Id, cancellationToken);

            var tokenValue = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
            var resetToken = new PasswordResetToken
            {
                UsuarioId = usuario.Id,
                Token = tokenValue,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.Add(PasswordResetTokenLifetime)
            };
            await _passwordResetTokens.AddAsync(resetToken, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            var body = $"Usá este token para restablecer tu contraseña (válido 1 hora):{Environment.NewLine}{tokenValue}";
            await _emailSender.SendAsync(usuario.Email, "Restablecer contraseña — Patio El Olvidado", body, cancellationToken);
        }

        return new MessageResponse { Message = genericMessage };
    }

    public async Task<PerfilClienteDto> GetPerfilClienteAsync(
        int usuarioId,
        CancellationToken cancellationToken = default)
    {
        var usuario = await RequireClienteAsync(usuarioId, cancellationToken);
        var ficha = await _clientes.GetByUsuarioIdAsync(usuarioId, cancellationToken);
        return MapPerfil(usuario, ficha);
    }

    public async Task<PerfilClienteDto> UpdatePerfilClienteAsync(
        int usuarioId,
        UpdatePerfilClienteRequest request,
        CancellationToken cancellationToken = default)
    {
        var usuario = await RequireClienteAsync(usuarioId, cancellationToken);
        var ficha = await _clientes.GetByUsuarioIdAsync(usuarioId, cancellationToken);

        var nombre = request.Nombre.Trim();
        var email = request.Email.Trim().ToLowerInvariant();
        var puedeCambiarEmail = string.Equals(usuario.AuthProvider, AuthProvider.Local, StringComparison.Ordinal);

        if (!puedeCambiarEmail && !string.Equals(usuario.Email, email, StringComparison.OrdinalIgnoreCase))
            throw new AppException("El email de una cuenta Google no se puede cambiar.", 400);

        if (puedeCambiarEmail
            && (await _usuarios.EmailExistsAsync(email, usuario.Id, cancellationToken)
                || await _proveedores.EmailExistsAsync(email, cancellationToken: cancellationToken)))
            throw new AppException("Ese email ya está cargado en el sistema.", 409);

        if (ficha is not null)
        {
            var telefono = request.Telefono?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(telefono))
                throw new AppException("El teléfono es obligatorio.", 400);
            if (!telefono.All(char.IsDigit))
                throw new AppException("El teléfono solo puede contener números.", 400);
            if (telefono.Length > 10)
                throw new AppException("El teléfono no puede superar 10 dígitos.", 400);

            await ContactoUnicidad.EnsureTelefonoLibreAsync(
                telefono,
                ficha.Telefono,
                _clientes,
                _proveedores,
                _empleados,
                excludeClienteId: ficha.Id,
                cancellationToken: cancellationToken);

            if (!string.IsNullOrWhiteSpace(email)
                && await _clientes.EmailExistsAsync(email, ficha.Id, cancellationToken))
                throw new AppException("Ya existe un cliente con ese email.", 409);

            ficha.Nombre = nombre;
            ficha.Telefono = telefono;
            ficha.Email = email;
            await _clientes.UpdateAsync(ficha, cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(request.PasswordNueva))
        {
            if (string.IsNullOrEmpty(usuario.PasswordHash))
                throw new AppException("Esta cuenta entra con Google y no tiene contraseña local.", 400);
            if (string.IsNullOrWhiteSpace(request.PasswordActual)
                || !_passwordHasher.Verify(request.PasswordActual, usuario.PasswordHash))
                throw new AppException("La contraseña actual no es correcta.", 400);
            if (request.PasswordNueva.Trim().Length < 8)
                throw new AppException("La contraseña debe tener al menos 8 caracteres.", 400);

            usuario.PasswordHash = _passwordHasher.Hash(request.PasswordNueva);
        }

        usuario.Nombre = nombre;
        if (puedeCambiarEmail)
            usuario.Email = email;

        await _usuarios.UpdateAsync(usuario, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return MapPerfil(usuario, ficha);
    }

    public async Task<MessageResponse> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default)
    {
        var resetToken = await _passwordResetTokens.GetByTokenAsync(request.Token, cancellationToken)
            ?? throw new AuthException("Token de restablecimiento inválido o expirado.", 400);

        if (!resetToken.IsValid)
            throw new AuthException("Token de restablecimiento inválido o expirado.", 400);

        var usuario = resetToken.Usuario;
        usuario.PasswordHash = _passwordHasher.Hash(request.NewPassword);
        if (string.Equals(usuario.AuthProvider, AuthProvider.Google, StringComparison.Ordinal))
            usuario.AuthProvider = AuthProvider.LocalAndGoogle;

        usuario.IntentosFallidos = 0;
        usuario.BloqueadoHasta = null;
        resetToken.UsedAt = DateTime.UtcNow;

        await _usuarios.UpdateAsync(usuario, cancellationToken);
        await _passwordResetTokens.UpdateAsync(resetToken, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new MessageResponse { Message = "Contraseña actualizada correctamente." };
    }

    private async Task<Usuario> RegisterGoogleClienteAsync(
        GoogleIdTokenInfo payload,
        string email,
        string googleSub,
        CancellationToken cancellationToken)
    {
        var rolCliente = await _roles.GetByNombreAsync(RolesSistema.Cliente, cancellationToken)
            ?? throw new AuthException("Rol Cliente no configurado.", 500);

        var nombre = string.IsNullOrWhiteSpace(payload.Name)
            ? email.Split('@')[0]
            : payload.Name.Trim();

        var usuario = new Usuario
        {
            Nombre = nombre,
            Email = email,
            PasswordHash = null,
            GoogleSub = googleSub,
            AuthProvider = AuthProvider.Google,
            RolId = rolCliente.Id,
            Rol = rolCliente,
            Estado = UsuarioEstado.Activo,
            IntentosFallidos = 0
        };

        await _usuarios.AddAsync(usuario, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var cliente = new Cliente
        {
            Nombre = nombre,
            Telefono = TelefonoPlaceholderGoogle,
            Email = email,
            UsuarioId = usuario.Id,
            Activo = true,
            Visitas = 0
        };
        await _clientes.AddAsync(cliente, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return usuario;
    }

    private static void LinkGoogleAccount(Usuario usuario, string googleSub)
    {
        usuario.GoogleSub = googleSub;
        // Conserva Rol; sin elevación. Local/LocalAndGoogle con hash → LocalAndGoogle; sin hash → Google.
        usuario.AuthProvider = string.IsNullOrEmpty(usuario.PasswordHash)
            ? AuthProvider.Google
            : AuthProvider.LocalAndGoogle;
    }

    private async Task<AuthResponse> IssueTokensAsync(Usuario usuario, CancellationToken cancellationToken)
    {
        var (accessToken, accessExpires) = _jwtTokenService.CreateAccessToken(usuario);
        var refreshValue = _jwtTokenService.CreateRefreshTokenValue();
        var refreshEntity = new RefreshToken
        {
            UsuarioId = usuario.Id,
            Token = refreshValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(_jwtOptions.RefreshTokenDays)
        };

        await _refreshTokens.AddAsync(refreshEntity, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new AuthResponse
        {
            AccessToken = accessToken,
            RefreshToken = refreshValue,
            AccessTokenExpiresAt = accessExpires,
            Usuario = MapUsuario(usuario)
        };
    }

    private async Task<Usuario> RequireClienteAsync(int usuarioId, CancellationToken cancellationToken)
    {
        var usuario = await _usuarios.GetByIdAsync(usuarioId, cancellationToken)
            ?? throw new AppException("Usuario no encontrado.", 404);

        if (!string.Equals(usuario.Rol?.Nombre, RolesSistema.Cliente, StringComparison.Ordinal))
            throw new AppException("Solo el cliente puede gestionar este perfil.", 403);

        if (usuario.Estado == UsuarioEstado.Inactivo)
            throw new AppException("Usuario inactivo.", 403);

        return usuario;
    }

    private static PerfilClienteDto MapPerfil(Usuario usuario, Cliente? ficha) => new()
    {
        Id = usuario.Id,
        Nombre = usuario.Nombre,
        Email = usuario.Email,
        Rol = usuario.Rol.Nombre,
        AuthProvider = usuario.AuthProvider,
        PuedeCambiarPassword = !string.IsNullOrEmpty(usuario.PasswordHash),
        PuedeCambiarEmail = string.Equals(usuario.AuthProvider, AuthProvider.Local, StringComparison.Ordinal),
        TieneFicha = ficha is not null,
        Telefono = ficha?.Telefono,
        Visitas = ficha?.Visitas
    };

    private static UsuarioAuthDto MapUsuario(Usuario usuario) => new()
    {
        Id = usuario.Id,
        Nombre = usuario.Nombre,
        Email = usuario.Email,
        Rol = usuario.Rol.Nombre
    };
}
