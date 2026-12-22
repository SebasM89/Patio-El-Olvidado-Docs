using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Constants;
using PatioElOlvidado.Domain.Entities;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.Application.Services;

public class ReservaCobroVinculoService : IReservaCobroVinculoService
{
    private readonly IReservaRepository _reservas;
    private readonly TimeProvider _clock;

    public ReservaCobroVinculoService(IReservaRepository reservas, TimeProvider clock)
    {
        _reservas = reservas;
        _clock = clock;
    }

    public async Task VincularAlCobroPedidoAsync(Pedido pedido, CancellationToken cancellationToken = default)
    {
        if (!pedido.ClienteId.HasValue
            || !string.Equals(pedido.Estado, PedidoEstado.Cobrado, StringComparison.Ordinal))
            return;

        var ahoraLocal = ReservaRules.AhoraLocal(_clock.GetUtcNow());
        var candidatas = await _reservas.ListConfirmadasSinPedidoByClienteYFechaAsync(
            pedido.ClienteId.Value,
            DateOnly.FromDateTime(ahoraLocal),
            cancellationToken);

        if (candidatas.Count == 0)
            return;

        var hora = TimeOnly.FromDateTime(ahoraLocal);
        var enFranja = candidatas
            .Where(r => r.HoraInicio <= hora && hora < r.HoraFin)
            .OrderBy(r => r.HoraInicio)
            .ThenBy(r => r.Id)
            .ToList();

        var elegida = enFranja.Count > 0
            ? enFranja[0]
            : candidatas
                .OrderBy(r => DistanciaMinutos(r.HoraInicio, hora))
                .ThenBy(r => r.HoraInicio)
                .ThenBy(r => r.Id)
                .First();

        elegida.PedidoId = pedido.Id;
        await _reservas.UpdateAsync(elegida, cancellationToken);
    }

    private static int DistanciaMinutos(TimeOnly a, TimeOnly b)
    {
        var minA = a.Hour * 60 + a.Minute;
        var minB = b.Hour * 60 + b.Minute;
        return Math.Abs(minA - minB);
    }
}