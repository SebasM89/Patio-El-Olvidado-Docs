using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Promociones;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Application.Services;

/// <summary>
/// RN-13: la promoción se activa para el cliente en cada múltiplo de compras cobradas.
/// No escribe Pedido.Subtotal, Pedido.Total ni Clientes.Visitas. No se combina con RN-05.
/// </summary>
public class PromocionService : IPromocionService
{
    private readonly IPromocionRepository _promociones;
    private readonly IClienteRepository _clientes;
    private readonly IProductoRepository _productos;
    private readonly IUnitOfWork _unitOfWork;

    public PromocionService(
        IPromocionRepository promociones,
        IClienteRepository clientes,
        IProductoRepository productos,
        IUnitOfWork unitOfWork)
    {
        _promociones = promociones;
        _clientes = clientes;
        _productos = productos;
        _unitOfWork = unitOfWork;
    }

    public async Task<IReadOnlyList<PromocionDto>> ListAsync(
        PromocionFilterQuery filter,
        string rol,
        int? usuarioId = null,
        CancellationToken cancellationToken = default)
    {
        EnsureConsulta(rol);
        await DesactivarSinComidaActivaAsync(cancellationToken);

        if (IsCliente(rol))
        {
            var (clienteId, compras) = await ComprasDelUsuarioAsync(usuarioId, cancellationToken);
            var visibles = await _promociones.ListAsync(null, true, true, cancellationToken);
            var activas = visibles.Where(p => EsElegible(p, compras)).ToList();
            var porCliente = activas
                .Where(p => p.Alcance != PromocionAlcance.General)
                .ToList();
            if (clienteId.HasValue)
                await MaterializarAsync(clienteId.Value, porCliente, compras, cancellationToken);
            var reclamadas = usuarioId.HasValue
                ? (await _promociones.ListPromocionIdsReclamadasPorUsuarioAsync(
                    usuarioId.Value, cancellationToken)).ToHashSet()
                : [];
            return activas
                .Select(p => Map(
                    p,
                    compras,
                    p.Alcance == PromocionAlcance.General ? null : compras,
                    reclamadas.Contains(p.Id)))
                .ToList();
        }

        filter ??= new PromocionFilterQuery();
        // El repositorio acopla vigente=true con Activo. En el admin son filtros distintos:
        // vigente = las fechas cubren hoy (UTC, inclusive), sin exigir Activo.
        var items = await _promociones.ListAsync(filter.Q, filter.Activo, null, cancellationToken);
        if (filter.Vigente.HasValue)
            items = FiltrarCoberturaHoy(items, filter.Vigente.Value);

        return items.Select(p => Map(p)).ToList();
    }

    public async Task<PromocionDto?> GetByIdAsync(
        int id,
        string rol,
        int? usuarioId = null,
        CancellationToken cancellationToken = default)
    {
        EnsureConsulta(rol);
        await DesactivarSinComidaActivaAsync(cancellationToken);

        var promocion = await _promociones.GetByIdAsync(id, cancellationToken);
        if (promocion is null)
            return null;

        if (!IsCliente(rol))
            return Map(promocion);

        var (clienteId, compras) = await ComprasDelUsuarioAsync(usuarioId, cancellationToken);
        if (!EsElegible(promocion, compras))
            return null;

        if (clienteId.HasValue && promocion.Alcance != PromocionAlcance.General)
            await MaterializarAsync(clienteId.Value, [promocion], compras, cancellationToken);

        var yaReclamada = usuarioId.HasValue
            && await _promociones.ClienteYaReclamoPromocionAsync(
                usuarioId.Value, promocion.Id, cancellationToken);

        return Map(
            promocion,
            compras,
            promocion.Alcance == PromocionAlcance.General ? null : compras,
            yaReclamada);
    }

    public async Task<PromocionDto> CreateAsync(
        CreatePromocionRequest request,
        string rol,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin(rol);
        var nombre = RequireNombre(request.Nombre);
        var descripcion = RequireDescripcion(request.Descripcion);
        var tipo = RequireTipo(request.Tipo);
        var alcance = RequireAlcance(request.Alcance);
        var comprasCada = RequireComprasCada(request.ComprasCada);
        var productos = await RequireProductosDisponiblesAsync(request.ProductoIds, cancellationToken);
        EnsureVigencia(request.VigenteDesde, request.VigenteHasta);

        var promocion = new Promocion
        {
            Nombre = nombre,
            Descripcion = descripcion,
            Tipo = tipo,
            Alcance = alcance,
            ComprasCada = comprasCada,
            VigenteDesde = request.VigenteDesde,
            VigenteHasta = request.VigenteHasta,
            Activo = true,
            Productos = productos.Select(producto => new PromocionProducto
            {
                ProductoId = producto.Id,
                Producto = producto
            }).ToList()
        };

        await _promociones.AddAsync(promocion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(promocion);
    }

    public async Task<PromocionDto> UpdateAsync(
        int id,
        UpdatePromocionRequest request,
        string rol,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin(rol);

        var promocion = await _promociones.GetByIdAsync(id, cancellationToken)
            ?? throw new AppException("Promoción no encontrada.", StatusCodes.Status404NotFound);

        promocion.Nombre = RequireNombre(request.Nombre);
        promocion.Descripcion = RequireDescripcion(request.Descripcion);
        promocion.Tipo = RequireTipo(request.Tipo);
        promocion.Alcance = RequireAlcance(request.Alcance);
        promocion.ComprasCada = RequireComprasCada(request.ComprasCada);
        var productos = await RequireProductosDisponiblesAsync(request.ProductoIds, cancellationToken);
        ReplaceProductos(promocion, productos);
        EnsureVigencia(request.VigenteDesde, request.VigenteHasta);
        promocion.VigenteDesde = request.VigenteDesde;
        promocion.VigenteHasta = request.VigenteHasta;
        promocion.Activo = request.Activo;

        await _promociones.UpdateAsync(promocion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(promocion);
    }

    public async Task DeleteAsync(int id, string rol, CancellationToken cancellationToken = default)
    {
        EnsureAdmin(rol);

        var promocion = await _promociones.GetByIdAsync(id, cancellationToken)
            ?? throw new AppException("Promoción no encontrada.", StatusCodes.Status404NotFound);

        if (!promocion.Activo)
            return;

        promocion.Activo = false;
        await _promociones.UpdateAsync(promocion, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<(int? ClienteId, int Compras)> ComprasDelUsuarioAsync(
        int? usuarioId,
        CancellationToken cancellationToken)
    {
        if (usuarioId is null)
            return (null, 0);

        var cliente = await _clientes.GetByUsuarioIdAsync(usuarioId.Value, cancellationToken);
        if (cliente is null)
            return (null, 0);

        var compras = await _promociones.CountComprasCompletadasAsync(cliente.Id, cancellationToken);
        return (cliente.Id, compras);
    }

    private async Task MaterializarAsync(
        int clienteId,
        IReadOnlyList<Promocion> activas,
        int compras,
        CancellationToken cancellationToken)
    {
        if (activas.Count == 0 || compras < 1)
            return;

        var cambio = false;
        var ahora = DateTime.UtcNow;
        foreach (var promo in activas)
        {
            if (promo.Alcance == PromocionAlcance.General || promo.ComprasCada < 1)
                continue;

            var ciclos = compras / promo.ComprasCada;
            if (ciclos < 1)
                continue;

            var vinculo = await _promociones.GetVinculoAsync(clienteId, promo.Id, cancellationToken);
            if (vinculo is null)
            {
                await _promociones.AddVinculoAsync(new ClientePromocion
                {
                    ClienteId = clienteId,
                    PromocionId = promo.Id,
                    ComprasAlActivar = compras,
                    Ciclos = ciclos,
                    ActivadaUtc = ahora,
                    ActualizadaUtc = ahora
                }, cancellationToken);
                cambio = true;
            }
            else if (vinculo.ComprasAlActivar != compras || vinculo.Ciclos != ciclos)
            {
                vinculo.ComprasAlActivar = compras;
                vinculo.Ciclos = ciclos;
                vinculo.ActualizadaUtc = ahora;
                cambio = true;
            }
        }

        if (cambio)
            await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static bool EsElegible(Promocion promocion, int compras)
    {
        if (!VisiblePorCatalogo(promocion))
            return false;
        if (promocion.Alcance == PromocionAlcance.General)
            return true;
        if (!string.Equals(promocion.Alcance, PromocionAlcance.Cliente, StringComparison.Ordinal))
            return false;
        if (promocion.ComprasCada < 1)
            return false;
        if (compras < promocion.ComprasCada)
            return false;
        return compras % promocion.ComprasCada == 0;
    }

    private static IReadOnlyList<Promocion> FiltrarCoberturaHoy(IReadOnlyList<Promocion> items, bool vigente)
    {
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        return items.Where(x =>
        {
            var cubreHoy = x.VigenteDesde <= hoy && x.VigenteHasta >= hoy;
            return vigente ? cubreHoy : !cubreHoy;
        }).ToList();
    }

    /// <summary>
    /// RN-13: una promoción activa sin comida activa no puede seguir ofrecida.
    /// Cubre filas sin producto y las que solo conservan productos dados de baja.
    /// </summary>
    private async Task DesactivarSinComidaActivaAsync(CancellationToken cancellationToken)
    {
        var items = await _promociones.ListActivasSinComidaActivaAsync(cancellationToken);
        if (items.Count == 0)
            return;

        foreach (var promocion in items)
        {
            promocion.Activo = false;
            await _promociones.UpdateAsync(promocion, cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static bool VisiblePorCatalogo(Promocion promocion)
    {
        if (!promocion.Activo)
            return false;
        if (!TieneComidaActiva(promocion))
            return false;

        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        return promocion.VigenteDesde <= hoy && promocion.VigenteHasta >= hoy;
    }

    private static bool TieneComidaActiva(Promocion promocion)
        => promocion.Productos.Any(item => item.Producto?.Activo == true);

    private static void EnsureConsulta(string rol)
    {
        if (!IsAdmin(rol) && !IsCliente(rol))
            throw new AppException("No tenés permiso para consultar promociones.", StatusCodes.Status403Forbidden);
    }

    private static void EnsureAdmin(string rol)
    {
        if (!IsAdmin(rol))
            throw new AppException("Solo el administrador puede gestionar promociones.", StatusCodes.Status403Forbidden);
    }

    private static bool IsAdmin(string rol)
        => string.Equals(rol, RolesSistema.Admin, StringComparison.Ordinal);

    private static bool IsCliente(string rol)
        => string.Equals(rol, RolesSistema.Cliente, StringComparison.Ordinal);

    private static string RequireNombre(string? nombre)
    {
        var trimmed = nombre?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
            throw new AppException("El nombre es obligatorio.", StatusCodes.Status400BadRequest);
        if (trimmed.Length > 100)
            throw new AppException("El nombre admite hasta 100 caracteres.", StatusCodes.Status400BadRequest);
        return trimmed;
    }

    private static string RequireDescripcion(string? descripcion)
    {
        var trimmed = descripcion?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
            throw new AppException("La descripción es obligatoria.", StatusCodes.Status400BadRequest);
        if (trimmed.Length > 500)
            throw new AppException("La descripción admite hasta 500 caracteres.", StatusCodes.Status400BadRequest);
        return trimmed;
    }

    private static string RequireTipo(string? tipo)
    {
        var trimmed = tipo?.Trim() ?? string.Empty;
        if (!PromocionTipo.IsValid(trimmed))
            throw new AppException(
                "El tipo debe ser Comida, Bebida, Picada o Comida y bebida.",
                StatusCodes.Status400BadRequest);
        return trimmed;
    }

    private static string RequireAlcance(string? alcance)
    {
        var trimmed = alcance?.Trim() ?? string.Empty;
        if (!PromocionAlcance.IsValid(trimmed))
            throw new AppException(
                "El alcance debe ser Cliente o General.",
                StatusCodes.Status400BadRequest);
        return trimmed;
    }

    private static int RequireComprasCada(int comprasCada)
    {
        if (comprasCada < 1)
            throw new AppException(
                "Las compras para activar deben ser un entero mayor o igual a 1.",
                StatusCodes.Status400BadRequest);
        return comprasCada;
    }

    private async Task<IReadOnlyList<Producto>> RequireProductosDisponiblesAsync(
        IReadOnlyList<int>? productoIds,
        CancellationToken cancellationToken)
    {
        if (productoIds is null || productoIds.Count == 0 || productoIds.Any(id => id <= 0))
            throw new AppException(
                "Elegí al menos una comida activa del menú.",
                StatusCodes.Status400BadRequest);

        var distintos = productoIds.Distinct().ToList();
        if (distintos.Count != productoIds.Count)
            throw new AppException("No repitas la misma comida.", StatusCodes.Status400BadRequest);

        var encontrados = await _productos.GetByIdsAsync(distintos, cancellationToken);
        if (encontrados.Count != distintos.Count)
            throw new AppException(
                "Hay una comida que no está cargada en el menú.",
                StatusCodes.Status404NotFound);

        if (encontrados.Any(producto => !producto.Activo))
            throw new AppException(
                "Solo podés incluir comida activa del menú.",
                StatusCodes.Status400BadRequest);

        var porId = encontrados.ToDictionary(producto => producto.Id);
        return distintos.Select(id => porId[id]).ToList();
    }

    private static void ReplaceProductos(Promocion promocion, IReadOnlyList<Producto> productos)
    {
        var deseados = productos.Select(producto => producto.Id).ToHashSet();
        foreach (var actual in promocion.Productos.Where(item => !deseados.Contains(item.ProductoId)).ToList())
            promocion.Productos.Remove(actual);

        var actuales = promocion.Productos.Select(item => item.ProductoId).ToHashSet();
        foreach (var producto in productos)
        {
            if (actuales.Contains(producto.Id))
                continue;

            promocion.Productos.Add(new PromocionProducto
            {
                PromocionId = promocion.Id,
                ProductoId = producto.Id,
                Producto = producto
            });
        }
    }

    private static void EnsureVigencia(DateOnly desde, DateOnly hasta)
    {
        if (hasta < desde)
            throw new AppException(
                "La vigencia hasta no puede ser anterior a la vigencia desde.",
                StatusCodes.Status400BadRequest);
    }

    private static PromocionDto Map(
        Promocion promocion,
        int? comprasCompletadas = null,
        int? comprasAlActivar = null,
        bool yaReclamada = false) => new()
    {
        Id = promocion.Id,
        Nombre = promocion.Nombre,
        Descripcion = promocion.Descripcion,
        Tipo = promocion.Tipo,
        Alcance = promocion.Alcance,
        ComprasCada = promocion.ComprasCada,
        Productos = promocion.Productos
            .OrderBy(item => item.Producto?.Nombre)
            .Select(item => new PromocionProductoDto
            {
                ProductoId = item.ProductoId,
                Nombre = item.Producto?.Nombre ?? string.Empty,
                Precio = item.Producto?.Precio ?? 0m
            })
            .ToList(),
        VigenteDesde = promocion.VigenteDesde,
        VigenteHasta = promocion.VigenteHasta,
        Activo = promocion.Activo,
        ComprasCompletadas = comprasCompletadas,
        ComprasAlActivar = comprasAlActivar,
        YaReclamada = yaReclamada
    };

    private static class StatusCodes
    {
        public const int Status400BadRequest = 400;
        public const int Status403Forbidden = 403;
        public const int Status404NotFound = 404;
    }
}
