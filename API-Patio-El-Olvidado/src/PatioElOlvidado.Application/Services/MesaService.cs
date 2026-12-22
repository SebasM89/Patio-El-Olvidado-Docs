using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Mesas;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Entities;

namespace PatioElOlvidado.Application.Services;

public class MesaService : IMesaService
{
    private readonly IMesaRepository _mesas;
    private readonly IAmbienteRepository _ambientes;
    private readonly IUnitOfWork _unitOfWork;

    public MesaService(
        IMesaRepository mesas,
        IAmbienteRepository ambientes,
        IUnitOfWork unitOfWork)
    {
        _mesas = mesas;
        _ambientes = ambientes;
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
