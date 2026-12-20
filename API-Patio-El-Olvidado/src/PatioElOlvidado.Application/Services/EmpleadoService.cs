using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Empleados;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Constants;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Application.Services;

/// <summary>RF-06 / CU06 — Empleados, fichaje (RN-07) y liquidaciones MVP.</summary>
public class EmpleadoService : IEmpleadoService
{
    private readonly IEmpleadoRepository _empleados;
    private readonly IFichajeRepository _fichajes;
    private readonly ILiquidacionRepository _liquidaciones;
    private readonly IUsuarioRepository _usuarios;
    private readonly IPuestoRepository _puestos;
    private readonly IUnitOfWork _unitOfWork;

    public EmpleadoService(
        IEmpleadoRepository empleados,
        IFichajeRepository fichajes,
        ILiquidacionRepository liquidaciones,
        IUsuarioRepository usuarios,
        IPuestoRepository puestos,
        IUnitOfWork unitOfWork)
    {
        _empleados = empleados;
        _fichajes = fichajes;
        _liquidaciones = liquidaciones;
        _usuarios = usuarios;
        _puestos = puestos;
        _unitOfWork = unitOfWork;
    }

    public async Task<EmpleadoDto?> GetByIdAsync(
        int id,
        int usuarioId,
        string rol,
        CancellationToken cancellationToken = default)
    {
        var empleado = await _empleados.GetByIdAsync(id, cancellationToken);
        if (empleado is null)
            return null;

        if (IsEmpleado(rol) && empleado.UsuarioId != usuarioId)
            return null;

        return Map(empleado);
    }

    public async Task<EmpleadoDto?> GetMeAsync(int usuarioId, CancellationToken cancellationToken = default)
    {
        var empleado = await _empleados.GetByUsuarioIdAsync(usuarioId, cancellationToken);
        return empleado is null ? null : Map(empleado);
    }

    public async Task<IReadOnlyList<EmpleadoDto>> ListAsync(
        EmpleadoFilterQuery filter,
        CancellationToken cancellationToken = default)
    {
        var items = await _empleados.SearchAsync(filter, cancellationToken);
        return items.Select(Map).ToList();
    }

    public async Task<EmpleadoDto> UpdateAsync(
        int id,
        UpdateEmpleadoRequest request,
        CancellationToken cancellationToken = default)
    {
        var empleado = await _empleados.GetByIdAsync(id, cancellationToken)
            ?? throw new AppException("Empleado no encontrado.", StatusCodes.Status404NotFound);

        await EnsureUsuarioLinkAsync(empleado, request.UsuarioId, cancellationToken);
        await ApplyPuestoAsync(empleado, request.PuestoId, cancellationToken);

        empleado.Nombre = await ResolveNombreAsync(request, cancellationToken);
        empleado.Telefono = NormalizeOptional(request.Telefono);
        empleado.TarifaHora = decimal.Round(request.TarifaHora, 2, MidpointRounding.AwayFromZero);
        empleado.UsuarioId = request.UsuarioId;
        empleado.Activo = request.Activo;

        await _empleados.UpdateAsync(empleado, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(empleado);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var empleado = await _empleados.GetByIdAsync(id, cancellationToken)
            ?? throw new AppException("Empleado no encontrado.", StatusCodes.Status404NotFound);

        if (!empleado.Activo)
            return;

        empleado.Activo = false;
        await _empleados.UpdateAsync(empleado, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<FichajeDto>> ListFichajesAsync(
        int empleadoId,
        CancellationToken cancellationToken = default)
    {
        _ = await RequireEmpleadoAsync(empleadoId, cancellationToken);
        var items = await _fichajes.ListByEmpleadoIdAsync(empleadoId, cancellationToken);
        return items.Select(MapFichaje).ToList();
    }

    public async Task<IReadOnlyList<FichajeDto>> ListMeFichajesAsync(
        int usuarioId,
        CancellationToken cancellationToken = default)
    {
        var empleado = await RequirePerfilMeAsync(usuarioId, cancellationToken);
        var items = await _fichajes.ListByEmpleadoIdAsync(empleado.Id, cancellationToken);
        return items.Select(MapFichaje).ToList();
    }

    public Task<FichajeDto> RegistrarEntradaAsync(int empleadoId, CancellationToken cancellationToken = default)
        => AbrirFichajeAsync(empleadoId, cancellationToken);

    public async Task<FichajeDto> RegistrarEntradaMeAsync(
        int usuarioId,
        CancellationToken cancellationToken = default)
    {
        var empleado = await RequirePerfilMeAsync(usuarioId, cancellationToken);
        return await AbrirFichajeAsync(empleado.Id, cancellationToken);
    }

    public Task<FichajeDto> RegistrarSalidaAsync(int empleadoId, CancellationToken cancellationToken = default)
        => CerrarFichajeAsync(empleadoId, cancellationToken);

    public async Task<FichajeDto> RegistrarSalidaMeAsync(
        int usuarioId,
        CancellationToken cancellationToken = default)
    {
        var empleado = await RequirePerfilMeAsync(usuarioId, cancellationToken);
        return await CerrarFichajeAsync(empleado.Id, cancellationToken);
    }

    public async Task<FichajeDto> CargarHorasManualAsync(
        int empleadoId,
        CargarHorasManualRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureCargaManual(request);

        var empleado = await RequireEmpleadoAsync(empleadoId, cancellationToken);

        var abierto = await _fichajes.GetAbiertoByEmpleadoIdAsync(empleadoId, cancellationToken);
        if (abierto is not null)
            throw new AppException(
                "Hay un fichaje abierto. Cerrá la salida antes de cargar horas a mano.",
                StatusCodes.Status409Conflict);

        var horas = FichajeRules.RedondearHoras(request.Horas);
        var cerradosDelDia = await _fichajes.ListCerradosEnPeriodoAsync(
            empleadoId,
            request.Fecha,
            request.Fecha,
            cancellationToken);
        var horasDelDia = FichajeRules.RedondearHoras(cerradosDelDia.Sum(f => f.Horas ?? 0m));
        if (horasDelDia + horas > 24m)
            throw new AppException(
                "La suma de horas de ese día no puede superar 24.",
                StatusCodes.Status400BadRequest);

        var entradaUtc = request.Fecha.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var salidaUtc = entradaUtc.AddTicks((long)(horas * TimeSpan.TicksPerHour));

        var fichaje = new Fichaje
        {
            EmpleadoId = empleadoId,
            Tipo = FichajeTipo.Manual,
            EntradaUtc = entradaUtc,
            SalidaUtc = salidaUtc,
            Horas = horas
        };

        empleado.HorasTrabajadas = FichajeRules.RedondearHoras(empleado.HorasTrabajadas + horas);

        await _fichajes.AddAsync(fichaje, cancellationToken);
        await _empleados.UpdateAsync(empleado, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return MapFichaje(fichaje);
    }

    public async Task<LiquidacionPreviewDto> PreviewLiquidacionAsync(
        int empleadoId,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken cancellationToken = default)
    {
        EnsurePeriodo(desde, hasta);
        var empleado = await RequireEmpleadoAsync(empleadoId, cancellationToken);
        return await BuildPreviewAsync(empleado, desde, hasta, cancellationToken);
    }

    public async Task<LiquidacionPreviewDto> PreviewMeLiquidacionAsync(
        int usuarioId,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken cancellationToken = default)
    {
        EnsurePeriodo(desde, hasta);
        var empleado = await RequirePerfilMeAsync(usuarioId, cancellationToken);
        return await BuildPreviewAsync(empleado, desde, hasta, cancellationToken);
    }

    public async Task<IReadOnlyList<LiquidacionDto>> ListLiquidacionesAsync(
        int empleadoId,
        CancellationToken cancellationToken = default)
    {
        _ = await RequireEmpleadoAsync(empleadoId, cancellationToken);
        var items = await _liquidaciones.ListByEmpleadoIdAsync(empleadoId, cancellationToken);
        return items.Select(MapLiquidacion).ToList();
    }

    public async Task<IReadOnlyList<LiquidacionDto>> ListMeLiquidacionesAsync(
        int usuarioId,
        CancellationToken cancellationToken = default)
    {
        var empleado = await RequirePerfilMeAsync(usuarioId, cancellationToken);
        var items = await _liquidaciones.ListByEmpleadoIdAsync(empleado.Id, cancellationToken);
        return items.Select(MapLiquidacion).ToList();
    }

    public async Task<LiquidacionDto> GenerarLiquidacionAsync(
        int empleadoId,
        CreateLiquidacionRequest request,
        int generadaPorUsuarioId,
        CancellationToken cancellationToken = default)
    {
        EnsurePeriodo(request.PeriodoDesde, request.PeriodoHasta);
        var empleado = await RequireEmpleadoAsync(empleadoId, cancellationToken);
        var preview = await BuildPreviewAsync(
            empleado,
            request.PeriodoDesde,
            request.PeriodoHasta,
            cancellationToken);

        if (preview.Horas <= 0)
            throw new AppException(
                "No hay fichajes cerrados en el período indicado.",
                StatusCodes.Status400BadRequest);

        var liquidacion = new Liquidacion
        {
            EmpleadoId = empleado.Id,
            PeriodoDesde = request.PeriodoDesde,
            PeriodoHasta = request.PeriodoHasta,
            Horas = preview.Horas,
            TarifaHoraSnapshot = preview.TarifaHora,
            Monto = preview.Monto,
            GeneradaEnUtc = DateTime.UtcNow,
            GeneradaPorUsuarioId = generadaPorUsuarioId
        };

        await _liquidaciones.AddAsync(liquidacion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return MapLiquidacion(liquidacion);
    }

    private async Task<FichajeDto> AbrirFichajeAsync(int empleadoId, CancellationToken cancellationToken)
    {
        var empleado = await RequireEmpleadoAsync(empleadoId, cancellationToken);
        if (!empleado.Activo)
            throw new AppException("El empleado está inactivo.", StatusCodes.Status400BadRequest);

        var abierto = await _fichajes.GetAbiertoByEmpleadoIdAsync(empleadoId, cancellationToken);
        if (abierto is not null)
            throw new AppException(
                "Ya existe un fichaje abierto para este empleado.",
                StatusCodes.Status409Conflict);

        var fichaje = new Fichaje
        {
            EmpleadoId = empleadoId,
            Tipo = FichajeTipo.Reloj,
            EntradaUtc = DateTime.UtcNow
        };

        await _fichajes.AddAsync(fichaje, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return MapFichaje(fichaje);
    }

    private async Task<FichajeDto> CerrarFichajeAsync(int empleadoId, CancellationToken cancellationToken)
    {
        var empleado = await RequireEmpleadoAsync(empleadoId, cancellationToken);
        var abierto = await _fichajes.GetAbiertoByEmpleadoIdAsync(empleadoId, cancellationToken)
            ?? throw new AppException(
                "No hay un fichaje abierto para cerrar.",
                StatusCodes.Status409Conflict);

        var salida = DateTime.UtcNow;
        var horas = FichajeRules.CalcularHoras(abierto.EntradaUtc, salida);
        abierto.SalidaUtc = salida;
        abierto.Horas = horas;

        empleado.HorasTrabajadas = FichajeRules.RedondearHoras(empleado.HorasTrabajadas + horas);

        await _fichajes.UpdateAsync(abierto, cancellationToken);
        await _empleados.UpdateAsync(empleado, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return MapFichaje(abierto);
    }

    private async Task<LiquidacionPreviewDto> BuildPreviewAsync(
        Empleado empleado,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken cancellationToken)
    {
        var cerrados = await _fichajes.ListCerradosEnPeriodoAsync(empleado.Id, desde, hasta, cancellationToken);
        var horas = decimal.Round(
            cerrados.Sum(f => f.Horas ?? 0m),
            4,
            MidpointRounding.AwayFromZero);
        var tarifa = empleado.TarifaHora;

        return new LiquidacionPreviewDto
        {
            EmpleadoId = empleado.Id,
            PeriodoDesde = desde,
            PeriodoHasta = hasta,
            Horas = horas,
            TarifaHora = tarifa,
            Monto = FichajeRules.CalcularMonto(horas, tarifa)
        };
    }

    private async Task<Empleado> RequireEmpleadoAsync(int empleadoId, CancellationToken cancellationToken)
        => await _empleados.GetByIdAsync(empleadoId, cancellationToken)
            ?? throw new AppException("Empleado no encontrado.", StatusCodes.Status404NotFound);

    private async Task<Empleado> RequirePerfilMeAsync(int usuarioId, CancellationToken cancellationToken)
        => await _empleados.GetByUsuarioIdAsync(usuarioId, cancellationToken)
            ?? throw new AppException(
                "No hay perfil de empleado vinculado a este usuario.",
                StatusCodes.Status404NotFound);

    /// <summary>
    /// Null solo se admite si la ficha legado no tenía puesto. Si se informa, debe existir en Puestos.
    /// </summary>
    private async Task ApplyPuestoAsync(
        Empleado empleado,
        int? puestoId,
        CancellationToken cancellationToken)
    {
        if (!puestoId.HasValue)
        {
            if (empleado.PuestoId.HasValue)
                throw new AppException(
                    "El puesto es obligatorio.",
                    StatusCodes.Status400BadRequest);

            empleado.PuestoId = null;
            empleado.Puesto = null;
            return;
        }

        if (puestoId.Value <= 0)
            throw new AppException("El puesto no es válido.", StatusCodes.Status400BadRequest);

        var puesto = await _puestos.GetByIdAsync(puestoId.Value, cancellationToken)
            ?? throw new AppException("Puesto no encontrado.", StatusCodes.Status400BadRequest);

        empleado.PuestoId = puesto.Id;
        empleado.Puesto = puesto;
    }

    /// <summary>
    /// Ficha ligada: el nombre persistido es el de la cuenta. Un nombre distinto en el PUT se pisa (200).
    /// Ficha sin cuenta: se usa el nombre del request.
    /// </summary>
    private async Task<string> ResolveNombreAsync(
        UpdateEmpleadoRequest request,
        CancellationToken cancellationToken)
    {
        if (!request.UsuarioId.HasValue)
            return request.Nombre.Trim();

        var usuario = await _usuarios.GetByIdAsync(request.UsuarioId.Value, cancellationToken)
            ?? throw new AppException("Usuario no encontrado.", StatusCodes.Status400BadRequest);

        return usuario.Nombre;
    }

    /// <summary>
    /// Reenviar el mismo UsuarioId ya grabado se permite aunque la cuenta esté Inactiva o no sea Empleado.
    /// Asignar uno nuevo: usuario existente, Activo, sin otra ficha, cualquier rol.
    /// UsuarioId null solo si la ficha ya estaba sin cuenta; si ya tiene vínculo, no se desvincula.
    /// </summary>
    private async Task EnsureUsuarioLinkAsync(
        Empleado empleado,
        int? usuarioId,
        CancellationToken cancellationToken)
    {
        if (!usuarioId.HasValue)
        {
            if (empleado.UsuarioId.HasValue)
                throw new AppException(
                    "No se puede desvincular una ficha que ya tiene cuenta.",
                    StatusCodes.Status400BadRequest);
            return;
        }

        if (empleado.UsuarioId == usuarioId.Value)
            return;

        var usuario = await _usuarios.GetByIdAsync(usuarioId.Value, cancellationToken)
            ?? throw new AppException("Usuario no encontrado.", StatusCodes.Status400BadRequest);

        if (usuario.Estado != UsuarioEstado.Activo)
            throw new AppException("El usuario vinculado no está activo.", StatusCodes.Status400BadRequest);

        if (await _empleados.UsuarioIdExistsAsync(usuarioId.Value, empleado.Id, cancellationToken))
            throw new AppException(
                "Ese usuario ya está vinculado a otro empleado.",
                StatusCodes.Status409Conflict);
    }

    private static void EnsurePeriodo(DateOnly desde, DateOnly hasta)
    {
        if (hasta < desde)
            throw new AppException(
                "PeriodoHasta debe ser mayor o igual a PeriodoDesde.",
                StatusCodes.Status400BadRequest);
    }

    private static void EnsureCargaManual(CargarHorasManualRequest request)
    {
        if (request.Fecha == default)
            throw new AppException("La fecha es obligatoria.", StatusCodes.Status400BadRequest);

        var hoyUtc = DateOnly.FromDateTime(DateTime.UtcNow);
        if (request.Fecha > hoyUtc)
            throw new AppException("La fecha no puede ser futura.", StatusCodes.Status400BadRequest);

        if (request.Horas <= 0)
            throw new AppException("Las horas deben ser mayores a 0.", StatusCodes.Status400BadRequest);

        if (request.Horas > 24m)
            throw new AppException("Las horas no pueden superar 24.", StatusCodes.Status400BadRequest);

        if (FichajeRules.RedondearHoras(request.Horas) != request.Horas)
            throw new AppException("Las horas admiten hasta 4 decimales.", StatusCodes.Status400BadRequest);
    }

    private static EmpleadoDto Map(Empleado e) => new()
    {
        Id = e.Id,
        Nombre = e.Nombre,
        PuestoId = e.PuestoId,
        Puesto = e.Puesto?.Nombre,
        Telefono = e.Telefono,
        TarifaHora = e.TarifaHora,
        HorasTrabajadas = e.HorasTrabajadas,
        UsuarioId = e.UsuarioId,
        Activo = e.Activo
    };

    private static FichajeDto MapFichaje(Fichaje f) => new()
    {
        Id = f.Id,
        EmpleadoId = f.EmpleadoId,
        EntradaUtc = f.EntradaUtc,
        SalidaUtc = f.SalidaUtc,
        Horas = f.Horas,
        Tipo = f.Tipo.ToString()
    };

    private static LiquidacionDto MapLiquidacion(Liquidacion l) => new()
    {
        Id = l.Id,
        EmpleadoId = l.EmpleadoId,
        PeriodoDesde = l.PeriodoDesde,
        PeriodoHasta = l.PeriodoHasta,
        Horas = l.Horas,
        TarifaHoraSnapshot = l.TarifaHoraSnapshot,
        Monto = l.Monto,
        GeneradaEnUtc = l.GeneradaEnUtc,
        GeneradaPorUsuarioId = l.GeneradaPorUsuarioId
    };

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool IsEmpleado(string rol)
        => string.Equals(rol, RolesSistema.Empleado, StringComparison.Ordinal);

    private static class StatusCodes
    {
        public const int Status400BadRequest = 400;
        public const int Status404NotFound = 404;
        public const int Status409Conflict = 409;
    }
}
