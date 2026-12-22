using PatioElOlvidado.Application.Common;
using PatioElOlvidado.Application.DTOs.Pagos;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Application.Services;

public class PagoService : IPagoService
{
    public const decimal MontoTolerance = 0.01m;

    private readonly IPagoRepository _pagos;
    private readonly ICajaRepository _cajas;
    private readonly IPedidoRepository _pedidos;
    private readonly IPedidoService _pedidoService;
    private readonly IClienteRepository _clientes;
    private readonly IReservaCobroVinculoService _reservaCobroVinculo;
    private readonly IUnitOfWork _unitOfWork;

    public PagoService(
        IPagoRepository pagos,
        ICajaRepository cajas,
        IPedidoRepository pedidos,
        IPedidoService pedidoService,
        IClienteRepository clientes,
        IReservaCobroVinculoService reservaCobroVinculo,
        IUnitOfWork unitOfWork)
    {
        _pagos = pagos;
        _cajas = cajas;
        _pedidos = pedidos;
        _pedidoService = pedidoService;
        _clientes = clientes;
        _reservaCobroVinculo = reservaCobroVinculo;
        _unitOfWork = unitOfWork;
    }

    public async Task<PagoDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var pago = await _pagos.GetByIdAsync(id, cancellationToken);
        return pago is null ? null : Map(pago);
    }

    public async Task<IReadOnlyList<PagoDto>> ListByPedidoIdAsync(
        int pedidoId,
        CancellationToken cancellationToken = default)
    {
        var items = await _pagos.ListByPedidoIdAsync(pedidoId, cancellationToken);
        return items.Select(Map).ToList();
    }

    public async Task<PagoDto> CreateAsync(
        CreatePagoRequest request,
        int usuarioId = 1,
        string rol = RolesSistema.Admin,
        CancellationToken cancellationToken = default)
    {
        await _pedidoService.CancelarVencidosAsync(cancellationToken);

        var pedido = await _pedidos.GetByIdWithDetallesAsync(request.PedidoId, cancellationToken)
            ?? throw new AppException("Pedido no encontrado.", StatusCodes.Status404NotFound);

        var esCliente = IsCliente(rol);
        if (esCliente && pedido.CreadoPorUsuarioId != usuarioId)
            throw new AppException("Pedido no encontrado.", StatusCodes.Status404NotFound);

        EnsurePedidoElegible(pedido, esCliente);

        var metodo = request.Metodo.Trim();
        var monto = decimal.Round(request.Monto, 2, MidpointRounding.AwayFromZero);
        if (monto <= 0)
            throw new AppException("El monto debe ser mayor a cero.", StatusCodes.Status400BadRequest);

        var sumCompletados = await _pagos.SumCompletadosByPedidoIdAsync(pedido.Id, cancellationToken);
        var saldo = decimal.Round(pedido.Total - sumCompletados, 2, MidpointRounding.AwayFromZero);

        if (esCliente && monto + MontoTolerance < saldo)
            throw new AppException(
                "El cliente debe pagar el saldo completo.",
                StatusCodes.Status400BadRequest);

        if (sumCompletados + monto - pedido.Total > MontoTolerance)
            throw new AppException(
                $"La suma de pagos completados no puede superar el total del pedido ({pedido.Total:0.00}).",
                StatusCodes.Status409Conflict);

        var fechaPago = DateTime.UtcNow;
        var fechaCaja = DateOnly.FromDateTime(fechaPago);
        var caja = await UpsertCajaIncrementAsync(fechaCaja, metodo, monto, cancellationToken);

        var pago = new Pago
        {
            PedidoId = pedido.Id,
            Metodo = metodo,
            Estado = PagoEstado.Completado,
            Monto = monto,
            FechaPago = fechaPago,
            Caja = caja
        };

        await _pagos.AddAsync(pago, cancellationToken);

        // RN-05: visita ++ una sola vez al pasar a totalmente cobrado
        var nuevaSuma = sumCompletados + monto;
        await ContabilizarVisitaSiCorrespondeAsync(pedido, sumCompletados, nuevaSuma, cancellationToken);

        // RN-17: cobro completo persiste Cobrado en la misma UoW
        await MarcarCobradoSiCorrespondeAsync(pedido, nuevaSuma, cancellationToken);
        if (string.Equals(pedido.Estado, PedidoEstado.Cobrado, StringComparison.Ordinal))
            await _reservaCobroVinculo.VincularAlCobroPedidoAsync(pedido, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Map(pago);
    }

    public async Task<PagoDto> AnularAsync(int id, CancellationToken cancellationToken = default)
    {
        var pago = await _pagos.GetByIdAsync(id, cancellationToken)
            ?? throw new AppException("Pago no encontrado.", StatusCodes.Status404NotFound);

        if (pago.Estado == PagoEstado.Anulado)
            throw new AppException("El pago ya está anulado.", StatusCodes.Status409Conflict);

        if (pago.Estado != PagoEstado.Completado)
            throw new AppException("Solo se pueden anular pagos Completados.", StatusCodes.Status409Conflict);

        var caja = await _cajas.GetByIdAsync(pago.CajaId, cancellationToken)
            ?? throw new AppException(
                "No se encontró la caja del pago para revertir.",
                StatusCodes.Status409Conflict);

        RevertirMontoCaja(caja, pago.Metodo, pago.Monto);
        await _cajas.UpdateAsync(caja, cancellationToken);

        pago.Estado = PagoEstado.Anulado;
        await _pagos.UpdateAsync(pago, cancellationToken);

        // RN-17: recargar pedido, recalcular saldo y restaurar si deja de estar saldado
        await RestaurarEstadoSiAnulacionReabreSaldoAsync(pago, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Map(pago);
    }

    /// <summary>
    /// Incrementa Cliente.Visitas al completar el cobro; idempotente vía Pedido.VisitaContabilizada.
    /// Anulación no decrementa visitas (MVP).
    /// </summary>
    private async Task ContabilizarVisitaSiCorrespondeAsync(
        Pedido pedido,
        decimal sumAntes,
        decimal sumDespues,
        CancellationToken cancellationToken)
    {
        if (!pedido.ClienteId.HasValue || pedido.VisitaContabilizada)
            return;

        var estabaCompleto = sumAntes + MontoTolerance >= pedido.Total;
        var quedaCompleto = sumDespues + MontoTolerance >= pedido.Total;
        if (estabaCompleto || !quedaCompleto)
            return;

        var cliente = await _clientes.GetByIdAsync(pedido.ClienteId.Value, cancellationToken);
        if (cliente is null)
            return;

        cliente.Visitas += 1;
        await _clientes.UpdateAsync(cliente, cancellationToken);

        pedido.VisitaContabilizada = true;
        await _pedidos.UpdateAsync(pedido, cancellationToken);
    }

    /// <summary>
    /// RN-17: si la suma Completado + 0.01 cubre el Total, snapshot EnPreparacion|Listo|Entregado y Estado = Cobrado.
    /// Cobro parcial no cambia el estado.
    /// </summary>
    private async Task MarcarCobradoSiCorrespondeAsync(
        Pedido pedido,
        decimal sumDespues,
        CancellationToken cancellationToken)
    {
        if (sumDespues + MontoTolerance < pedido.Total)
            return;

        if (pedido.Estado is not (PedidoEstado.EnPreparacion or PedidoEstado.Listo or PedidoEstado.Entregado))
            return;

        pedido.EstadoAntesDeCobrado = pedido.Estado;
        pedido.Estado = PedidoEstado.Cobrado;
        await _pedidos.UpdateAsync(pedido, cancellationToken);
    }

    /// <summary>
    /// RN-17: si el pedido está Cobrado y el saldo vuelve a &gt; 0.01, restaura EstadoAntesDeCobrado
    /// y pone esa columna en NULL. Si el saldo sigue &lt;= 0.01, permanece Cobrado.
    /// Si nunca llegó a Cobrado, el estado no cambia. Anulación no resta visitas.
    /// </summary>
    private async Task RestaurarEstadoSiAnulacionReabreSaldoAsync(
        Pago pagoAnulado,
        CancellationToken cancellationToken)
    {
        var pedido = await _pedidos.GetByIdWithDetallesAsync(pagoAnulado.PedidoId, cancellationToken);
        if (pedido is null)
            return;

        if (pedido.Estado != PedidoEstado.Cobrado)
            return;

        // Recalcular desde la colección: el pago ya está Anulado en memoria y aún no se persistió.
        var sumTrasAnular = pedido.Pagos
            .Where(p => p.Id != pagoAnulado.Id && p.Estado == PagoEstado.Completado)
            .Sum(p => p.Monto);
        var saldo = pedido.Total - sumTrasAnular;
        if (saldo <= MontoTolerance)
            return;

        var restaurar = pedido.EstadoAntesDeCobrado;
        if (restaurar is not (PedidoEstado.EnPreparacion or PedidoEstado.Listo or PedidoEstado.Entregado))
            restaurar = PedidoEstado.Listo;

        pedido.Estado = restaurar;
        pedido.EstadoAntesDeCobrado = null;
        await _pedidos.UpdateAsync(pedido, cancellationToken);
    }

    private async Task<Caja> UpsertCajaIncrementAsync(
        DateOnly fecha,
        string metodo,
        decimal monto,
        CancellationToken cancellationToken)
    {
        var caja = await _cajas.GetByFechaAsync(fecha, cancellationToken);
        if (caja is null)
        {
            caja = new Caja
            {
                Fecha = fecha,
                TotalEfectivo = 0,
                TotalTarjeta = 0,
                TotalTransferencia = 0
            };
            IncrementarMontoCaja(caja, metodo, monto);
            await _cajas.AddAsync(caja, cancellationToken);
            return caja;
        }

        IncrementarMontoCaja(caja, metodo, monto);
        await _cajas.UpdateAsync(caja, cancellationToken);
        return caja;
    }

    private static void EnsurePedidoElegible(Pedido pedido, bool esCliente)
    {
        if (pedido.Estado == PedidoEstado.Cobrado)
            throw new AppException(
                "No se puede cobrar un pedido Cobrado.",
                StatusCodes.Status409Conflict);

        if (esCliente)
        {
            if (pedido.Estado is PedidoEstado.EnPreparacion or PedidoEstado.Listo or PedidoEstado.Entregado)
                return;

            throw new AppException(
                $"Solo se puede cobrar un pedido en estado EnPreparacion, Listo o Entregado (actual: {pedido.Estado}).",
                StatusCodes.Status409Conflict);
        }

        if (pedido.Estado is PedidoEstado.Listo or PedidoEstado.Entregado)
            return;

        throw new AppException(
            $"Solo se puede cobrar un pedido en estado Listo o Entregado (actual: {pedido.Estado}).",
            StatusCodes.Status409Conflict);
    }

    private static bool IsCliente(string rol)
        => string.Equals(rol, RolesSistema.Cliente, StringComparison.Ordinal);

    private static void IncrementarMontoCaja(Caja caja, string metodo, decimal monto)
    {
        switch (metodo)
        {
            case PagoMetodo.Efectivo:
                caja.TotalEfectivo += monto;
                break;
            case PagoMetodo.Tarjeta:
                caja.TotalTarjeta += monto;
                break;
            case PagoMetodo.Transferencia:
                caja.TotalTransferencia += monto;
                break;
            default:
                throw new AppException("Método de pago inválido.", StatusCodes.Status400BadRequest);
        }
    }

    private static void RevertirMontoCaja(Caja caja, string metodo, decimal monto)
    {
        switch (metodo)
        {
            case PagoMetodo.Efectivo:
                caja.TotalEfectivo = Math.Max(0, caja.TotalEfectivo - monto);
                break;
            case PagoMetodo.Tarjeta:
                caja.TotalTarjeta = Math.Max(0, caja.TotalTarjeta - monto);
                break;
            case PagoMetodo.Transferencia:
                caja.TotalTransferencia = Math.Max(0, caja.TotalTransferencia - monto);
                break;
            default:
                throw new AppException("Método de pago inválido.", StatusCodes.Status400BadRequest);
        }
    }

    private static PagoDto Map(Pago pago) => new()
    {
        Id = pago.Id,
        PedidoId = pago.PedidoId,
        Metodo = pago.Metodo,
        Estado = pago.Estado,
        Monto = pago.Monto,
        FechaPago = pago.FechaPago,
        CajaId = pago.CajaId
    };

    private static class StatusCodes
    {
        public const int Status400BadRequest = 400;
        public const int Status404NotFound = 404;
        public const int Status409Conflict = 409;
    }
}
