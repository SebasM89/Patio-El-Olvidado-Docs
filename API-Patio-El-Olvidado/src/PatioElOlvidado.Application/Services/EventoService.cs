using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Ambientes;
using PatioElOlvidado.Application.DTOs.Eventos;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Constants;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Application.Services;

public class EventoService : IEventoService
{
    private readonly IEventoRepository _eventos;
    private readonly IReservaRepository _reservas;
    private readonly IAmbienteRepository _ambientes;
    private readonly IClienteRepository _clientes;
    private readonly IDisponibilidadAmbienteService _disponibilidad;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    public EventoService(
        IEventoRepository eventos,
        IReservaRepository reservas,
        IAmbienteRepository ambientes,
        IClienteRepository clientes,
        IDisponibilidadAmbienteService disponibilidad,
        IUnitOfWork unitOfWork,
        TimeProvider clock)
    {
        _eventos = eventos;
        _reservas = reservas;
        _ambientes = ambientes;
        _clientes = clientes;
        _disponibilidad = disponibilidad;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<EventoDto?> GetByIdAsync(
        int id,
        string rol,
        CancellationToken cancellationToken = default)
    {
        EnsureStaff(rol);
        await FinalizarVencidasAsync(cancellationToken);

        var evento = await _eventos.GetByIdAsync(id, cancellationToken);
        return evento is null ? null : Map(evento);
    }

    public async Task<IReadOnlyList<EventoDto>> ListAsync(
        EventoFilterQuery filter,
        string rol,
        CancellationToken cancellationToken = default)
    {
        EnsureStaff(rol);

        if (filter.Fecha is null || filter.Fecha == default)
            throw new AppException("La fecha es obligatoria.", StatusCodes.Status400BadRequest);

        await EnsureAmbienteFiltroAsync(filter.AmbienteId, cancellationToken);
        await FinalizarVencidasAsync(cancellationToken);

        var items = await _eventos.ListByFechaAsync(filter.Fecha.Value, filter.AmbienteId, cancellationToken);
        return items.Select(Map).ToList();
    }

    public async Task<EventoDto> CreateAsync(
        CreateEventoRequest request,
        int creadoPorUsuarioId,
        string rol,
        CancellationToken cancellationToken = default)
    {
        EnsureStaff(rol);
        await FinalizarVencidasAsync(cancellationToken);
        ValidarFranjaYPersonas(request.HoraInicio, request.HoraFin, request.Personas);
        RechazarSiHoraFinCumplida(request.Fecha, request.HoraFin);

        var cliente = await ResolverClienteAsync(request.ClienteId, cancellationToken);
        var ambiente = await ResolverAmbienteAsync(request.AmbienteId, cancellationToken);
        ValidarPersonasAmbiente(request.Personas, ambiente);

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            await FinalizarVencidasAsync(ct);
            await _disponibilidad.EnsureAlcanzaAsync(
                ambiente,
                request.Personas,
                request.Fecha,
                request.HoraInicio,
                request.HoraFin,
                excluirReservaId: null,
                excluirEventoId: null,
                ct);

            var evento = new Evento
            {
                ClienteId = cliente.Id,
                AmbienteId = ambiente.Id,
                Fecha = request.Fecha,
                HoraInicio = request.HoraInicio,
                HoraFin = request.HoraFin,
                Personas = request.Personas,
                Estado = EstadoReserva.Confirmada,
                CreadoPorUsuarioId = creadoPorUsuarioId,
                FechaCreacion = DateTime.UtcNow,
                Cliente = cliente,
                Ambiente = ambiente
            };

            await _eventos.AddAsync(evento, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            return Map(evento);
        }, cancellationToken);
    }

    public async Task<EventoDto> UpdateAsync(
        int id,
        UpdateEventoRequest request,
        string rol,
        CancellationToken cancellationToken = default)
    {
        EnsureStaff(rol);
        await FinalizarVencidasAsync(cancellationToken);
        ValidarFranjaYPersonas(request.HoraInicio, request.HoraFin, request.Personas);
        RechazarSiHoraFinCumplida(request.Fecha, request.HoraFin);

        var evento = await _eventos.GetByIdAsync(id, cancellationToken)
            ?? throw new AppException("Evento no encontrado.", StatusCodes.Status404NotFound);

        if (evento.Estado != EstadoReserva.Confirmada)
            throw new AppException(
                "Solo se puede editar un evento confirmado.",
                StatusCodes.Status409Conflict);

        var cliente = await ResolverClienteAsync(request.ClienteId, cancellationToken);
        var ambiente = await ResolverAmbienteAsync(request.AmbienteId, cancellationToken);
        ValidarPersonasAmbiente(request.Personas, ambiente);

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            await FinalizarVencidasAsync(ct);

            var actual = await _eventos.GetByIdAsync(id, ct)
                ?? throw new AppException("Evento no encontrado.", StatusCodes.Status404NotFound);

            if (actual.Estado != EstadoReserva.Confirmada)
                throw new AppException(
                    "Solo se puede editar un evento confirmado.",
                    StatusCodes.Status409Conflict);

            await _disponibilidad.EnsureAlcanzaAsync(
                ambiente,
                request.Personas,
                request.Fecha,
                request.HoraInicio,
                request.HoraFin,
                excluirReservaId: null,
                excluirEventoId: actual.Id,
                ct);

            actual.ClienteId = cliente.Id;
            actual.AmbienteId = ambiente.Id;
            actual.Fecha = request.Fecha;
            actual.HoraInicio = request.HoraInicio;
            actual.HoraFin = request.HoraFin;
            actual.Personas = request.Personas;
            actual.Cliente = cliente;
            actual.Ambiente = ambiente;

            await _eventos.UpdateAsync(actual, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            return Map(actual);
        }, cancellationToken);
    }

    public async Task<DisponibilidadAmbienteDto> ConsultarDisponibilidadAsync(
        int ambienteId,
        int personas,
        DateOnly fecha,
        TimeOnly horaInicio,
        TimeOnly horaFin,
        int? excluirEventoId,
        string rol,
        CancellationToken cancellationToken = default)
    {
        EnsureStaff(rol);
        await FinalizarVencidasAsync(cancellationToken);
        ValidarFranjaYPersonas(horaInicio, horaFin, personas);
        var ambiente = await ResolverAmbienteAsync(ambienteId, cancellationToken);
        ValidarPersonasAmbiente(personas, ambiente);
        return await _disponibilidad.ConsultarAsync(
            ambiente,
            personas,
            fecha,
            horaInicio,
            horaFin,
            excluirReservaId: null,
            excluirEventoId,
            cancellationToken);
    }

    public async Task<EventoDto> CambiarEstadoAsync(
        int id,
        CambiarEstadoEventoRequest request,
        string rol,
        CancellationToken cancellationToken = default)
    {
        EnsureStaff(rol);
        await FinalizarVencidasAsync(cancellationToken);

        if (!Enum.TryParse<EstadoReserva>(request.Estado, out var nuevo)
            || nuevo is not (EstadoReserva.Cancelada or EstadoReserva.Finalizada))
            throw new AppException(
                "El estado debe ser Cancelada o Finalizada.",
                StatusCodes.Status400BadRequest);

        var evento = await _eventos.GetByIdAsync(id, cancellationToken)
            ?? throw new AppException("Evento no encontrado.", StatusCodes.Status404NotFound);

        if (evento.Estado != EstadoReserva.Confirmada)
            throw new AppException(
                "Solo se puede cambiar un evento confirmado.",
                StatusCodes.Status409Conflict);

        evento.Estado = nuevo;
        await _eventos.UpdateAsync(evento, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(evento);
    }

    private async Task FinalizarVencidasAsync(CancellationToken cancellationToken)
    {
        var ahoraLocal = ReservaRules.AhoraLocal(_clock.GetUtcNow());
        var cambio = false;

        var reservas = await _reservas.ListConfirmadasAsync(cancellationToken);
        foreach (var reserva in reservas)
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

    private static void ValidarFranjaYPersonas(TimeOnly horaInicio, TimeOnly horaFin, int personas)
    {
        if (horaFin <= horaInicio)
            throw new AppException(
                "La hora de fin debe ser posterior a la hora de inicio.",
                StatusCodes.Status400BadRequest);

        if (personas <= 0)
            throw new AppException(
                "La cantidad de personas debe ser mayor a cero.",
                StatusCodes.Status400BadRequest);

        if (personas > 100)
            throw new AppException(
                "La cantidad de personas no puede superar 100.",
                StatusCodes.Status400BadRequest);
    }

    private static void ValidarPersonasAmbiente(int personas, Ambiente ambiente)
    {
        if (personas > ambiente.CapacidadMaxima)
            throw new AppException(
                $"El {ambiente.Nombre} admite hasta {ambiente.CapacidadMaxima} personas.",
                StatusCodes.Status400BadRequest);
    }

    private void RechazarSiHoraFinCumplida(DateOnly fecha, TimeOnly horaFin)
    {
        var ahoraLocal = ReservaRules.AhoraLocal(_clock.GetUtcNow());
        if (ReservaRules.YaCumplioHoraFin(fecha, horaFin, ahoraLocal))
            throw new AppException(
                "No se puede registrar un evento cuya hora de fin ya se cumplió.",
                StatusCodes.Status400BadRequest);
    }

    private async Task<Cliente> ResolverClienteAsync(int clienteId, CancellationToken cancellationToken)
    {
        if (clienteId <= 0)
            throw new AppException("ClienteId es obligatorio.", StatusCodes.Status400BadRequest);

        var cliente = await _clientes.GetByIdAsync(clienteId, cancellationToken)
            ?? throw new AppException("Cliente no encontrado.", StatusCodes.Status400BadRequest);

        if (!cliente.Activo)
            throw new AppException("El cliente está inactivo.", StatusCodes.Status400BadRequest);

        return cliente;
    }

    private async Task<Ambiente> ResolverAmbienteAsync(int ambienteId, CancellationToken cancellationToken)
    {
        if (ambienteId <= 0)
            throw new AppException("El ambiente es obligatorio.", StatusCodes.Status400BadRequest);

        return await _ambientes.GetByIdAsync(ambienteId, cancellationToken)
            ?? throw new AppException("Ambiente no encontrado.", StatusCodes.Status400BadRequest);
    }

    private static EventoDto Map(Evento evento)
        => new()
        {
            Id = evento.Id,
            ClienteId = evento.ClienteId,
            ClienteNombre = evento.Cliente?.Nombre ?? string.Empty,
            AmbienteId = evento.AmbienteId,
            AmbienteNombre = evento.Ambiente?.Nombre ?? string.Empty,
            AmbienteCapacidadMaxima = evento.Ambiente?.CapacidadMaxima ?? 0,
            Personas = evento.Personas,
            Fecha = evento.Fecha,
            HoraInicio = evento.HoraInicio,
            HoraFin = evento.HoraFin,
            Estado = evento.Estado.ToString(),
            CreadoPorUsuarioId = evento.CreadoPorUsuarioId,
            FechaCreacion = evento.FechaCreacion
        };

    private static void EnsureStaff(string rol)
    {
        if (string.Equals(rol, RolesSistema.Admin, StringComparison.Ordinal)
            || string.Equals(rol, RolesSistema.Empleado, StringComparison.Ordinal))
            return;

        throw new AppException("No tenés permiso para operar eventos.", StatusCodes.Status403Forbidden);
    }

    private static class StatusCodes
    {
        public const int Status400BadRequest = 400;
        public const int Status403Forbidden = 403;
        public const int Status404NotFound = 404;
        public const int Status409Conflict = 409;
    }
}
