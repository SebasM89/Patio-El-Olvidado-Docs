namespace PatioElOlvidado.Domain.Constants;

/// <summary>RN-06 — solape de reservas confirmadas y zona horaria del restaurante.</summary>
public static class ReservaRules
{
    public const string ZonaIana = "America/Argentina/Buenos_Aires";
    public const string ZonaWindows = "Argentina Standard Time";

    private static readonly Lazy<TimeZoneInfo> Zona = new(ResolverZona);

    public static TimeZoneInfo ZonaRestaurante => Zona.Value;

    /// <summary>
    /// Intervalos cruzados: inicioA &lt; finB y inicioB &lt; finA.
    /// El contacto exacto en un extremo no se considera solape.
    /// </summary>
    public static bool IntervalosSeSolapan(TimeOnly inicioA, TimeOnly finA, TimeOnly inicioB, TimeOnly finB)
        => inicioA < finB && inicioB < finA;

    public static DateTime AhoraLocal(DateTimeOffset utcNow)
    {
        var utc = utcNow.UtcDateTime;
        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), ZonaRestaurante);
    }

    /// <summary>Confirmada vence cuando ahoraLocal &gt;= Fecha + HoraFin.</summary>
    public static bool YaCumplioHoraFin(DateOnly fecha, TimeOnly horaFin, DateTime ahoraLocal)
        => ahoraLocal >= fecha.ToDateTime(horaFin);

    private static TimeZoneInfo ResolverZona()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(ZonaIana);
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById(ZonaWindows);
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById(ZonaWindows);
        }
    }
}
