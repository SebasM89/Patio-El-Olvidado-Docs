using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Ambientes;
using PatioElOlvidado.Application.DTOs.Reservas;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Constants;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Application.Services;

public class ReservaService : IReservaService
{
    private readonly IReservaRepository _reservas;
    private readonly IEventoRepository _eventos;
    private readonly IAmbienteRepository _ambientes;
    private readonly IClienteRepository _clientes;
    private readonly IDisponibilidadAmbienteService _disponibilidad;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    public ReservaService(
        IReservaRepository reservas,
        IEventoRepository eventos,
        IAmbienteRepository ambientes,
        IClienteRepository clientes,
        IDisponibilidadAmbienteService disponibilidad,
        IUnitOfWork unitOfWork,
        TimeProvider clock)
    {
        _reservas = reservas;
        _eventos = eventos;
        _ambientes = ambientes;
        _clientes = clientes;
        _disponibilidad = disponibilidad;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ReservaDto?> GetByIdAsync(
        int id,
        int usuarioId,
        string rol,
        CancellationToken cancellationToken = default)
    {
        await FinalizarVencidasAsync(cancellationToken);

        var reserva = await _reservas.GetByIdAsync(id, cancellationToken);
        if (reserva is null)
            return null;

        await EnsureAccesoAsync(reserva, usuarioId, rol, cancellationToken);
        return Map(reserva);
    }

    public async Task<IReadOnlyList<ReservaDto>> ListAsync(
        ReservaFilterQuery filter,
        int usuarioId,
        string rol,
        CancellationToken cancellationToken = default)
    {
        if (IsCliente(rol))
        {
            await FinalizarVencidasAsync(cancellationToken);

            var cliente = await _clientes.GetByUsuarioIdAsync(usuarioId, cancellationToken);
            if (cliente is null)
                return Array.Empty<ReservaDto>();

            var propias = await _reservas.ListByClienteIdAsync(cliente.Id, cancellationToken);
            return propias.Select(Map).ToList();
        }

        if (!IsStaff(rol))
            throw new AppException("No tenés permiso para listar reservas.", StatusCodes.Status403Forbidden);

        if (filter.Fecha is null || filter.Fecha == default)
            throw new AppException("La fecha es obligatoria.", StatusCodes.Status400BadRequest);

        await EnsureAmbienteFiltroAsync(filter.AmbienteId, cancellationToken);
        await EnsureClienteFiltroAsync(filter.ClienteId, cancellationToken);
        ValidarFranjaFiltro(filter.HoraDesde, filter.HoraHasta);

        await FinalizarVencidasAsync(cancellationToken);

        var items = await _reservas.ListByFechaAsync(
            filter.Fecha.Value,
            filter.AmbienteId,
            filter.ClienteId,
            cancellationToken);

        return items
            .Where(r => CoincideFranjaFiltro(r, filter.HoraDesde, filter.HoraHasta))
            .Select(Map)
            .ToList();
    }

    public async Task<ReservaDto> CreateAsync(
        CreateReservaRequest request,
        int creadoPorUsuarioId,
        string rol,
        CancellationToken cancellationToken = default)
    {
        await FinalizarVencidasAsync(cancellationToken);
        var horaFin = ResolverHoraFin(request.HoraInicio);
        ValidarPersonas(request.Personas);
        RechazarSiHoraFinCumplida(request.Fecha, horaFin);

        var cliente = await ResolveClienteAltaAsync(request, creadoPorUsuarioId, rol, cancellationToken);
        var ambiente = await ResolverAmbienteAsync(request.AmbienteId, request.Personas, cancellationToken);

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            await FinalizarVencidasAsync(ct);
            await _disponibilidad.EnsureAlcanzaAsync(
                ambiente,
                request.Personas,
                request.Fecha,
                request.HoraInicio,
                horaFin,
                excluirReservaId: null,
                excluirEventoId: null,
                ct);

            var reserva = new Reserva
            {
                ClienteId = cliente.Id,
                AmbienteId = ambiente.Id,
                Fecha = request.Fecha,
                HoraInicio = request.HoraInicio,
                HoraFin = horaFin,
                Personas = request.Personas,
                Estado = EstadoReserva.Confirmada,
                CreadoPorUsuarioId = creadoPorUsuarioId,
                FechaCreacion = DateTime.UtcNow,
                Cliente = cliente,
                Ambiente = ambiente
            };

            await _reservas.AddAsync(reserva, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            return Map(reserva);
        }, cancellationToken);
    }

    public async Task<ReservaDto> UpdateAsync(
        int id,
        UpdateReservaRequest request,
        int usuarioId,
        string rol,
        CancellationToken cancellationToken = default)
    {
        await FinalizarVencidasAsync(cancellationToken);
        var horaFin = ResolverHoraFin(request.HoraInicio);
        ValidarPersonas(request.Personas);
        RechazarSiHoraFinCumplida(request.Fecha, horaFin);

        var reserva = await _reservas.GetByIdAsync(id, cancellationToken)
            ?? throw new AppException("Reserva no encontrada.", StatusCodes.Status404NotFound);

        await EnsureAccesoAsync(reserva, usuarioId, rol, cancellationToken);

        if (reserva.Estado != EstadoReserva.Confirmada)
            throw new AppException(
                "Solo se puede editar una reserva confirmada.",
                StatusCodes.Status409Conflict);

        var cliente = await ResolveClienteEdicionAsync(reserva, request, usuarioId, rol, cancellationToken);
        var ambiente = await ResolverAmbienteAsync(request.AmbienteId, request.Personas, cancellationToken);

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            await FinalizarVencidasAsync(ct);

            var actual = await _reservas.GetByIdAsync(id, ct)
                ?? throw new AppException("Reserva no encontrada.", StatusCodes.Status404NotFound);

            if (actual.Estado != EstadoReserva.Confirmada)
                throw new AppException(
                    "Solo se puede editar una reserva confirmada.",
                    StatusCodes.Status409Conflict);

            await _disponibilidad.EnsureAlcanzaAsync(
                ambiente,
                request.Personas,
                request.Fecha,
                request.HoraInicio,
                horaFin,
                excluirReservaId: actual.Id,
                excluirEventoId: null,
                ct);

            actual.ClienteId = cliente.Id;
            actual.AmbienteId = ambiente.Id;
            actual.Fecha = request.Fecha;
            actual.HoraInicio = request.HoraInicio;
            actual.HoraFin = horaFin;
            actual.Personas = request.Personas;
            actual.Cliente = cliente;
            actual.Ambiente = ambiente;

            await _reservas.UpdateAsync(actual, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            return Map(actual);
        }, cancellationToken);
    }

    public async Task<ReservaDto> CambiarEstadoAsync(
        int id,
        CambiarEstadoReservaRequest request,
        int usuarioId,
        string rol,
        CancellationToken cancellationToken = default)
    {
        await FinalizarVencidasAsync(cancellationToken);

        if (!Enum.TryParse<EstadoReserva>(request.Estado, out var nuevo)
            || nuevo is not (EstadoReserva.Cancelada or EstadoReserva.Finalizada))
            throw new AppException(
                "El estado debe ser Cancelada o Finalizada.",
                StatusCodes.Status400BadRequest);

        var reserva = await _reservas.GetByIdAsync(id, cancellationToken)
            ?? throw new AppException("Reserva no encontrada.", StatusCodes.Status404NotFound);

        await EnsureAccesoAsync(reserva, usuarioId, rol, cancellationToken);

        if (IsCliente(rol) && nuevo != EstadoReserva.Cancelada)
            throw new AppException("Solo podés cancelar tus reservas.", StatusCodes.Status403Forbidden);

        if (reserva.Estado != EstadoReserva.Confirmada)
            throw new AppException(
                "Solo se puede cambiar una reserva confirmada.",
                StatusCodes.Status409Conflict);

        reserva.Estado = nuevo;
        await _reservas.UpdateAsync(reserva, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(reserva);
    }

    public async Task<DisponibilidadAmbienteDto> ConsultarDisponibilidadAsync(
        int ambienteId,
        int personas,
        DateOnly fecha,
        TimeOnly horaInicio,
        int? excluirReservaId,
        CancellationToken cancellationToken = default)
    {
        await FinalizarVencidasAsync(cancellationToken);
        var horaFin = ResolverHoraFin(horaInicio);
        ValidarPersonas(personas);
        var ambiente = await ResolverAmbienteAsync(ambienteId, personas, cancellationToken);
        return await _disponibilidad.ConsultarAsync(
            ambiente,
            personas,
            fecha,
            horaInicio,
            horaFin,
            excluirReservaId,
            excluirEventoId: null,
            cancellationToken);
    }

    /// <summary>
    /// GET de listado o detalle puede persistir Confirmada → Finalizada
    /// cuando ahoraLocal &gt;= Fecha+HoraFin en America/Argentina/Cordoba.
    /// Cancelada no se toca.
    /// </summary>
    private async Task FinalizarVencidasAsync(CancellationToken cancellationToken)
    {
        var ahoraLocal = ReservaRules.AhoraLocal(_clock.GetUtcNow());
        var confirmadas = await _reservas.ListConfirmadasAsync(cancellationToken);
        var cambio = false;

        foreach (var reserva in confirmadas)
        {
            if (!ReservaRules.YaCumplioHoraFin(reserva.Fecha, reserva.HoraFin, ahoraLocal))
                continue;

            reserva.Estado = EstadoReserva.Finalizada;
            await _reservas.UpdateAsync(reserva, cancellationToken);
            cambio = true;
        }

        var eventos = await _eventos.ListConfirmadasAsync(cancellationToken);
        foreach (var evento in eventos)
        {
            if (!ReservaRules.YaCumplioHoraFin(evento.Fecha, evento.HoraFin, ahoraLocal))
                continue;

            evento.Estado = EstadoReserva.Finalizada;
            await _eventos.UpdateAsync(evento, cancellationToken);
            cambio = true;
        }

        if (cambio)
            await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Staff: ambienteId omitido = todos; &lt;= 0 o inexistente → 400.
    /// </summary>
    private async Task EnsureAmbienteFiltroAsync(int? ambienteId, CancellationToken cancellationToken)
    {
        if (!ambienteId.HasValue)
            return;

        if (ambienteId.Value <= 0)
            throw new AppException("ambienteId debe ser mayor a cero.", StatusCodes.Status400BadRequest);

        _ = await _ambientes.GetByIdAsync(ambienteId.Value, cancellationToken)
            ?? throw new AppException(
                $"Ambiente {ambienteId.Value} no encontrado.",
                StatusCodes.Status400BadRequest);
    }

    /// <summary>
    /// Staff: clienteId omitido = todos; &lt;= 0 o inexistente → 400.
    /// No exige cliente activo para consultar.
    /// </summary>
    private async Task EnsureClienteFiltroAsync(int? clienteId, CancellationToken cancellationToken)
    {
        if (!clienteId.HasValue)
            return;

        if (clienteId.Value <= 0)
            throw new AppException("clienteId debe ser mayor a cero.", StatusCodes.Status400BadRequest);

        _ = await _clientes.GetByIdAsync(clienteId.Value, cancellationToken)
            ?? throw new AppException(
                $"Cliente {clienteId.Value} no encontrado.",
                StatusCodes.Status400BadRequest);
    }

    private static void ValidarFranjaFiltro(TimeOnly? horaDesde, TimeOnly? horaHasta)
    {
        if (horaDesde.HasValue && horaHasta.HasValue && horaHasta.Value <= horaDesde.Value)
            throw new AppException(
                "Hora hasta debe ser posterior a Hora desde.",
                StatusCodes.Status400BadRequest);
    }

    /// <summary>
    /// Inclusión por solape con la franja del filtro. Contacto de extremos no entra.
    /// Ambas vacías: día completo. Solo desde D: HoraFin &gt; D. Solo hasta H: HoraInicio &lt; H.
    /// </summary>
    private static bool CoincideFranjaFiltro(Reserva reserva, TimeOnly? horaDesde, TimeOnly? horaHasta)
    {
        if (!horaDesde.HasValue && !horaHasta.HasValue)
            return true;

        var inicioFiltro = horaDesde ?? TimeOnly.MinValue;
        var finFiltro = horaHasta ?? TimeOnly.MaxValue;
        return ReservaRules.IntervalosSeSolapan(
            reserva.HoraInicio,
            reserva.HoraFin,
            inicioFiltro,
            finFiltro);
    }

    private static TimeOnly ResolverHoraFin(TimeOnly horaInicio)
    {
        if (!ReservaRules.TryCalcularHoraFin(horaInicio, out var horaFin))
            throw new AppException(
                "El horario de llegada es demasiado tarde para la duración de la reserva.",
                StatusCodes.Status400BadRequest);

        return horaFin;
    }

    private static void ValidarPersonas(int personas)
    {
        if (personas <= 0)
            throw new AppException(
                "La cantidad de personas debe ser mayor a cero.",
                StatusCodes.Status400BadRequest);

        if (personas > 100)
            throw new AppException(
                "La cantidad de personas no puede superar 100.",
                StatusCodes.Status400BadRequest);
    }

    private void RechazarSiHoraFinCumplida(DateOnly fecha, TimeOnly horaFin)
    {
        var ahoraLocal = ReservaRules.AhoraLocal(_clock.GetUtcNow());
        if (ReservaRules.YaCumplioHoraFin(fecha, horaFin, ahoraLocal))
            throw new AppException(
                "No se puede reservar un horario que ya venció.",
                StatusCodes.Status400BadRequest);
    }

    private async Task<Ambiente> ResolverAmbienteAsync(
        int ambienteId,
        int personas,
        CancellationToken cancellationToken)
    {
        if (ambienteId <= 0)
            throw new AppException("El ambiente es obligatorio.", StatusCodes.Status400BadRequest);

        var ambiente = await _ambientes.GetByIdAsync(ambienteId, cancellationToken)
            ?? throw new AppException("Ambiente no encontrado.", StatusCodes.Status400BadRequest);

        if (personas > ambiente.CapacidadMaxima)
            throw new AppException(
                $"El {ambiente.Nombre} admite hasta {ambiente.CapacidadMaxima} personas.",
                StatusCodes.Status400BadRequest);

        return ambiente;
    }

    private async Task<Cliente> ResolveClienteAltaAsync(
        CreateReservaRequest request,
        int usuarioId,
        string rol,
        CancellationToken cancellationToken)
        => await ResolveClienteAsync(request.ClienteId, usuarioId, rol, exigirStaffClienteId: true, cancellationToken);

    private async Task<Cliente> ResolveClienteEdicionAsync(
        Reserva reserva,
        UpdateReservaRequest request,
        int usuarioId,
        string rol,
        CancellationToken cancellationToken)
    {
        if (IsCliente(rol))
        {
            var vinculado = await _clientes.GetByUsuarioIdAsync(usuarioId, cancellationToken)
                ?? throw new AppException(
                    "No hay un cliente vinculado a tu usuario.",
                    StatusCodes.Status400BadRequest);

            if (!vinculado.Activo)
                throw new AppException("El cliente vinculado está inactivo.", StatusCodes.Status400BadRequest);

            if (request.ClienteId.HasValue && request.ClienteId.Value != vinculado.Id)
                throw new AppException(
                    "No podés cambiar la reserva a otro cliente.",
                    StatusCodes.Status403Forbidden);

            return vinculado;
        }

        return await ResolveClienteAsync(request.ClienteId, usuarioId, rol, exigirStaffClienteId: true, cancellationToken);
    }

    private async Task<Cliente> ResolveClienteAsync(
        int? clienteId,
        int usuarioId,
        string rol,
        bool exigirStaffClienteId,
        CancellationToken cancellationToken)
    {
        if (IsCliente(rol))
        {
            var vinculado = await _clientes.GetByUsuarioIdAsync(usuarioId, cancellationToken)
                ?? throw new AppException(
                    "No hay un cliente vinculado a tu usuario.",
                    StatusCodes.Status400BadRequest);

            if (!vinculado.Activo)
                throw new AppException("El cliente vinculado está inactivo.", StatusCodes.Status400BadRequest);

            if (clienteId.HasValue && clienteId.Value != vinculado.Id)
                throw new AppException(
                    "No podés reservar a nombre de otro cliente.",
                    StatusCodes.Status403Forbidden);

            return vinculado;
        }

        if (!IsStaff(rol))
            throw new AppException("No tenés permiso para crear reservas.", StatusCodes.Status403Forbidden);

        if (exigirStaffClienteId && !clienteId.HasValue)
            throw new AppException("ClienteId es obligatorio.", StatusCodes.Status400BadRequest);

        var cliente = await _clientes.GetByIdAsync(clienteId!.Value, cancellationToken)
            ?? throw new AppException("Cliente no encontrado.", StatusCodes.Status400BadRequest);

        if (!cliente.Activo)
            throw new AppException("El cliente está inactivo.", StatusCodes.Status400BadRequest);

        return cliente;
    }

    private async Task EnsureAccesoAsync(
        Reserva reserva,
        int usuarioId,
        string rol,
        CancellationToken cancellationToken)
    {
        if (IsStaff(rol))
            return;

        if (!IsCliente(rol))
            throw new AppException("No tenés permiso para acceder a esta reserva.", StatusCodes.Status403Forbidden);

        var cliente = await _clientes.GetByUsuarioIdAsync(usuarioId, cancellationToken);
        if (cliente is null || reserva.ClienteId != cliente.Id)
            throw new AppException("No podés acceder a una reserva ajena.", StatusCodes.Status403Forbidden);
    }

    private static ReservaDto Map(Reserva reserva)
        => new()
        {
            Id = reserva.Id,
            ClienteId = reserva.ClienteId,
            ClienteNombre = reserva.Cliente?.Nombre ?? string.Empty,
            AmbienteId = reserva.AmbienteId,
            AmbienteNombre = reserva.Ambiente?.Nombre ?? string.Empty,
            Fecha = reserva.Fecha,
            HoraInicio = reserva.HoraInicio,
            HoraFin = reserva.HoraFin,
            Personas = reserva.Personas,
            Estado = reserva.Estado.ToString(),
            PedidoId = reserva.PedidoId,
            CreadoPorUsuarioId = reserva.CreadoPorUsuarioId,
            FechaCreacion = reserva.FechaCreacion
        };

    private static bool IsCliente(string rol)
        => string.Equals(rol, RolesSistema.Cliente, StringComparison.Ordinal);

    private static bool IsStaff(string rol)
        => string.Equals(rol, RolesSistema.Admin, StringComparison.Ordinal)
           || string.Equals(rol, RolesSistema.Empleado, StringComparison.Ordinal);

    private static class StatusCodes
    {
        public const int Status400BadRequest = 400;
        public const int Status403Forbidden = 403;
        public const int Status404NotFound = 404;
        public const int Status409Conflict = 409;
    }
}
