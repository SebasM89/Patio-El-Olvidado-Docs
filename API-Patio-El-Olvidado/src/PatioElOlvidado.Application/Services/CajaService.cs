using PatioElOlvidado.Application.DTOs.Caja;
using PatioElOlvidado.Application.DTOs.Pagos;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Application.Services;

public class CajaService : ICajaService
{
    private readonly ICajaRepository _cajas;
    private readonly IPedidoRepository _pedidos;
    private readonly ICajaPdfExporter _pdfExporter;
    private readonly ICajaCsvExporter _csvExporter;

    public CajaService(
        ICajaRepository cajas,
        IPedidoRepository pedidos,
        ICajaPdfExporter pdfExporter,
        ICajaCsvExporter csvExporter)
    {
        _cajas = cajas;
        _pedidos = pedidos;
        _pdfExporter = pdfExporter;
        _csvExporter = csvExporter;
    }

    public Task<CajaDiaDetalleDto> GetCajaHoyAsync(CancellationToken cancellationToken = default)
        => GetByFechaAsync(null, cancellationToken);

    public async Task<CajaDiaDetalleDto> GetByFechaAsync(
        DateOnly? fecha,
        CancellationToken cancellationToken = default)
    {
        var dia = fecha ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var totales = await LoadTotalesAsync(dia, cancellationToken);
        var cobrados = await _pedidos.ListCobradosByFechaCobroRangoAsync(dia, dia, cancellationToken);

        return new CajaDiaDetalleDto
        {
            Fecha = totales.Fecha,
            TotalEfectivo = totales.TotalEfectivo,
            TotalTarjeta = totales.TotalTarjeta,
            TotalTransferencia = totales.TotalTransferencia,
            Total = totales.Total,
            Productos = MapProductos(cobrados),
            Ventas = MapVentas(cobrados)
        };
    }

    public async Task<CajaExportResult> ExportPdfAsync(
        DateOnly? fecha,
        CancellationToken cancellationToken = default)
    {
        var dto = await LoadTotalesAsync(fecha ?? DateOnly.FromDateTime(DateTime.UtcNow), cancellationToken);
        return new CajaExportResult
        {
            Content = _pdfExporter.Export(dto),
            ContentType = "application/pdf",
            FileName = $"caja-{dto.Fecha:yyyy-MM-dd}.pdf"
        };
    }

    public async Task<CajaExportResult> ExportCsvAsync(
        DateOnly? fecha,
        CancellationToken cancellationToken = default)
    {
        var dto = await LoadTotalesAsync(fecha ?? DateOnly.FromDateTime(DateTime.UtcNow), cancellationToken);
        return new CajaExportResult
        {
            Content = _csvExporter.Export(dto),
            ContentType = "text/csv",
            FileName = $"caja-{dto.Fecha:yyyy-MM-dd}.csv"
        };
    }

    private async Task<CajaDiaDto> LoadTotalesAsync(DateOnly dia, CancellationToken cancellationToken)
    {
        var caja = await _cajas.GetByFechaAsync(dia, cancellationToken);
        return caja is null ? Empty(dia) : Map(caja);
    }

    private static IReadOnlyList<CajaProductoVendidoDto> MapProductos(IReadOnlyList<Pedido> cobrados)
        => cobrados
            .SelectMany(p => p.Detalles)
            .GroupBy(d => d.ProductoId)
            .Select(g =>
            {
                var nombre = g.Select(d => d.Producto?.Nombre).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n))
                    ?? string.Empty;
                return new CajaProductoVendidoDto
                {
                    ProductoId = g.Key,
                    Nombre = nombre,
                    CantidadVendida = g.Sum(d => d.Cantidad),
                    ImporteLineas = g.Sum(d => d.Cantidad * d.PrecioUnitario)
                };
            })
            .OrderByDescending(x => x.CantidadVendida)
            .ThenBy(x => x.Nombre, StringComparer.Ordinal)
            .ThenBy(x => x.ProductoId)
            .ToList();

    private static IReadOnlyList<CajaVentaCobradaDto> MapVentas(IReadOnlyList<Pedido> cobrados)
        => cobrados
            .Select(p =>
            {
                var completados = p.Pagos
                    .Where(pg => pg.Estado == PagoEstado.Completado)
                    .OrderBy(pg => pg.FechaPago)
                    .ThenBy(pg => pg.Id)
                    .ToList();
                var fechaCobro = completados.Count == 0
                    ? DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc)
                    : DateTime.SpecifyKind(completados.Max(pg => pg.FechaPago), DateTimeKind.Utc);

                return new CajaVentaCobradaDto
                {
                    PedidoId = p.Id,
                    Tipo = p.Tipo,
                    MesaNumero = p.Tipo == PedidoTipo.Local ? p.Mesa?.Numero : null,
                    Personas = p.Tipo == PedidoTipo.Local ? p.Personas : null,
                    Total = p.Total,
                    FechaCobro = fechaCobro,
                    Lineas = p.Detalles
                        .OrderBy(d => d.Id)
                        .Select(d => new CajaVentaLineaDto
                        {
                            Cantidad = d.Cantidad,
                            Producto = d.Producto?.Nombre ?? string.Empty,
                            PrecioUnitario = d.PrecioUnitario,
                            Importe = d.Cantidad * d.PrecioUnitario
                        })
                        .ToList(),
                    Pagos = completados
                        .Select(pg => new CajaVentaPagoDto
                        {
                            Metodo = pg.Metodo,
                            Monto = pg.Monto,
                            Fecha = DateTime.SpecifyKind(pg.FechaPago, DateTimeKind.Utc)
                        })
                        .ToList()
                };
            })
            .OrderBy(v => v.FechaCobro)
            .ThenBy(v => v.PedidoId)
            .ToList();

    private static CajaDiaDto Empty(DateOnly fecha) => new()
    {
        Fecha = fecha,
        TotalEfectivo = 0,
        TotalTarjeta = 0,
        TotalTransferencia = 0,
        Total = 0
    };

    private static CajaDiaDto Map(Caja caja) => new()
    {
        Fecha = caja.Fecha,
        TotalEfectivo = caja.TotalEfectivo,
        TotalTarjeta = caja.TotalTarjeta,
        TotalTransferencia = caja.TotalTransferencia,
        Total = caja.Total
    };
}
