using PatioElOlvidado.Application.DTOs.Ambientes;
using PatioElOlvidado.Domain.Entities;

namespace PatioElOlvidado.Application.Interfaces;

/// <summary>Cálculo compartido de cupo por ambiente para reservas y eventos (RN-06 / RN-20).</summary>
public interface IDisponibilidadAmbienteService
{
    Task<DisponibilidadAmbienteDto> ConsultarAsync(
        Ambiente ambiente,
        int personas,
        DateOnly fecha,
        TimeOnly horaInicio,
        TimeOnly horaFin,
        int? excluirReservaId,
        int? excluirEventoId,
        CancellationToken cancellationToken = default);

    Task EnsureAlcanzaAsync(
        Ambiente ambiente,
        int personas,
        DateOnly fecha,
        TimeOnly horaInicio,
        TimeOnly horaFin,
        int? excluirReservaId,
        int? excluirEventoId,
        CancellationToken cancellationToken = default);
}
