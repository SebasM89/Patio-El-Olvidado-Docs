using PatioElOlvidado.Application.Common;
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
    private readonly IMesaRepository _mesas;
    private readonly IAmbienteRepository _ambientes;
    private readonly IClienteRepository _clientes;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    public EventoService(
        IEventoRepository eventos,
        IReservaRepository reservas,
        IMesaRepository mesas,
        IAmbienteRepository ambientes,
        IClienteRepository clientes,
        IUnitOfWork unitOfWork,
        TimeProvider clock)
    {
        _eventos = eventos;
        _reservas = reservas;
        _mesas = mesas;
        _ambientes = ambientes;
        _clientes = clientes;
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
            var mesas = await AsignarMesasAsync(
                ambiente,
                request.Personas,
                request.Fecha,
                request.HoraInicio,
                request.HoraFin,
                excluirEventoId: null,
                ct);
            await EnsureSinSolapeAsync(mesas, request.Fecha, request.HoraInicio, request.HoraFin, excluirEventoId: null, ct);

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
            AsignarMesas(evento, mesas);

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

            var mesas = await AsignarMesasAsync(
                ambiente,
                request.Personas,
                request.Fecha,
                request.HoraInicio,
                request.HoraFin,
                excluirEventoId: actual.Id,
                ct);

            await EnsureSinSolapeAsync(
                mesas,
                request.Fecha,
                request.HoraInicio,
                request.HoraFin,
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
            AsignarMesas(actual, mesas);

            await _eventos.UpdateAsync(actual, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            return Map(actual);
        }, cancellationToken);
    }

    public async Task<AsignacionMesasDto> PrevisualizarAsignacionAsync(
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
        var mesas = await AsignarMesasAsync(
            ambiente,
            personas,
            fecha,
            horaInicio,
            horaFin,
            excluirEventoId,
            cancellationToken);
        return new AsignacionMesasDto
        {
            Mesas = mesas
                .OrderBy(m => m.Numero)
                .Select(m => new MesaEnEventoDto { Id = m.Id, Numero = m.Numero, Capacidad = m.Capacidad })
                .ToList(),
            CapacidadTotal = mesas.Sum(m => m.Capacidad)
        };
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

    private async Task<IReadOnlyList<Mesa>> AsignarMesasAsync(
        Ambiente ambiente,
        int personas,
        DateOnly fecha,
        TimeOnly horaInicio,
        TimeOnly horaFin,
        int? excluirEventoId,
        CancellationToken cancellationToken)
    {
        var delAmbiente = await _mesas.ListAsync(ambiente.Id, cancellationToken);
        if (delAmbiente.Count == 0)
            throw new AppException("Este ambiente no tiene mesas.", StatusCodes.Status400BadRequest);

        var libres = new List<Mesa>();
        foreach (var mesa in delAmbiente)
        {
            if (await MesaLibreAsync(mesa.Id, fecha, horaInicio, horaFin, excluirEventoId, excluirReservaId: null, cancellationToken))
                libres.Add(mesa);
        }

        var elegidas = MesaAsignacion.Elegir(libres, personas);
        if (elegidas is null)
            throw new AppException(
                $"No hay mesas libres en {ambiente.Nombre} para {personas} personas en ese horario.",
                StatusCodes.Status409Conflict);

        return elegidas;
    }

    private async Task<bool> MesaLibreAsync(
        int mesaId,
        DateOnly fecha,
        TimeOnly horaInicio,
        TimeOnly horaFin,
        int? excluirEventoId,
        int? excluirReservaId,
        CancellationToken cancellationToken)
    {
        var reservas = await _reservas.ListByMesaYFechaAsync(mesaId, fecha, cancellationToken);
        if (reservas.Any(r =>
                r.Estado == EstadoReserva.Confirmada
                && (!excluirReservaId.HasValue || r.Id != excluirReservaId.Value)
                && ReservaRules.IntervalosSeSolapan(r.HoraInicio, r.HoraFin, horaInicio, horaFin)))
            return false;

        var eventos = await _eventos.ListByMesaYFechaAsync(mesaId, fecha, cancellationToken);
        return !eventos.Any(e =>
            e.Estado == EstadoReserva.Confirmada
            && (!excluirEventoId.HasValue || e.Id != excluirEventoId.Value)
            && ReservaRules.IntervalosSeSolapan(e.HoraInicio, e.HoraFin, horaInicio, horaFin));
    }

    private static void AsignarMesas(Evento evento, IReadOnlyList<Mesa> mesas)
    {
        var deseadas = mesas.Select(m => m.Id).ToHashSet();
        foreach (var vieja in evento.EventoMesas.Where(em => !deseadas.Contains(em.MesaId)).ToList())
            evento.EventoMesas.Remove(vieja);

        var ya = evento.EventoMesas.Select(em => em.MesaId).ToHashSet();
        foreach (var mesa in mesas.Where(m => !ya.Contains(m.Id)))
            evento.EventoMesas.Add(new EventoMesa { MesaId = mesa.Id, Mesa = mesa });
    }

    private async Task EnsureSinSolapeAsync(
        IReadOnlyList<Mesa> mesas,
        DateOnly fecha,
        TimeOnly horaInicio,
        TimeOnly horaFin,
        int? excluirEventoId,
        CancellationToken cancellationToken)
    {
        foreach (var mesa in mesas)
        {
            var reservas = await _reservas.ListByMesaYFechaAsync(mesa.Id, fecha, cancellationToken);
            var reservaSolapa = reservas.Any(r =>
                r.Estado == EstadoReserva.Confirmada
                && ReservaRules.IntervalosSeSolapan(r.HoraInicio, r.HoraFin, horaInicio, horaFin));

            if (reservaSolapa)
                throw new AppException(
                    $"La mesa {mesa.Numero} ya tiene una reserva confirmada que se superpone en ese horario.",
                    StatusCodes.Status409Conflict);

            var eventos = await _eventos.ListByMesaYFechaAsync(mesa.Id, fecha, cancellationToken);
            var eventoSolapa = eventos.Any(e =>
                e.Estado == EstadoReserva.Confirmada
                && (!excluirEventoId.HasValue || e.Id != excluirEventoId.Value)
                && ReservaRules.IntervalosSeSolapan(e.HoraInicio, e.HoraFin, horaInicio, horaFin));

            if (eventoSolapa)
                throw new AppException(
                    $"La mesa {mesa.Numero} ya tiene un evento confirmado que se superpone en ese horario.",
                    StatusCodes.Status409Conflict);
        }
    }

    private static EventoDto Map(Evento evento)
    {
        var mesas = evento.EventoMesas
            .Select(em => em.Mesa)
            .Where(m => m is not null)
            .OrderBy(m => m!.Numero)
            .ThenBy(m => m!.Id)
            .Select(m => new MesaEnEventoDto
            {
                Id = m!.Id,
                Numero = m.Numero,
                Capacidad = m.Capacidad
            })
            .ToList();

        return new EventoDto
        {
            Id = evento.Id,
            ClienteId = evento.ClienteId,
            ClienteNombre = evento.Cliente?.Nombre ?? string.Empty,
            AmbienteId = evento.AmbienteId,
            AmbienteNombre = evento.Ambiente?.Nombre ?? string.Empty,
            AmbienteCapacidadMaxima = evento.Ambiente?.CapacidadMaxima ?? 0,
            Personas = evento.Personas,
            Mesas = mesas,
            CapacidadTotal = mesas.Sum(m => m.Capacidad),
            Fecha = evento.Fecha,
            HoraInicio = evento.HoraInicio,
            HoraFin = evento.HoraFin,
            Estado = evento.Estado.ToString(),
            CreadoPorUsuarioId = evento.CreadoPorUsuarioId,
            FechaCreacion = evento.FechaCreacion
        };
    }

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
