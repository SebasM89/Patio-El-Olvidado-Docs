using PatioElOlvidado.Application.DTOs.Ambientes;
using PatioElOlvidado.Application.DTOs.Eventos;

namespace PatioElOlvidado.Application.Interfaces;

public interface IEventoService
{
    Task<EventoDto?> GetByIdAsync(
        int id,
        string rol,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EventoDto>> ListAsync(
        EventoFilterQuery filter,
        string rol,
        CancellationToken cancellationToken = default);

    Task<DisponibilidadAmbienteDto> ConsultarDisponibilidadAsync(
        int ambienteId,
        int personas,
        DateOnly fecha,
        TimeOnly horaInicio,
        TimeOnly horaFin,
        int? excluirEventoId,
        string rol,
        CancellationToken cancellationToken = default);

    Task<EventoDto> CreateAsync(
        CreateEventoRequest request,
        int creadoPorUsuarioId,
        string rol,
        CancellationToken cancellationToken = default);

    Task<EventoDto> UpdateAsync(
        int id,
        UpdateEventoRequest request,
        string rol,
        CancellationToken cancellationToken = default);

    Task<EventoDto> CambiarEstadoAsync(
        int id,
        CambiarEstadoEventoRequest request,
        string rol,
        CancellationToken cancellationToken = default);
}
