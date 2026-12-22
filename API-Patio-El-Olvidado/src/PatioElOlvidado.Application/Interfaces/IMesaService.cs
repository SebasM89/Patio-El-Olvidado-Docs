using PatioElOlvidado.Application.DTOs.Mesas;

namespace PatioElOlvidado.Application.Interfaces;

public interface IMesaService
{
    Task<IReadOnlyList<MesaDto>> ListAsync(int? ambienteId = null, CancellationToken cancellationToken = default);
    Task<MesaDto> CreateAsync(CreateMesaRequest request, CancellationToken cancellationToken = default);
    Task<MesaDto> UpdateAsync(int id, UpdateMesaRequest request, CancellationToken cancellationToken = default);
}
