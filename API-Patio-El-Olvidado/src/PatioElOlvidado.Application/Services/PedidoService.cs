using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Pedidos;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Constants;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Application.Services;

public class PedidoService : IPedidoService
{
    private readonly IPedidoRepository _pedidos;
    private readonly IProductoRepository _productos;
    private readonly IClienteRepository _clientes;
    private readonly IPromocionRepository _promociones;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    public PedidoService(
        IPedidoRepository pedidos,
        IProductoRepository productos,
        IClienteRepository clientes,
        IPromocionRepository promociones,
        IUnitOfWork unitOfWork,
        TimeProvider? clock = null)
    {
        _pedidos = pedidos;
        _productos = productos;
        _clientes = clientes;
        _promociones = promociones;
        _unitOfWork = unitOfWork;
        _clock = clock ?? TimeProvider.System;
    }

    public async Task<PedidoDto?> GetByIdAsync(
        int id,
        int usuarioId,
        string rol,
        CancellationToken cancellationToken = default)
    {
        await CancelarVencidosAsync(cancellationToken);
        await CompletarPedidosPromocionSinDetallesAsync(cancellationToken);

        var pedido = await _pedidos.GetByIdWithDetallesAsync(id, cancellationToken);
        if (pedido is null)
            return null;

        if (IsCliente(rol) && pedido.CreadoPorUsuarioId != usuarioId)
            return null;

        return Map(pedido);
    }

    public async Task<IReadOnlyList<PedidoDto>> ListAsync(
        PedidoFilterQuery filter,
        int usuarioId,
        string rol,
        CancellationToken cancellationToken = default)
    {
        await CancelarVencidosAsync(cancellationToken);
        await CompletarPedidosPromocionSinDetallesAsync(cancellationToken);

        var query = new PedidoFilterQuery
        {
            Estado = filter.Estado,
            Tipo = filter.Tipo,
            Desde = filter.Desde,
            Hasta = filter.Hasta,
            ClienteId = filter.ClienteId,
            ProductoId = filter.ProductoId,
            Orden = filter.Orden
        };

        query.Orden = NormalizeOrden(query.Orden);
        await EnsureProductoFiltroAsync(query.ProductoId, cancellationToken);

        if (IsCliente(rol))
        {
            // Rol Cliente: ignorar clienteId y acotar por CreadoPorUsuarioId.
            // productoId y orden sí aplican, acotados a sus pedidos.
            query.ClienteId = null;
            var propios = await _pedidos.SearchAsync(query, usuarioId, cancellationToken);
            return propios.Select(Map).ToList();
        }

        await EnsureClienteFiltroAsync(query.ClienteId, cancellationToken);
        var items = await _pedidos.SearchAsync(query, soloCreadoPorUsuarioId: null, cancellationToken);
        return items.Select(Map).ToList();
    }

    public async Task<IReadOnlyList<PromocionDisponibleDto>> ListPromocionesDisponiblesAsync(
        int? clienteId,
        string rol,
        CancellationToken cancellationToken = default)
    {
        if (IsCliente(rol))
            throw new AppException(
                "El cliente no asigna promociones al pedido.",
                StatusCodes.Status403Forbidden);

        await ResolveClienteActivoAsync(clienteId, cancellationToken);
        await DesactivarPromocionesSinComidaActivaAsync(cancellationToken);
        var compras = clienteId.HasValue
            ? await _promociones.CountComprasCompletadasAsync(clienteId.Value, cancellationToken)
            : 0;
        var vigentes = await _promociones.ListAsync(null, true, true, cancellationToken);
        return vigentes
            .Where(p => EsSeleccionable(p, compras))
            .Select(p => new PromocionDisponibleDto
            {
                Id = p.Id,
                Nombre = p.Nombre,
                Tipo = p.Tipo,
                Alcance = p.Alcance,
                ComprasCada = p.ComprasCada
            })
            .ToList();
    }

    public async Task<PedidoDto> CreateAsync(
        CreatePedidoRequest request,
        int creadoPorUsuarioId,
        string rol = RolesSistema.Admin,
        CancellationToken cancellationToken = default)
    {
        var tipo = request.Tipo.Trim();
        var clienteId = await ResolveClienteIdAltaAsync(
            request.ClienteId, creadoPorUsuarioId, rol, cancellationToken);
        var cliente = await ResolveClienteActivoAsync(clienteId, cancellationToken);
        var promocion = await ResolvePromocionSeleccionadaAsync(
            request.PromocionId, clienteId, rol, cancellationToken);
        var tieneLineas = (request.Detalles?.Count ?? 0) > 0;
        if (IsCliente(rol) && promocion is not null && tieneLineas)
            throw new AppException(
                "La promoción reclamada debe confirmarse en un pedido aparte, sin productos del menú.",
                StatusCodes.Status400BadRequest);
        if (IsCliente(rol) && promocion is not null
            && await _promociones.ClienteYaReclamoPromocionAsync(
                creadoPorUsuarioId, promocion.Id, cancellationToken))
            throw new AppException(
                "Ya reclamaste esta promoción.",
                StatusCodes.Status400BadRequest);
        if (!tieneLineas && promocion is null)
            throw new AppException(
                "El pedido debe tener al menos una línea o una promoción.",
                StatusCodes.Status400BadRequest);
        var personas = ResolvePersonas(tipo, request.Personas);
        var pedidoApartadoCliente = IsCliente(rol) && promocion is not null && !tieneLineas;
        var lineas = tieneLineas
            ? await BuildDetallesAsync(request.Detalles ?? [], cancellationToken)
            : pedidoApartadoCliente
                ? BuildDetallesFromPromocion(promocion!)
                : [];
        var (subtotal, total) = pedidoApartadoCliente
            ? PromocionPedidoRules.CalcularTotalesPedidoApartado(promocion!)
            : CalcularTotales(lineas, cliente?.Visitas);

        var pedido = new Pedido
        {
            Tipo = tipo,
            Estado = PedidoEstado.EnPreparacion,
            Subtotal = subtotal,
            Total = total,
            ClienteId = clienteId,
            PromocionId = promocion?.Id,
            MesaId = null,
            Personas = personas,
            VisitaContabilizada = false,
            CreadoPorUsuarioId = creadoPorUsuarioId,
            FechaCreacion = _clock.GetUtcNow().UtcDateTime,
            Detalles = lineas
        };

        await _pedidos.AddAsync(pedido, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var created = await _pedidos.GetByIdWithDetallesAsync(pedido.Id, cancellationToken)
            ?? throw new AppException("No se pudo cargar el pedido creado.", StatusCodes.Status500InternalServerError);
        return Map(created);
    }

    public async Task<PedidoDto> UpdateAsync(
        int id,
        UpdatePedidoRequest request,
        int usuarioId,
        string rol,
        CancellationToken cancellationToken = default)
    {
        await CancelarVencidosAsync(cancellationToken);
        await CompletarPedidosPromocionSinDetallesAsync(cancellationToken);

        var pedido = await _pedidos.GetByIdWithDetallesAsync(id, cancellationToken)
            ?? throw new AppException("Pedido no encontrado.", StatusCodes.Status404NotFound);

        EnsureOwnership(pedido, usuarioId, rol);

        if (IsCliente(rol))
            throw new AppException(
                "El cliente no puede editar pedidos. Cancelá el pedido y creá uno nuevo.",
                StatusCodes.Status403Forbidden);

        // RN-04: solo se pueden modificar pedidos en EnPreparacion. Cobrado es terminal (RN-17).
        if (pedido.Estado != PedidoEstado.EnPreparacion)
            throw new AppException(
                "Solo se pueden modificar pedidos en estado EnPreparacion.",
                StatusCodes.Status409Conflict);

        var tipo = request.Tipo.Trim();
        var cliente = await ResolveClienteActivoAsync(request.ClienteId, cancellationToken);
        var promocion = await ResolvePromocionSeleccionadaAsync(
            request.PromocionId, request.ClienteId, rol, cancellationToken);
        var personas = ResolvePersonas(tipo, request.Personas);
        var nuevasLineas = await BuildDetallesAsync(request.Detalles, cancellationToken);
        var (subtotal, total) = CalcularTotales(nuevasLineas, cliente?.Visitas);

        _pedidos.RemoveDetalles(pedido.Detalles.ToList());
        pedido.Detalles.Clear();

        pedido.Tipo = tipo;
        pedido.ClienteId = request.ClienteId;
        pedido.PromocionId = promocion?.Id;
        pedido.MesaId = null;
        pedido.Personas = personas;
        pedido.Subtotal = subtotal;
        pedido.Total = total;
        foreach (var linea in nuevasLineas)
            pedido.Detalles.Add(linea);

        await _pedidos.UpdateAsync(pedido, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var updated = await _pedidos.GetByIdWithDetallesAsync(pedido.Id, cancellationToken)
            ?? throw new AppException("No se pudo cargar el pedido actualizado.", StatusCodes.Status500InternalServerError);
        return Map(updated);
    }

    public async Task<PedidoDto> CambiarEstadoAsync(
        int id,
        CambiarEstadoPedidoRequest request,
        int usuarioId,
        string rol,
        CancellationToken cancellationToken = default)
    {
        await CancelarVencidosAsync(cancellationToken);
        await CompletarPedidosPromocionSinDetallesAsync(cancellationToken);

        var pedido = await _pedidos.GetByIdWithDetallesAsync(id, cancellationToken)
            ?? throw new AppException("Pedido no encontrado.", StatusCodes.Status404NotFound);

        EnsureOwnership(pedido, usuarioId, rol);

        var nuevoEstado = request.Estado.Trim();
        EnsureTransicionPermitida(pedido.Estado, nuevoEstado, rol);

        pedido.Estado = nuevoEstado;
        await _pedidos.UpdateAsync(pedido, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Map(pedido);
    }

    public async Task CancelarVencidosAsync(CancellationToken cancellationToken = default)
    {
        var ahoraUtc = _clock.GetUtcNow().UtcDateTime;
        var limiteUtc = ahoraUtc.AddHours(-PedidoRules.HorasHastaCancelacionAutomatica);
        var vencidos = await _pedidos.ListVencidosParaCancelarAsync(limiteUtc, cancellationToken);
        if (vencidos.Count == 0)
            return;

        foreach (var pedido in vencidos)
            pedido.Estado = PedidoEstado.Cancelado;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Pedidos de promoción aparte persistidos sin DetallePedidos: graba los productos
    /// incluidos (1 u., precio de lista) y, si sigue EnPreparacion, recalcula RN-13 (50 %).
    /// </summary>
    private async Task CompletarPedidosPromocionSinDetallesAsync(CancellationToken cancellationToken)
    {
        var pendientes = await _pedidos.ListPromocionSinDetallesAsync(cancellationToken);
        if (pendientes.Count == 0)
            return;

        var cambio = false;
        foreach (var pedido in pendientes)
        {
            var promocion = pedido.Promocion;
            if (promocion is null && pedido.PromocionId.HasValue)
            {
                promocion = await _promociones.GetByIdAsync(pedido.PromocionId.Value, cancellationToken);
                pedido.Promocion = promocion;
            }

            if (promocion is null)
                continue;

            var lineas = BuildDetallesFromPromocion(promocion);
            if (lineas.Count == 0)
                continue;

            foreach (var linea in lineas)
            {
                linea.Producto = promocion.Productos
                    .First(item => item.ProductoId == linea.ProductoId)
                    .Producto!;
                pedido.Detalles.Add(linea);
            }

            // Solo EnPreparacion: no reescribe totales de pedidos ya cobrados o cancelados.
            if (pedido.Estado == PedidoEstado.EnPreparacion)
            {
                var (subtotal, total) = PromocionPedidoRules.CalcularTotalesPedidoApartado(promocion);
                pedido.Subtotal = subtotal;
                pedido.Total = total;
            }

            cambio = true;
        }

        if (cambio)
            await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// orden omitido o vacío = recientes. Otro valor → 400.
    /// </summary>
    private static string NormalizeOrden(string? orden)
    {
        if (string.IsNullOrWhiteSpace(orden))
            return "recientes";

        var value = orden.Trim();
        if (value is "recientes" or "antiguos")
            return value;

        throw new AppException("orden debe ser recientes o antiguos.", StatusCodes.Status400BadRequest);
    }

    /// <summary>
    /// productoId omitido = sin recorte; &lt;= 0 o inexistente → 400.
    /// Inactivo existente se acepta (200).
    /// </summary>
    private async Task EnsureProductoFiltroAsync(int? productoId, CancellationToken cancellationToken)
    {
        if (!productoId.HasValue)
            return;

        if (productoId.Value <= 0)
            throw new AppException("productoId debe ser mayor a cero.", StatusCodes.Status400BadRequest);

        _ = await _productos.GetByIdAsync(productoId.Value, cancellationToken)
            ?? throw new AppException(
                $"Producto {productoId.Value} no encontrado.",
                StatusCodes.Status400BadRequest);
    }

    /// <summary>
    /// Staff: clienteId omitido = todos; &lt;= 0 o inexistente → 400.
    /// No exige cliente activo para consultar.
    /// </summary>
    private async Task EnsureClienteFiltroAsync(int? clienteId, CancellationToken cancellationToken)
    {
        if (!clienteId.HasValue)
            return;

        if (clienteId.Value <= 0)
            throw new AppException("clienteId debe ser mayor a cero.", StatusCodes.Status400BadRequest);

        _ = await _clientes.GetByIdAsync(clienteId.Value, cancellationToken)
            ?? throw new AppException(
                $"Cliente {clienteId.Value} no encontrado.",
                StatusCodes.Status400BadRequest);
    }

    /// <summary>
    /// Cliente: ignora clienteId del body y asigna la ficha Clientes vinculada al usuario si existe.
    /// Sin ficha, ClienteId null. Staff usa el clienteId del body.
    /// </summary>
    private async Task<int?> ResolveClienteIdAltaAsync(
        int? clienteIdBody,
        int creadoPorUsuarioId,
        string rol,
        CancellationToken cancellationToken)
    {
        if (!IsCliente(rol))
            return clienteIdBody;

        var ficha = await _clientes.GetByUsuarioIdAsync(creadoPorUsuarioId, cancellationToken);
        return ficha?.Id;
    }

    private async Task<Cliente?> ResolveClienteActivoAsync(
        int? clienteId,
        CancellationToken cancellationToken)
    {
        if (!clienteId.HasValue)
            return null;

        var cliente = await _clientes.GetByIdAsync(clienteId.Value, cancellationToken)
            ?? throw new AppException(
                $"Cliente {clienteId.Value} no encontrado.",
                StatusCodes.Status400BadRequest);

        if (!cliente.Activo)
            throw new AppException(
                $"El cliente '{cliente.Nombre}' no está activo.",
                StatusCodes.Status400BadRequest);

        return cliente;
    }

    /// <summary>
    /// Promoción vigente en el pedido: general, o de la ficha si sus pedidos Cobrado
    /// son múltiplo positivo de ComprasCada. Staff la elige en el alta/edición; el Cliente
    /// solo puede enviarla tras reclamarla en /promociones (pedido aparte: ver PromocionPedidoRules).
    /// </summary>
    private async Task<Promocion?> ResolvePromocionSeleccionadaAsync(
        int? promocionId,
        int? clienteId,
        string rol,
        CancellationToken cancellationToken)
    {
        if (!promocionId.HasValue)
            return null;

        await DesactivarPromocionesSinComidaActivaAsync(cancellationToken);

        var promocion = await _promociones.GetByIdAsync(promocionId.Value, cancellationToken)
            ?? throw new AppException(
                "Esa promoción no está disponible.",
                StatusCodes.Status400BadRequest);

        var compras = clienteId.HasValue
            ? await _promociones.CountComprasCompletadasAsync(clienteId.Value, cancellationToken)
            : 0;

        if (!EsSeleccionable(promocion, compras))
            throw new AppException(
                "Esa promoción no está disponible para este cliente.",
                StatusCodes.Status400BadRequest);

        return promocion;
    }

    private static bool EsSeleccionable(Promocion promocion, int compras)
    {
        if (!promocion.Activo)
            return false;
        if (!promocion.Productos.Any(item => item.Producto?.Activo == true))
            return false;

        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        if (promocion.VigenteDesde > hoy || promocion.VigenteHasta < hoy)
            return false;

        if (promocion.Alcance == PromocionAlcance.General)
            return true;

        if (promocion.Alcance != PromocionAlcance.Cliente || promocion.ComprasCada < 1)
            return false;

        return compras >= promocion.ComprasCada && compras % promocion.ComprasCada == 0;
    }

    /// <summary>
    /// RN-19: Local exige personas 1..100. ParaLlevar persiste Personas null aunque el body las traiga.
    /// mesaId del body se ignora. Pedidos no ocupan cupo ni cruzan RN-06.
    /// </summary>
    private static int? ResolvePersonas(string tipo, int? personas)
    {
        if (string.Equals(tipo, PedidoTipo.ParaLlevar, StringComparison.Ordinal))
            return null;

        if (!personas.HasValue)
            throw new AppException(
                "El pedido Local requiere la cantidad de personas.",
                StatusCodes.Status400BadRequest);

        if (personas.Value < 1 || personas.Value > 100)
            throw new AppException(
                "Personas debe estar entre 1 y 100.",
                StatusCodes.Status400BadRequest);

        return personas.Value;
    }

    private async Task<List<DetallePedido>> BuildDetallesAsync(
        IEnumerable<DetallePedidoLineRequest> lineRequests,
        CancellationToken cancellationToken)
    {
        var lineas = new List<DetallePedido>();
        foreach (var line in lineRequests)
        {
            var producto = await _productos.GetByIdAsync(line.ProductoId, cancellationToken)
                ?? throw new AppException(
                    $"Producto {line.ProductoId} no encontrado.",
                    StatusCodes.Status400BadRequest);

            if (!producto.Activo)
                throw new AppException(
                    $"El producto '{producto.Nombre}' no está activo.",
                    StatusCodes.Status400BadRequest);

            lineas.Add(new DetallePedido
            {
                ProductoId = producto.Id,
                Cantidad = line.Cantidad,
                PrecioUnitario = producto.Precio
            });
        }

        return lineas;
    }

    /// <summary>
    /// RN-13 pedido aparte: el cliente no envía líneas de menú; se persisten ítems incluidos (1 u., precio lista).
    /// </summary>
    private static List<DetallePedido> BuildDetallesFromPromocion(Promocion promocion)
        => promocion.Productos
            .Where(item => item.Producto?.Activo == true)
            .OrderBy(item => item.ProductoId)
            .Select(item => new DetallePedido
            {
                ProductoId = item.ProductoId,
                Cantidad = 1,
                PrecioUnitario = item.Producto!.Precio
            })
            .ToList();

    /// <summary>RN-05: si Visitas % 5 == 4 → Total = Subtotal × (1 − 10%).</summary>
    private static (decimal Subtotal, decimal Total) CalcularTotales(
        IEnumerable<DetallePedido> lineas,
        int? visitasCliente)
    {
        var subtotal = decimal.Round(
            lineas.Sum(l => l.Cantidad * l.PrecioUnitario),
            2,
            MidpointRounding.AwayFromZero);

        if (!visitasCliente.HasValue)
            return (subtotal, subtotal);

        var total = FidelizacionRules.CalcularTotal(subtotal, visitasCliente.Value);
        return (subtotal, total);
    }

    private static void EnsureOwnership(Pedido pedido, int usuarioId, string rol)
    {
        if (IsCliente(rol) && pedido.CreadoPorUsuarioId != usuarioId)
            throw new AppException("Pedido no encontrado.", StatusCodes.Status404NotFound);
    }

    private static void EnsureTransicionPermitida(string estadoActual, string nuevoEstado, string rol)
    {
        if (estadoActual == nuevoEstado)
            throw new AppException("El pedido ya está en ese estado.", StatusCodes.Status409Conflict);

        if (PedidoEstado.IsTerminal(estadoActual))
            throw new AppException(
                $"No se puede cambiar el estado de un pedido {estadoActual}.",
                StatusCodes.Status409Conflict);

        if (IsCliente(rol))
        {
            if (nuevoEstado != PedidoEstado.Cancelado || estadoActual != PedidoEstado.EnPreparacion)
                throw new AppException(
                    "El cliente solo puede cancelar pedidos propios en EnPreparacion.",
                    StatusCodes.Status403Forbidden);
            return;
        }

        // Staff: Admin / Empleado
        var permitida = (estadoActual, nuevoEstado) switch
        {
            (PedidoEstado.EnPreparacion, PedidoEstado.Listo) => true,
            (PedidoEstado.EnPreparacion, PedidoEstado.Cancelado) => true,
            (PedidoEstado.Listo, PedidoEstado.Entregado) => true,
            (PedidoEstado.Listo, PedidoEstado.Cancelado) => true,
            _ => false
        };

        if (!permitida)
            throw new AppException(
                $"Transición de estado no permitida: {estadoActual} → {nuevoEstado}.",
                StatusCodes.Status409Conflict);
    }

    private async Task DesactivarPromocionesSinComidaActivaAsync(CancellationToken cancellationToken)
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

    private static bool IsCliente(string rol)
        => string.Equals(rol, RolesSistema.Cliente, StringComparison.Ordinal);

    private static PedidoDto Map(Pedido pedido)
    {
        var descuentoMonto = FidelizacionRules.CalcularDescuentoMonto(pedido.Subtotal, pedido.Total);
        var montoCobrado = decimal.Round(
            pedido.Pagos
                .Where(p => p.Estado == PagoEstado.Completado)
                .Sum(p => p.Monto),
            2,
            MidpointRounding.AwayFromZero);
        var saldo = decimal.Round(
            Math.Max(0m, pedido.Total - montoCobrado),
            2,
            MidpointRounding.AwayFromZero);
        return new PedidoDto
        {
            Id = pedido.Id,
            Tipo = pedido.Tipo,
            Estado = pedido.Estado,
            Subtotal = pedido.Subtotal,
            Total = pedido.Total,
            MontoCobrado = montoCobrado,
            Saldo = saldo,
            DescuentoMonto = descuentoMonto,
            DescuentoAplicado = descuentoMonto > 0,
            FechaCreacion = pedido.FechaCreacion,
            ClienteId = pedido.ClienteId,
            CreadoPorUsuarioId = pedido.CreadoPorUsuarioId,
            MesaId = pedido.MesaId,
            MesaNumero = pedido.Mesa?.Numero,
            Personas = pedido.Personas,
            PromocionId = pedido.PromocionId,
            PromocionNombre = pedido.Promocion?.Nombre,
            PromocionAlcance = pedido.Promocion?.Alcance,
            Detalles = MapDetalles(pedido)
        };
    }

    private static List<DetallePedidoDto> MapDetalles(Pedido pedido)
    {
        if (pedido.Detalles.Count > 0)
        {
            return pedido.Detalles
                .OrderBy(d => d.Id)
                .Select(d => new DetallePedidoDto
                {
                    Id = d.Id,
                    ProductoId = d.ProductoId,
                    ProductoNombre = d.Producto?.Nombre,
                    Cantidad = d.Cantidad,
                    PrecioUnitario = d.PrecioUnitario,
                    Subtotal = d.Cantidad * d.PrecioUnitario
                })
                .ToList();
        }

        if (pedido.Promocion?.Productos is null)
            return [];

        return pedido.Promocion.Productos
            .Where(item => item.Producto?.Activo == true)
            .OrderBy(item => item.ProductoId)
            .Select(item => new DetallePedidoDto
            {
                Id = 0,
                ProductoId = item.ProductoId,
                ProductoNombre = item.Producto!.Nombre,
                Cantidad = 1,
                PrecioUnitario = item.Producto.Precio,
                Subtotal = item.Producto.Precio
            })
            .ToList();
    }

    private static class StatusCodes
    {
        public const int Status400BadRequest = 400;
        public const int Status403Forbidden = 403;
        public const int Status404NotFound = 404;
        public const int Status409Conflict = 409;
        public const int Status500InternalServerError = 500;
    }
}
