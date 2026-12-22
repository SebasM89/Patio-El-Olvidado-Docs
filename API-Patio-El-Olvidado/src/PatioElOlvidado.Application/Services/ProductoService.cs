using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Productos;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Entities;

namespace PatioElOlvidado.Application.Services;

public class ProductoService : IProductoService
{
    private readonly IProductoRepository _productos;
    private readonly IPromocionRepository _promociones;
    private readonly IUnitOfWork _unitOfWork;

    public ProductoService(
        IProductoRepository productos,
        IPromocionRepository promociones,
        IUnitOfWork unitOfWork)
    {
        _productos = productos;
        _promociones = promociones;
        _unitOfWork = unitOfWork;
    }

    public async Task<ProductoDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var producto = await _productos.GetByIdAsync(id, cancellationToken);
        return producto is null ? null : Map(producto);
    }

    public async Task<IReadOnlyList<ProductoDto>> ListAsync(
        ProductoFilterQuery filter,
        CancellationToken cancellationToken = default)
    {
        var items = await _productos.SearchAsync(filter, cancellationToken);
        return items.Select(p => Map(p)).ToList();
    }

    public async Task<ProductoDto> CreateAsync(
        CreateProductoRequest request,
        CancellationToken cancellationToken = default)
    {
        var producto = new Producto
        {
            Nombre = request.Nombre.Trim(),
            Descripcion = NormalizeOptional(request.Descripcion),
            Precio = request.Precio,
            Categoria = request.Categoria.Trim(),
            Imagen = NormalizeOptional(request.Imagen),
            Etiquetas = NormalizeEtiquetas(request.Etiquetas),
            Activo = request.Activo
        };

        await _productos.AddAsync(producto, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(producto);
    }

    public async Task<ProductoDto> UpdateAsync(
        int id,
        UpdateProductoRequest request,
        CancellationToken cancellationToken = default)
    {
        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var producto = await _productos.GetByIdAsync(id, ct)
                ?? throw new AppException("Producto no encontrado.", StatusCodes.Status404NotFound);

            var estabaActivo = producto.Activo;

            producto.Nombre = request.Nombre.Trim();
            producto.Descripcion = NormalizeOptional(request.Descripcion);
            producto.Precio = request.Precio;
            producto.Categoria = request.Categoria.Trim();
            producto.Imagen = NormalizeOptional(request.Imagen);
            producto.Etiquetas = NormalizeEtiquetas(request.Etiquetas);
            producto.Activo = request.Activo;

            var desactivadas = 0;
            var reactivadas = 0;
            if (!producto.Activo)
                desactivadas = await DesactivarPromocionesDelProductoAsync(producto.Id, ct);
            else if (!estabaActivo)
                reactivadas = await ReactivarPromocionesDelProductoAsync(producto.Id, ct);

            await _productos.UpdateAsync(producto, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            return Map(producto, desactivadas, reactivadas);
        }, cancellationToken);
    }

    public async Task<ProductoDto> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var producto = await _productos.GetByIdAsync(id, ct)
                ?? throw new AppException("Producto no encontrado.", StatusCodes.Status404NotFound);

            producto.Activo = false;
            var desactivadas = await DesactivarPromocionesDelProductoAsync(producto.Id, ct);

            await _productos.UpdateAsync(producto, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            return Map(producto, desactivadas);
        }, cancellationToken);
    }

    /// <summary>
    /// RN-13: al desactivar un producto, las promociones activas que lo incluyen pasan a inactivas.
    /// Al reactivar el producto, las promociones inactivas vinculadas vuelven a activas si cumplen vigencia y comida activa.
    /// </summary>
    private async Task<int> DesactivarPromocionesDelProductoAsync(
        int productoId,
        CancellationToken cancellationToken)
    {
        var promociones = await _promociones.ListActivasQueIncluyenProductoAsync(
            productoId,
            cancellationToken);

        foreach (var promocion in promociones)
        {
            promocion.Activo = false;
            await _promociones.UpdateAsync(promocion, cancellationToken);
        }

        var sinComidaActiva = await _promociones.ListActivasSinComidaActivaAsync(cancellationToken);
        foreach (var promocion in sinComidaActiva)
        {
            if (!promocion.Activo)
                continue;
            promocion.Activo = false;
            await _promociones.UpdateAsync(promocion, cancellationToken);
        }

        return promociones.Count;
    }

    private async Task<int> ReactivarPromocionesDelProductoAsync(
        int productoId,
        CancellationToken cancellationToken)
    {
        var promociones = await _promociones.ListInactivasQueIncluyenProductoAsync(
            productoId,
            cancellationToken);
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        var reactivadas = 0;

        foreach (var promocion in promociones)
        {
            if (!EsVigenteHoy(promocion, hoy))
                continue;
            if (!TieneComidaActivaTrasReactivarProducto(promocion, productoId))
                continue;

            promocion.Activo = true;
            await _promociones.UpdateAsync(promocion, cancellationToken);
            reactivadas++;
        }

        return reactivadas;
    }

    private static bool EsVigenteHoy(Promocion promocion, DateOnly hoy)
        => promocion.VigenteDesde <= hoy && promocion.VigenteHasta >= hoy;

    private static bool TieneComidaActivaTrasReactivarProducto(Promocion promocion, int productoIdRecienActivo)
        => promocion.Productos.Any(item =>
            item.ProductoId == productoIdRecienActivo
                || item.Producto?.Activo == true);

    private static ProductoDto Map(
        Producto producto,
        int promocionesDesactivadas = 0,
        int promocionesReactivadas = 0) => new()
    {
        Id = producto.Id,
        Nombre = producto.Nombre,
        Descripcion = producto.Descripcion,
        Precio = producto.Precio,
        Categoria = producto.Categoria,
        Imagen = producto.Imagen,
        Etiquetas = producto.Etiquetas,
        Activo = producto.Activo,
        PromocionesDesactivadas = promocionesDesactivadas,
        PromocionesReactivadas = promocionesReactivadas
    };

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? NormalizeEtiquetas(string? etiquetas)
    {
        if (string.IsNullOrWhiteSpace(etiquetas))
            return null;

        var parts = etiquetas
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(p => p.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase);

        var joined = string.Join(',', parts);
        return string.IsNullOrEmpty(joined) ? null : joined;
    }

    /// <summary>Evita dependencia de ASP.NET en Application; códigos HTTP estándar.</summary>
    private static class StatusCodes
    {
        public const int Status404NotFound = 404;
    }
}
