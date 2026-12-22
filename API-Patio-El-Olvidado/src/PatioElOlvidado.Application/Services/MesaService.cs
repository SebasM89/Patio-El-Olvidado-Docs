using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Mesas;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Entities;

namespace PatioElOlvidado.Application.Services;

public class MesaService : IMesaService
{
    private readonly IMesaRepository _mesas;
    private readonly IAmbienteRepository _ambientes;
    private readonly IReservaRepository _reservas;
    private readonly IEventoRepository _eventos;
    private readonly IUnitOfWork _unitOfWork;

    public MesaService(
        IMesaRepository mesas,
        IAmbienteRepository ambientes,
        IReservaRepository reservas,
        IEventoRepository eventos,
        IUnitOfWork unitOfWork)
    {
        _mesas = mesas;
        _ambientes = ambientes;
        _reservas = reservas;
        _eventos = eventos;
        _unitOfWork = unitOfWork;
    }

    public async Task<IReadOnlyList<MesaDto>> ListAsync(
        int? ambienteId = null,
        CancellationToken cancellationToken = default)
    {
        if (ambienteId.HasValue)
        {
            if (ambienteId.Value <= 0)
                throw new AppException("ambienteId debe ser mayor a cero.", StatusCodes.Status400BadRequest);

            _ = await _ambientes.GetByIdAsync(ambienteId.Value, cancellationToken)
                ?? throw new AppException(
                    $"Ambiente {ambienteId.Value} no encontrado.",
                    StatusCodes.Status400BadRequest);
        }

        var mesas = await _mesas.ListAsync(ambienteId, cancellationToken);
        return mesas.Select(Map).ToList();
    }

    public async Task<MesaDto> CreateAsync(CreateMesaRequest request, CancellationToken cancellationToken = default)
    {
        var ambiente = await ResolverAmbienteAsync(request.AmbienteId, cancellationToken);
        var ubicacion = NormalizarUbicacion(request.Ubicacion);
        await EnsureNumeroLibreAsync(request.Numero, excluirId: null, cancellationToken);
        await EnsureSumaAmbienteAsync(ambiente, request.Capacidad, excluirMesaId: null, cancellationToken);

        var mesa = new Mesa
        {
            Numero = request.Numero,
            Capacidad = request.Capacidad,
            Ubicacion = ubicacion,
            AmbienteId = ambiente.Id,
            Ambiente = ambiente
        };
        await _mesas.AddAsync(mesa, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        mesa.Ambiente = ambiente;
        return Map(mesa);
    }

    public async Task<MesaDto> UpdateAsync(int id, UpdateMesaRequest request, CancellationToken cancellationToken = default)
    {
        var mesa = await _mesas.GetByIdAsync(id, cancellationToken)
            ?? throw new AppException("Mesa no encontrada.", StatusCodes.Status404NotFound);

        var ambiente = await ResolverAmbienteAsync(request.AmbienteId, cancellationToken);
        var ubicacion = NormalizarUbicacion(request.Ubicacion);
        await EnsureNumeroLibreAsync(request.Numero, mesa.Id, cancellationToken);
        await EnsureSumaAmbienteAsync(ambiente, request.Capacidad, mesa.Id, cancellationToken);
        await EnsureCapacidadAlcanzaOcupacionAsync(mesa, request.Capacidad, request.AmbienteId, cancellationToken);

        mesa.Numero = request.Numero;
        mesa.Capacidad = request.Capacidad;
        mesa.Ubicacion = ubicacion;
        mesa.AmbienteId = ambiente.Id;
        mesa.Ambiente = ambiente;
        await _mesas.UpdateAsync(mesa, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(mesa);
    }

    private async Task<Ambiente> ResolverAmbienteAsync(int ambienteId, CancellationToken cancellationToken)
    {
        if (ambienteId <= 0)
            throw new AppException("El ambiente es obligatorio.", StatusCodes.Status400BadRequest);

        return await _ambientes.GetByIdAsync(ambienteId, cancellationToken)
            ?? throw new AppException("Ambiente no encontrado.", StatusCodes.Status400BadRequest);
    }

    private async Task EnsureSumaAmbienteAsync(
        Ambiente ambiente,
        int capacidadNueva,
        int? excluirMesaId,
        CancellationToken cancellationToken)
    {
        var suma = await _mesas.SumCapacidadByAmbienteAsync(ambiente.Id, excluirMesaId, cancellationToken);
        if (suma + capacidadNueva > ambiente.CapacidadMaxima)
            throw new AppException(
                $"Las mesas de {ambiente.Nombre} no pueden sumar más de 100.",
                StatusCodes.Status400BadRequest);
    }

    private async Task EnsureNumeroLibreAsync(int numero, int? excluirId, CancellationToken cancellationToken)
    {
        var existente = await _mesas.GetByNumeroAsync(numero, cancellationToken);
        if (existente is not null && existente.Id != excluirId)
            throw new AppException($"Ya existe la mesa {numero}.", StatusCodes.Status409Conflict);
    }

    private async Task EnsureCapacidadAlcanzaOcupacionAsync(
        Mesa mesa,
        int capacidadNueva,
        int ambienteNuevoId,
        CancellationToken cancellationToken)
    {
        var bajaCapacidad = capacidadNueva < mesa.Capacidad;
        var cambiaAmbiente = ambienteNuevoId != mesa.AmbienteId;
        if (!bajaCapacidad && !cambiaAmbiente)
            return;

        if (bajaCapacidad)
        {
            var confirmadas = await _reservas.ListConfirmadasPorMesaAsync(mesa.Id, cancellationToken);
            foreach (var reserva in confirmadas)
            {
                var suma = SumaReservaConCapacidadNueva(reserva, mesa.Id, capacidadNueva);
                if (reserva.Personas > suma)
                    throw new AppException(
                        $"La mesa {mesa.Numero} no puede quedar en {capacidadNueva} personas: hay una reserva confirmada de {reserva.Personas} y las mesas juntas quedarían en {suma}.",
                        StatusCodes.Status409Conflict);
            }
        }

        var eventos = await _eventos.ListConfirmadasPorMesaAsync(mesa.Id, cancellationToken);
        foreach (var evento in eventos)
        {
            if (cambiaAmbiente && evento.AmbienteId != ambienteNuevoId)
                throw new AppException(
                    $"La mesa {mesa.Numero} no puede cambiar de ambiente: hay un evento confirmado de {evento.Personas} personas.",
                    StatusCodes.Status409Conflict);

            if (!bajaCapacidad)
                continue;

            var suma = SumaEventoConCapacidadNueva(evento, mesa.Id, capacidadNueva);
            if (evento.Personas > suma)
                throw new AppException(
                    $"La mesa {mesa.Numero} no puede quedar en {capacidadNueva} personas: hay un evento confirmado de {evento.Personas} y las mesas quedarían en {suma}.",
                    StatusCodes.Status409Conflict);
        }
    }

    private static int SumaReservaConCapacidadNueva(Reserva reserva, int mesaId, int capacidadNueva)
    {
        var mesas = reserva.ReservaMesas
            .Select(rm => rm.Mesa)
            .Where(m => m is not null)
            .ToList();
        if (mesas.Count == 0 && reserva.Mesa is not null)
            mesas.Add(reserva.Mesa);

        if (mesas.Count == 0)
            return capacidadNueva;

        return mesas.Sum(m => m!.Id == mesaId ? capacidadNueva : m.Capacidad);
    }

    private static int SumaEventoConCapacidadNueva(Evento evento, int mesaId, int capacidadNueva)
    {
        var mesas = evento.EventoMesas
            .Select(em => em.Mesa)
            .Where(m => m is not null)
            .ToList();

        if (mesas.Count == 0)
            return capacidadNueva;

        return mesas.Sum(m => m!.Id == mesaId ? capacidadNueva : m.Capacidad);
    }

    private static string? NormalizarUbicacion(string? ubicacion)
    {
        if (string.IsNullOrWhiteSpace(ubicacion))
            return null;
        return ubicacion.Trim();
    }

    private static MesaDto Map(Mesa mesa) => new()
    {
        Id = mesa.Id,
        Numero = mesa.Numero,
        Capacidad = mesa.Capacidad,
        Ubicacion = mesa.Ubicacion,
        AmbienteId = mesa.AmbienteId,
        AmbienteNombre = mesa.Ambiente?.Nombre ?? string.Empty
    };

    private static class StatusCodes
    {
        public const int Status400BadRequest = 400;
        public const int Status404NotFound = 404;
        public const int Status409Conflict = 409;
    }
}
