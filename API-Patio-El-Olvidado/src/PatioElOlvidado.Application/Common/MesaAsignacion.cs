using PatioElOlvidado.Domain.Entities;

namespace PatioElOlvidado.Application.Common;

/// <summary>Elige mesas libres cuya capacidad cubre a las personas, con el menor sobrante.</summary>
public static class MesaAsignacion
{
    public static IReadOnlyList<Mesa>? Elegir(IReadOnlyList<Mesa> libres, int personas)
    {
        if (personas <= 0 || libres.Count == 0)
            return null;

        var candidatas = libres
            .OrderBy(m => m.Numero)
            .ThenBy(m => m.Id)
            .ToList();

        if (candidatas.Sum(m => m.Capacidad) < personas)
            return null;

        if (candidatas.Count > 16)
            return ElegirGreedy(candidatas, personas);

        IReadOnlyList<Mesa>? mejor = null;
        var mejorSobra = int.MaxValue;
        var mejorCantidad = int.MaxValue;
        var total = 1 << candidatas.Count;

        for (var mask = 1; mask < total; mask++)
        {
            var grupo = new List<Mesa>();
            var suma = 0;
            for (var i = 0; i < candidatas.Count; i++)
            {
                if ((mask & (1 << i)) == 0)
                    continue;
                grupo.Add(candidatas[i]);
                suma += candidatas[i].Capacidad;
            }

            if (suma < personas)
                continue;

            var sobra = suma - personas;
            if (sobra < mejorSobra || (sobra == mejorSobra && grupo.Count < mejorCantidad))
            {
                mejor = grupo;
                mejorSobra = sobra;
                mejorCantidad = grupo.Count;
            }
        }

        return mejor;
    }

    private static IReadOnlyList<Mesa>? ElegirGreedy(IReadOnlyList<Mesa> candidatas, int personas)
    {
        var orden = candidatas
            .OrderByDescending(m => m.Capacidad)
            .ThenBy(m => m.Numero)
            .ToList();
        var grupo = new List<Mesa>();
        var suma = 0;
        foreach (var mesa in orden)
        {
            grupo.Add(mesa);
            suma += mesa.Capacidad;
            if (suma >= personas)
                return grupo.OrderBy(m => m.Numero).ThenBy(m => m.Id).ToList();
        }

        return null;
    }
}
