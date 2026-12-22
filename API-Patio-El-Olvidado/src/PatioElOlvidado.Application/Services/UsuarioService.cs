using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Usuarios;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Application.Services;

/// <summary>
/// Módulo Usuarios — CRUD de cuentas, solo Admin.
/// Alta o promoción a Empleado crea o vincula la ficha en la misma transacción (RN-16).
/// El cambio de rol no desvincula Empleados.UsuarioId.
/// Si hay ficha ligada, Empleados.Nombre queda igual a Usuarios.Nombre.
/// </summary>
public class UsuarioService : IUsuarioService
{
    private readonly IUsuarioRepository _usuarios;
    private readonly IRolRepository _roles;
    private readonly IClienteRepository _clientes;
    private readonly IEmpleadoRepository _empleados;
    private readonly IPuestoRepository _puestos;
    private readonly IProveedorRepository _proveedores;
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IUnitOfWork _unitOfWork;

    public UsuarioService(
        IUsuarioRepository usuarios,
        IRolRepository roles,
        IClienteRepository clientes,
        IEmpleadoRepository empleados,
        IPuestoRepository puestos,
        IProveedorRepository proveedores,
        IRefreshTokenRepository refreshTokens,
        IPasswordHasher passwordHasher,
        IUnitOfWork unitOfWork)
    {
        _usuarios = usuarios;
        _roles = roles;
        _clientes = clientes;
        _empleados = empleados;
        _puestos = puestos;
        _proveedores = proveedores;
        _refreshTokens = refreshTokens;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
    }

    public async Task<IReadOnlyList<UsuarioDto>> ListAsync(
        UsuarioFilterQuery filter,
        CancellationToken cancellationToken = default)
    {
        var items = await _usuarios.SearchAsync(filter, cancellationToken);
        return await MapManyAsync(items, cancellationToken);
    }

    public async Task<UsuarioDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var usuario = await _usuarios.GetByIdAsync(id, cancellationToken);
        return usuario is null ? null : await MapAsync(usuario, cancellationToken);
    }

    public async Task<IReadOnlyList<RolCatalogoDto>> ListRolesAsync(CancellationToken cancellationToken = default)
    {
        var roles = await _roles.ListAsync(cancellationToken);
        return roles.Select(r => new RolCatalogoDto { Id = r.Id, Nombre = r.Nombre }).ToList();
    }

    public async Task<UsuarioDto> CreateAsync(
        CreateUsuarioRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsurePassword(request.Password, required: true);

        var email = NormalizeEmail(request.Email);
        await EnsureEmailDisponibleAsync(email, excludeUsuarioId: null, cancellationToken);

        var rol = await _roles.GetByIdAsync(request.RolId, cancellationToken)
            ?? throw new AppException("Rol no encontrado.", StatusCodes.Status400BadRequest);

        var esEmpleado = IsEmpleado(rol.Nombre);
        FichaEmpleadoDatos? fichaDatos = null;
        if (esEmpleado)
        {
            fichaDatos = await RequireFichaDatosAsync(
                request.PuestoId,
                request.TarifaHora,
                request.Telefono,
                request.EmpleadoId,
                cancellationToken);
        }
        else
        {
            EnsureSinDatosFicha(request.PuestoId, request.TarifaHora, request.Telefono, request.EmpleadoId);
        }

        var usuario = new Usuario
        {
            Nombre = request.Nombre.Trim(),
            Email = email,
            PasswordHash = _passwordHasher.Hash(request.Password),
            RolId = rol.Id,
            Rol = rol,
            Estado = UsuarioEstado.Activo,
            IntentosFallidos = 0
        };

        await _usuarios.AddAsync(usuario, cancellationToken);

        if (fichaDatos is not null)
            await VincularOCrearFichaAsync(usuario, fichaDatos, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return await MapAsync(usuario, cancellationToken);
    }

    public async Task<UsuarioDto> UpdateAsync(
        int id,
        UpdateUsuarioRequest request,
        CancellationToken cancellationToken = default)
    {
        var usuario = await _usuarios.GetByIdAsync(id, cancellationToken)
            ?? throw new AppException("Usuario no encontrado.", StatusCodes.Status404NotFound);

        if (!string.IsNullOrWhiteSpace(request.Password))
            EnsurePassword(request.Password, required: false);

        var email = NormalizeEmail(request.Email);
        await EnsureEmailDisponibleAsync(email, usuario.Id, cancellationToken);

        var rol = await _roles.GetByIdAsync(request.RolId, cancellationToken)
            ?? throw new AppException("Rol no encontrado.", StatusCodes.Status400BadRequest);

        var destinoEmpleado = IsEmpleado(rol.Nombre);
        var fichaVinculada = await _empleados.GetByUsuarioIdAsync(usuario.Id, cancellationToken);
        var necesitaDatosFicha = destinoEmpleado && fichaVinculada is null;

        FichaEmpleadoDatos? fichaDatos = null;
        if (necesitaDatosFicha)
        {
            fichaDatos = await RequireFichaDatosAsync(
                request.PuestoId,
                request.TarifaHora,
                request.Telefono,
                request.EmpleadoId,
                cancellationToken);
        }
        else if (destinoEmpleado && fichaVinculada is not null)
        {
            if (request.EmpleadoId.HasValue && request.EmpleadoId.Value != fichaVinculada.Id)
                throw new AppException(
                    "Ese usuario ya está vinculado a otro empleado.",
                    StatusCodes.Status409Conflict);
        }
        else
        {
            EnsureSinDatosFicha(request.PuestoId, request.TarifaHora, request.Telefono, request.EmpleadoId);
        }

        if (rol.Id != usuario.RolId)
            await ApplyRolChangeAsync(usuario, rol, cancellationToken);

        usuario.Nombre = request.Nombre.Trim();
        usuario.Email = email;
        usuario.RolId = rol.Id;
        usuario.Rol = rol;
        if (!string.IsNullOrWhiteSpace(request.Password))
            usuario.PasswordHash = _passwordHasher.Hash(request.Password);

        if (fichaVinculada is not null)
        {
            fichaVinculada.Nombre = usuario.Nombre;
            await _empleados.UpdateAsync(fichaVinculada, cancellationToken);
        }

        if (fichaDatos is not null)
            await VincularOCrearFichaAsync(usuario, fichaDatos, cancellationToken);

        await _usuarios.UpdateAsync(usuario, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return await MapAsync(usuario, cancellationToken);
    }

    public async Task<UsuarioDto> CambiarEstadoAsync(
        int id,
        CambiarEstadoUsuarioRequest request,
        int actorUsuarioId,
        CancellationToken cancellationToken = default)
    {
        var usuario = await _usuarios.GetByIdAsync(id, cancellationToken)
            ?? throw new AppException("Usuario no encontrado.", StatusCodes.Status404NotFound);

        var estado = CanonicalEstado(request.Estado);

        var desactiva = estado == UsuarioEstado.Inactivo
            && !string.Equals(usuario.Estado, UsuarioEstado.Inactivo, StringComparison.Ordinal);

        if (desactiva && usuario.Id == actorUsuarioId)
            throw new AppException(
                "No podés desactivar tu propio usuario.",
                StatusCodes.Status400BadRequest);

        if (desactiva
            && string.Equals(usuario.Rol?.Nombre, RolesSistema.Admin, StringComparison.Ordinal)
            && string.Equals(usuario.Estado, UsuarioEstado.Activo, StringComparison.Ordinal))
        {
            var otros = await _usuarios.CountActiveAdminsAsync(usuario.Id, cancellationToken);
            if (otros == 0)
                throw new AppException(
                    "No se puede desactivar al último administrador activo.",
                    StatusCodes.Status400BadRequest);
        }

        usuario.Estado = estado;
        if (estado == UsuarioEstado.Inactivo)
            await _refreshTokens.RevokeActiveByUsuarioIdAsync(usuario.Id, DateTime.UtcNow, cancellationToken);

        await _usuarios.UpdateAsync(usuario, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return await MapAsync(usuario, cancellationToken);
    }

    /// <summary>
    /// Promoción/democión de rol (Admin). Desvincula ficha Cliente (D3), conserva último Admin (D8)
    /// y revoca refresh tokens (D10). La ficha Empleado permanece vinculada (D5).
    /// Si el destino es Empleado y no hay ficha, se crea o vincula aparte, en la misma TX.
    /// </summary>
    private async Task ApplyRolChangeAsync(
        Usuario usuario,
        Rol nuevoRol,
        CancellationToken cancellationToken)
    {
        var esUltimoAdminActivo =
            string.Equals(usuario.Rol?.Nombre, RolesSistema.Admin, StringComparison.Ordinal)
            && string.Equals(usuario.Estado, UsuarioEstado.Activo, StringComparison.Ordinal)
            && !string.Equals(nuevoRol.Nombre, RolesSistema.Admin, StringComparison.Ordinal)
            && await _usuarios.CountActiveAdminsAsync(usuario.Id, cancellationToken) == 0;

        if (esUltimoAdminActivo)
            throw new AppException(
                "No se puede cambiar el rol del último administrador activo.",
                StatusCodes.Status400BadRequest);

        // D3: salir de Cliente → desvincular Clientes.UsuarioId y soft-delete (Activo = 0).
        if (!string.Equals(nuevoRol.Nombre, RolesSistema.Cliente, StringComparison.Ordinal))
        {
            var cliente = await _clientes.GetByUsuarioIdAsync(usuario.Id, cancellationToken);
            if (cliente is not null)
            {
                cliente.UsuarioId = null;
                cliente.Activo = false;
                await _clientes.UpdateAsync(cliente, cancellationToken);
            }
        }

        // D5: al cambiar de rol la ficha Empleado sigue vinculada (UsuarioId no se pone en null).

        // D10: mismo criterio que desactivación.
        await _refreshTokens.RevokeActiveByUsuarioIdAsync(usuario.Id, DateTime.UtcNow, cancellationToken);
    }

    private async Task<FichaEmpleadoDatos> RequireFichaDatosAsync(
        int? puestoId,
        decimal? tarifaHora,
        string? telefono,
        int? empleadoId,
        CancellationToken cancellationToken)
    {
        if (!puestoId.HasValue || puestoId.Value <= 0)
            throw new AppException("El puesto es obligatorio.", StatusCodes.Status400BadRequest);

        if (!tarifaHora.HasValue || tarifaHora.Value <= 0)
            throw new AppException("La tarifa por hora debe ser mayor a 0.", StatusCodes.Status400BadRequest);

        var telefonoNorm = NormalizeOptional(telefono);
        if (telefonoNorm is not null && telefonoNorm.Length > 30)
            throw new AppException("El teléfono no puede superar 30 caracteres.", StatusCodes.Status400BadRequest);

        var puesto = await _puestos.GetByIdAsync(puestoId.Value, cancellationToken)
            ?? throw new AppException("Puesto no encontrado.", StatusCodes.Status400BadRequest);

        Empleado? fichaExistente = null;
        if (empleadoId.HasValue)
        {
            if (empleadoId.Value <= 0)
                throw new AppException("La ficha de empleado no es válida.", StatusCodes.Status400BadRequest);

            fichaExistente = await _empleados.GetByIdAsync(empleadoId.Value, cancellationToken)
                ?? throw new AppException("Empleado no encontrado.", StatusCodes.Status400BadRequest);
        }

        return new FichaEmpleadoDatos(
            puesto,
            decimal.Round(tarifaHora.Value, 2, MidpointRounding.AwayFromZero),
            telefonoNorm,
            fichaExistente);
    }

    private async Task VincularOCrearFichaAsync(
        Usuario usuario,
        FichaEmpleadoDatos datos,
        CancellationToken cancellationToken)
    {
        var vinculada = usuario.Id > 0
            ? await _empleados.GetByUsuarioIdAsync(usuario.Id, cancellationToken)
            : null;

        if (vinculada is not null)
        {
            if (datos.FichaExistente is not null && datos.FichaExistente.Id != vinculada.Id)
                throw new AppException(
                    "Ese usuario ya está vinculado a otro empleado.",
                    StatusCodes.Status409Conflict);

            AplicarDatosFicha(vinculada, datos, usuario);
            await _empleados.UpdateAsync(vinculada, cancellationToken);
            return;
        }

        if (datos.FichaExistente is not null)
        {
            if (datos.FichaExistente.UsuarioId.HasValue)
                throw new AppException(
                    "Esa ficha ya está vinculada a un usuario.",
                    StatusCodes.Status409Conflict);

            AplicarDatosFicha(datos.FichaExistente, datos, usuario);
            datos.FichaExistente.Usuario = usuario;
            datos.FichaExistente.UsuarioId = usuario.Id > 0 ? usuario.Id : null;
            await _empleados.UpdateAsync(datos.FichaExistente, cancellationToken);
            return;
        }

        var ficha = new Empleado
        {
            Nombre = usuario.Nombre,
            PuestoId = datos.Puesto.Id,
            Puesto = datos.Puesto,
            Telefono = datos.Telefono,
            TarifaHora = datos.TarifaHora,
            HorasTrabajadas = 0m,
            Usuario = usuario,
            UsuarioId = usuario.Id > 0 ? usuario.Id : null,
            Activo = true
        };

        await _empleados.AddAsync(ficha, cancellationToken);
    }

    private static void AplicarDatosFicha(Empleado ficha, FichaEmpleadoDatos datos, Usuario usuario)
    {
        ficha.Nombre = usuario.Nombre;
        ficha.PuestoId = datos.Puesto.Id;
        ficha.Puesto = datos.Puesto;
        ficha.TarifaHora = datos.TarifaHora;
        ficha.Telefono = datos.Telefono;
    }

    private static void EnsureSinDatosFicha(
        int? puestoId,
        decimal? tarifaHora,
        string? telefono,
        int? empleadoId)
    {
        if (puestoId.HasValue || tarifaHora.HasValue || empleadoId.HasValue
            || !string.IsNullOrWhiteSpace(telefono))
        {
            throw new AppException(
                "Los datos de ficha de empleado solo aplican al rol Empleado.",
                StatusCodes.Status400BadRequest);
        }
    }

    private static void EnsurePassword(string password, bool required)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            if (required)
                throw new AppException(
                    "La contraseña es obligatoria y debe tener al menos 8 caracteres.",
                    StatusCodes.Status400BadRequest);
            return;
        }

        if (password.Length < 8)
            throw new AppException(
                "La contraseña debe tener al menos 8 caracteres.",
                StatusCodes.Status400BadRequest);
    }

    /// <summary>
    /// El email de cuenta es único en el sistema: otras cuentas (cualquier estado)
    /// y emails ya cargados en Proveedores. Comparación trim + case-insensitive.
    /// </summary>
    private async Task EnsureEmailDisponibleAsync(
        string email,
        int? excludeUsuarioId,
        CancellationToken cancellationToken)
    {
        if (await _usuarios.EmailExistsAsync(email, excludeUsuarioId, cancellationToken)
            || await _proveedores.EmailExistsAsync(email, excludeId: null, cancellationToken))
        {
            throw new AppException("Ese email ya está cargado en el sistema.", StatusCodes.Status409Conflict);
        }
    }

    private static string NormalizeEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new AppException("El email es obligatorio.", StatusCodes.Status400BadRequest);

        var normalized = email.Trim().ToLowerInvariant();
        if (normalized.Length > 150)
            throw new AppException("El email no puede superar 150 caracteres.", StatusCodes.Status400BadRequest);

        return normalized;
    }

    private static string CanonicalEstado(string estado)
    {
        if (string.Equals(estado?.Trim(), UsuarioEstado.Activo, StringComparison.OrdinalIgnoreCase))
            return UsuarioEstado.Activo;
        if (string.Equals(estado?.Trim(), UsuarioEstado.Inactivo, StringComparison.OrdinalIgnoreCase))
            return UsuarioEstado.Inactivo;

        throw new AppException(
            "El estado debe ser Activo o Inactivo.",
            StatusCodes.Status400BadRequest);
    }

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool IsEmpleado(string? rol)
        => string.Equals(rol, RolesSistema.Empleado, StringComparison.Ordinal);

    private async Task<UsuarioDto> MapAsync(Usuario usuario, CancellationToken cancellationToken)
    {
        var cliente = await _clientes.GetByUsuarioIdAsync(usuario.Id, cancellationToken);
        return Map(usuario, cliente);
    }

    private async Task<IReadOnlyList<UsuarioDto>> MapManyAsync(
        IReadOnlyList<Usuario> usuarios,
        CancellationToken cancellationToken)
    {
        if (usuarios.Count == 0)
            return Array.Empty<UsuarioDto>();

        var ids = usuarios.Select(u => u.Id).ToList();
        var fichas = await _clientes.ListByUsuarioIdsAsync(ids, cancellationToken);
        var porUsuario = fichas
            .Where(c => c.UsuarioId.HasValue)
            .GroupBy(c => c.UsuarioId!.Value)
            .ToDictionary(g => g.Key, g => g.First());

        return usuarios
            .Select(u => Map(u, porUsuario.GetValueOrDefault(u.Id)))
            .ToList();
    }

    private static UsuarioDto Map(Usuario usuario, Cliente? cliente) => new()
    {
        Id = usuario.Id,
        Nombre = usuario.Nombre,
        Email = usuario.Email,
        RolId = usuario.RolId,
        RolNombre = usuario.Rol?.Nombre ?? string.Empty,
        Estado = usuario.Estado,
        UltimoAcceso = usuario.UltimoAcceso,
        ClienteId = cliente?.Id,
        Visitas = cliente is null ? null : cliente.Visitas
    };

    private sealed record FichaEmpleadoDatos(
        Puesto Puesto,
        decimal TarifaHora,
        string? Telefono,
        Empleado? FichaExistente);

    private static class StatusCodes
    {
        public const int Status400BadRequest = 400;
        public const int Status404NotFound = 404;
        public const int Status409Conflict = 409;
    }
}
