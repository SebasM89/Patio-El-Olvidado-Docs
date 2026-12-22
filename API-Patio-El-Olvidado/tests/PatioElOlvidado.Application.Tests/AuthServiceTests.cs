using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Auth;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Application.Options;
using PatioElOlvidado.Application.Services;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;
using PatioElOlvidado.Infrastructure.Persistence;
using PatioElOlvidado.Infrastructure.Repositories;
using PatioElOlvidado.Infrastructure.Security;

namespace PatioElOlvidado.Application.Tests;

public class AuthServiceTests
{
    private static (
        AuthService Service,
        AppDbContext Db,
        IPasswordHasher Hasher,
        Mock<IGoogleIdTokenValidator> GoogleValidator,
        Mock<IEmailSender> Email) CreateSut()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);

        db.Roles.AddRange(
            new Rol { Nombre = RolesSistema.Admin, Descripcion = "Admin" },
            new Rol { Nombre = RolesSistema.Empleado, Descripcion = "Empleado" },
            new Rol { Nombre = RolesSistema.Cliente, Descripcion = "Cliente" });
        db.SaveChanges();

        var hasher = new BcryptPasswordHasher();
        var adminRol = db.Roles.Single(r => r.Nombre == RolesSistema.Admin);
        db.Usuarios.Add(new Usuario
        {
            Nombre = "Admin Test",
            Email = "admin@test.local",
            PasswordHash = hasher.Hash("Admin123!"),
            AuthProvider = AuthProvider.Local,
            RolId = adminRol.Id,
            Estado = UsuarioEstado.Activo
        });
        db.SaveChanges();

        var jwtOptions = Microsoft.Extensions.Options.Options.Create(new JwtOptions
        {
            Issuer = "test",
            Audience = "test",
            Key = "TestSigningKey_AtLeast_32_Characters!",
            AccessTokenMinutes = 15,
            RefreshTokenDays = 7
        });

        var email = new Mock<IEmailSender>();
        email.Setup(e => e.SendAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var googleValidator = new Mock<IGoogleIdTokenValidator>();

        var service = new AuthService(
            new UsuarioRepository(db),
            new RefreshTokenRepository(db),
            new PasswordResetTokenRepository(db),
            new ClienteRepository(db),
            new ProveedorRepository(db),
            new EmpleadoRepository(db),
            new RolRepository(db),
            new UnitOfWork(db),
            hasher,
            new JwtTokenService(jwtOptions),
            email.Object,
            googleValidator.Object,
            jwtOptions);

        return (service, db, hasher, googleValidator, email);
    }

    [Fact]
    public async Task Login_WithValidCredentials_ReturnsTokens()
    {
        var (service, _, _, _, _) = CreateSut();

        var result = await service.LoginAsync(new LoginRequest
        {
            Email = "admin@test.local",
            Password = "Admin123!"
        });

        Assert.False(string.IsNullOrWhiteSpace(result.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(result.RefreshToken));
        Assert.Equal("Admin", result.Usuario.Rol);
    }

    [Fact]
    public async Task Login_ThreeFailedAttempts_LocksAccount_RN02()
    {
        var (service, db, _, _, _) = CreateSut();

        for (var i = 0; i < 3; i++)
        {
            await Assert.ThrowsAsync<AuthException>(() =>
                service.LoginAsync(new LoginRequest
                {
                    Email = "admin@test.local",
                    Password = "wrong"
                }));
        }

        var usuario = db.Usuarios.Single(u => u.Email == "admin@test.local");
        Assert.NotNull(usuario.BloqueadoHasta);
        Assert.True(usuario.BloqueadoHasta > DateTime.UtcNow);

        var locked = await Assert.ThrowsAsync<AuthException>(() =>
            service.LoginAsync(new LoginRequest
            {
                Email = "admin@test.local",
                Password = "Admin123!"
            }));

        Assert.Equal(423, locked.StatusCode);
    }

    [Fact]
    public async Task Login_GoogleOnlyUser_PasswordNull_Returns401_WithoutLockout()
    {
        var (service, db, _, _, _) = CreateSut();
        var clienteRol = db.Roles.Single(r => r.Nombre == RolesSistema.Cliente);
        db.Usuarios.Add(new Usuario
        {
            Nombre = "Google Only",
            Email = "googleonly@test.local",
            PasswordHash = null,
            GoogleSub = "sub-google-only",
            AuthProvider = AuthProvider.Google,
            RolId = clienteRol.Id,
            Estado = UsuarioEstado.Activo
        });
        db.SaveChanges();

        var ex = await Assert.ThrowsAsync<AuthException>(() =>
            service.LoginAsync(new LoginRequest
            {
                Email = "googleonly@test.local",
                Password = "whatever"
            }));

        Assert.Equal(401, ex.StatusCode);
        var stored = db.Usuarios.Single(u => u.Email == "googleonly@test.local");
        Assert.Equal(0, stored.IntentosFallidos);
        Assert.Null(stored.BloqueadoHasta);
    }

    [Fact]
    public async Task Refresh_WithValidToken_ReturnsNewTokens()
    {
        var (service, _, _, _, _) = CreateSut();

        var login = await service.LoginAsync(new LoginRequest
        {
            Email = "admin@test.local",
            Password = "Admin123!"
        });

        var refreshed = await service.RefreshAsync(new RefreshRequest
        {
            RefreshToken = login.RefreshToken
        });

        Assert.False(string.IsNullOrWhiteSpace(refreshed.AccessToken));
        Assert.NotEqual(login.RefreshToken, refreshed.RefreshToken);
    }

    [Fact]
    public async Task LoginWithGoogle_NewEmail_AutoRegistersCliente()
    {
        var (service, db, _, google, _) = CreateSut();
        google.Setup(g => g.ValidateAsync("valid-token", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GoogleIdTokenInfo
            {
                Subject = "sub-new-1",
                Email = "nuevo@gmail.com",
                EmailVerified = true,
                Name = "Nuevo Cliente"
            });

        var result = await service.LoginWithGoogleAsync(new GoogleLoginRequest { IdToken = "valid-token" });

        Assert.Equal("Cliente", result.Usuario.Rol);
        Assert.Equal("nuevo@gmail.com", result.Usuario.Email);
        var usuario = db.Usuarios.Include(u => u.Rol).Single(u => u.Email == "nuevo@gmail.com");
        Assert.Equal(AuthProvider.Google, usuario.AuthProvider);
        Assert.Equal("sub-new-1", usuario.GoogleSub);
        Assert.Null(usuario.PasswordHash);
        Assert.Equal(0, usuario.IntentosFallidos);
        var cliente = db.Clientes.Single(c => c.UsuarioId == usuario.Id);
        Assert.Equal("N/A", cliente.Telefono);
        Assert.Equal("nuevo@gmail.com", cliente.Email);
    }

    [Fact]
    public async Task LoginWithGoogle_ExistingLocal_LinksAndKeepsRole()
    {
        var (service, db, hasher, google, _) = CreateSut();
        var empleadoRol = db.Roles.Single(r => r.Nombre == RolesSistema.Empleado);
        db.Usuarios.Add(new Usuario
        {
            Nombre = "Empleado Local",
            Email = "empleado@gmail.com",
            PasswordHash = hasher.Hash("Empleado123!"),
            AuthProvider = AuthProvider.Local,
            RolId = empleadoRol.Id,
            Estado = UsuarioEstado.Activo
        });
        db.SaveChanges();

        google.Setup(g => g.ValidateAsync("valid-token", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GoogleIdTokenInfo
            {
                Subject = "sub-emp-1",
                Email = "empleado@gmail.com",
                EmailVerified = true,
                Name = "Empleado Local"
            });

        var result = await service.LoginWithGoogleAsync(new GoogleLoginRequest { IdToken = "valid-token" });

        Assert.Equal("Empleado", result.Usuario.Rol);
        var usuario = db.Usuarios.Single(u => u.Email == "empleado@gmail.com");
        Assert.Equal("sub-emp-1", usuario.GoogleSub);
        Assert.Equal(AuthProvider.LocalAndGoogle, usuario.AuthProvider);
        Assert.False(string.IsNullOrEmpty(usuario.PasswordHash));
    }

    /// <summary>D1 / RN-15: Auth Google nunca eleva RolId (promoción solo vía Usuarios/Admin).</summary>
    [Fact]
    public async Task LoginWithGoogle_ExistingCliente_NoElevaRol_D1()
    {
        var (service, db, _, google, _) = CreateSut();
        var clienteRol = db.Roles.Single(r => r.Nombre == RolesSistema.Cliente);
        var adminRol = db.Roles.Single(r => r.Nombre == RolesSistema.Admin);
        db.Usuarios.Add(new Usuario
        {
            Nombre = "Solo Cliente",
            Email = "cliente@gmail.com",
            PasswordHash = null,
            GoogleSub = "sub-cli-1",
            AuthProvider = AuthProvider.Google,
            RolId = clienteRol.Id,
            Estado = UsuarioEstado.Activo
        });
        db.SaveChanges();

        google.Setup(g => g.ValidateAsync("valid-token", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GoogleIdTokenInfo
            {
                Subject = "sub-cli-1",
                Email = "cliente@gmail.com",
                EmailVerified = true,
                Name = "Solo Cliente"
            });

        var result = await service.LoginWithGoogleAsync(new GoogleLoginRequest { IdToken = "valid-token" });

        Assert.Equal("Cliente", result.Usuario.Rol);
        var usuario = db.Usuarios.Include(u => u.Rol).Single(u => u.Email == "cliente@gmail.com");
        Assert.Equal(clienteRol.Id, usuario.RolId);
        Assert.NotEqual(adminRol.Id, usuario.RolId);
        Assert.Equal(RolesSistema.Cliente, usuario.Rol.Nombre);
    }

    [Fact]
    public async Task LoginWithGoogle_EmailNotVerified_Returns401()
    {
        var (service, _, _, google, _) = CreateSut();
        google.Setup(g => g.ValidateAsync("token", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GoogleIdTokenInfo
            {
                Subject = "sub-x",
                Email = "x@gmail.com",
                EmailVerified = false,
                Name = "X"
            });

        var ex = await Assert.ThrowsAsync<AuthException>(() =>
            service.LoginWithGoogleAsync(new GoogleLoginRequest { IdToken = "token" }));

        Assert.Equal(401, ex.StatusCode);
    }

    [Fact]
    public async Task LoginWithGoogle_InvalidToken_Returns401()
    {
        var (service, _, _, google, _) = CreateSut();
        google.Setup(g => g.ValidateAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((GoogleIdTokenInfo?)null);

        var ex = await Assert.ThrowsAsync<AuthException>(() =>
            service.LoginWithGoogleAsync(new GoogleLoginRequest { IdToken = "bad" }));

        Assert.Equal(401, ex.StatusCode);
    }

    [Fact]
    public async Task LoginWithGoogle_InactiveUser_Returns403()
    {
        var (service, db, _, google, _) = CreateSut();
        var clienteRol = db.Roles.Single(r => r.Nombre == RolesSistema.Cliente);
        db.Usuarios.Add(new Usuario
        {
            Nombre = "Inactivo",
            Email = "inactivo@gmail.com",
            PasswordHash = null,
            GoogleSub = "sub-inactive",
            AuthProvider = AuthProvider.Google,
            RolId = clienteRol.Id,
            Estado = UsuarioEstado.Inactivo
        });
        db.SaveChanges();

        google.Setup(g => g.ValidateAsync("token", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GoogleIdTokenInfo
            {
                Subject = "sub-inactive",
                Email = "inactivo@gmail.com",
                EmailVerified = true,
                Name = "Inactivo"
            });

        var ex = await Assert.ThrowsAsync<AuthException>(() =>
            service.LoginWithGoogleAsync(new GoogleLoginRequest { IdToken = "token" }));

        Assert.Equal(403, ex.StatusCode);
    }

    [Fact]
    public async Task LoginWithGoogle_FailedAttempt_DoesNotIncrementLockout_RN02()
    {
        var (service, db, _, google, _) = CreateSut();
        var admin = db.Usuarios.Single(u => u.Email == "admin@test.local");
        Assert.Equal(0, admin.IntentosFallidos);

        google.Setup(g => g.ValidateAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((GoogleIdTokenInfo?)null);

        for (var i = 0; i < 5; i++)
        {
            await Assert.ThrowsAsync<AuthException>(() =>
                service.LoginWithGoogleAsync(new GoogleLoginRequest { IdToken = "bad" }));
        }

        admin = db.Usuarios.Single(u => u.Email == "admin@test.local");
        Assert.Equal(0, admin.IntentosFallidos);
        Assert.Null(admin.BloqueadoHasta);
    }

    [Fact]
    public async Task ForgotPassword_GoogleOnly_SkipsEmail_GenericMessage()
    {
        var (service, db, _, _, email) = CreateSut();
        var clienteRol = db.Roles.Single(r => r.Nombre == RolesSistema.Cliente);
        db.Usuarios.Add(new Usuario
        {
            Nombre = "Google Only",
            Email = "solo-google@test.local",
            PasswordHash = null,
            GoogleSub = "sub-fp",
            AuthProvider = AuthProvider.Google,
            RolId = clienteRol.Id,
            Estado = UsuarioEstado.Activo
        });
        db.SaveChanges();

        var result = await service.ForgotPasswordAsync(new ForgotPasswordRequest
        {
            Email = "solo-google@test.local"
        });

        Assert.Contains("Si el email existe", result.Message);
        email.Verify(
            e => e.SendAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task UpdatePerfilCliente_ActualizaNombreTelefonoYPassword()
    {
        var (service, db, hasher, _, _) = CreateSut();
        var clienteRol = db.Roles.Single(r => r.Nombre == RolesSistema.Cliente);
        var usuario = new Usuario
        {
            Nombre = "Cliente Uno",
            Email = "cliente-perfil@test.local",
            PasswordHash = hasher.Hash("Cliente123!"),
            AuthProvider = AuthProvider.Local,
            RolId = clienteRol.Id,
            Estado = UsuarioEstado.Activo
        };
        db.Usuarios.Add(usuario);
        db.SaveChanges();
        db.Clientes.Add(new Cliente
        {
            Nombre = "Cliente Uno",
            Telefono = "111",
            Email = "cliente-perfil@test.local",
            UsuarioId = usuario.Id,
            Activo = true,
            Visitas = 2
        });
        db.SaveChanges();

        var perfil = await service.UpdatePerfilClienteAsync(usuario.Id, new UpdatePerfilClienteRequest
        {
            Nombre = "Cliente Dos",
            Email = "cliente-perfil@test.local",
            Telefono = "222",
            PasswordActual = "Cliente123!",
            PasswordNueva = "Cliente456!"
        });

        Assert.Equal("Cliente Dos", perfil.Nombre);
        Assert.Equal("222", perfil.Telefono);
        Assert.Equal(2, perfil.Visitas);
        Assert.True(hasher.Verify("Cliente456!", db.Usuarios.Single(u => u.Id == usuario.Id).PasswordHash!));
        Assert.Equal("Cliente Dos", db.Clientes.Single(c => c.UsuarioId == usuario.Id).Nombre);
    }
}
