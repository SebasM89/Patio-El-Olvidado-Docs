using PatioElOlvidado.Domain.Constants;

namespace PatioElOlvidado.Application.Common;

/// <summary>
/// RN-06 — pico concurrente de personas en un ambiente.
/// El contacto de extremos no es solape. El pico se mide en cada instante de la franja,
/// no como suma ingenua de todos los que tocan el intervalo.
/// </summary>
public static class OcupacionAmbiente
{
    public readonly record struct Franja(TimeOnly Inicio, TimeOnly Fin, int Personas);

    public static int PicoConcurrente(
        IEnumerable<Franja> ocupaciones,
        TimeOnly horaInicio,
        TimeOnly horaFin)
    {
        var puntos = new List<(TimeOnly Hora, int Delta)>();
        foreach (var ocupacion in ocupaciones)
        {
            if (!ReservaRules.IntervalosSeSolapan(
                    ocupacion.Inicio,
                    ocupacion.Fin,
                    horaInicio,
                    horaFin))
                continue;

            var inicio = ocupacion.Inicio > horaInicio ? ocupacion.Inicio : horaInicio;
            var fin = ocupacion.Fin < horaFin ? ocupacion.Fin : horaFin;
            puntos.Add((inicio, ocupacion.Personas));
            puntos.Add((fin, -ocupacion.Personas));
        }

        puntos.Sort((a, b) =>
        {
            var cmp = a.Hora.CompareTo(b.Hora);
            if (cmp != 0)
                return cmp;
            return a.Delta.CompareTo(b.Delta);
        });

        var actual = 0;
        var pico = 0;
        foreach (var punto in puntos)
        {
            actual += punto.Delta;
            if (actual > pico)
                pico = actual;
        }

        return pico;
    }

    public static string MensajeSinCupo(string ambienteNombre, int personas, int capacidadDisponible)
        => $"No hay capacidad libre en {ambienteNombre} para {personas} personas en ese horario. Quedan {capacidadDisponible}.";
}
