using PatioElOlvidado.Application.DTOs.Caja;

namespace PatioElOlvidado.Application.Interfaces;

public interface ICajaService
{
    /// <summary>
    /// Resumen del día más productos vendidos y ventas cobradas.
    /// <paramref name="fecha"/> null = hoy UTC. Sin fila → totales 0; listas desde cobrados.
    /// </summary>
    Task<CajaDiaDetalleDto> GetByFechaAsync(DateOnly? fecha, CancellationToken cancellationToken = default);

    Task<CajaDiaDetalleDto> GetCajaHoyAsync(CancellationToken cancellationToken = default);

    Task<CajaExportResult> ExportPdfAsync(DateOnly? fecha, CancellationToken cancellationToken = default);

    Task<CajaExportResult> ExportCsvAsync(DateOnly? fecha, CancellationToken cancellationToken = default);
}
