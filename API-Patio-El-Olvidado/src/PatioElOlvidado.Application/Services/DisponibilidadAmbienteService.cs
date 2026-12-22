using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Ambientes;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Application.Services;

public class DisponibilidadAmbienteService : IDisponibilidadAmbienteService
{
    private readonly IReservaRepository _reservas;
    private readonly IEventoRepository _eventos;

    public DisponibilidadAmbienteService(
        IReservaRepository reservas,
        IEventoRepository eventos)
    {
        _reservas = reservas;
        _eventos = eventos;
    }

    public async Task<DisponibilidadAmbienteDto> ConsultarAsync(
        Ambiente ambiente,
        int personas,
        DateOnly fecha,
        TimeOnly horaInicio,
        TimeOnly horaFin,
        int? excluirReservaId,
        int? excluirEventoId,
        CancellationToken cancellationToken = default)
    {
        var reservas = await _reservas.ListByAmbienteYFechaAsync(ambiente.Id, fecha, cancellationToken);
        var eventos = await _eventos.ListByAmbienteYFechaAsync(ambiente.Id, fecha, cancellationToken);

        var franjas = reservas
            .Where(r =>
                r.Estado == EstadoReserva.Confirmada
                && (!excluirReservaId.HasValue || r.Id != excluirReservaId.Value))
            .Select(r => new OcupacionAmbiente.Franja(r.HoraInicio, r.HoraFin, r.Personas))
            .Concat(eventos
                .Where(e =>
                    e.Estado == EstadoReserva.Confirmada
                    && (!excluirEventoId.HasValue || e.Id != excluirEventoId.Value))
                .Select(e => new OcupacionAmbiente.Franja(e.HoraInicio, e.HoraFin, e.Personas)));

        var ocupadas = OcupacionAmbiente.PicoConcurrente(franjas, horaInicio, horaFin);
        var disponible = Math.Max(0, ambiente.CapacidadMaxima - ocupadas);

        return new DisponibilidadAmbienteDto
        {
            AmbienteId = ambiente.Id,
            AmbienteNombre = ambiente.Nombre,
            CapacidadMaxima = ambiente.CapacidadMaxima,
            PersonasOcupadas = ocupadas,
            CapacidadDisponible = disponible,
            PersonasSolicitadas = personas,
            Alcanza = ocupadas + personas <= ambiente.CapacidadMaxima
        };
    }

    public async Task EnsureAlcanzaAsync(
        Ambiente ambiente,
        int personas,
        DateOnly fecha,
        TimeOnly horaInicio,
        TimeOnly horaFin,
        int? excluirReservaId,
        int? excluirEventoId,
        CancellationToken cancellationToken = default)
    {
        var disponibilidad = await ConsultarAsync(
            ambiente,
            personas,
            fecha,
            horaInicio,
            horaFin,
            excluirReservaId,
            excluirEventoId,
            cancellationToken);

        if (!disponibilidad.Alcanza)
            throw new AppException(
                OcupacionAmbiente.MensajeSinCupo(
                    ambiente.Nombre,
                    personas,
                    disponibilidad.CapacidadDisponible),
                409);
    }
}
