using PatioElOlvidado.Application.Common;

namespace PatioElOlvidado.Application.Tests;

public class OcupacionAmbienteTests
{
    private static TimeOnly T(int h, int m = 0) => new(h, m);

    [Fact]
    public void PicoConcurrente_SinOcupacion_DevuelveCero()
    {
        var pico = OcupacionAmbiente.PicoConcurrente(
            Array.Empty<OcupacionAmbiente.Franja>(),
            T(12),
            T(13));
        Assert.Equal(0, pico);
    }

    [Fact]
    public void PicoConcurrente_ContactoEnExtremos_NoSumaAmbas()
    {
        var franjas = new[]
        {
            new OcupacionAmbiente.Franja(T(12), T(12, 30), 80),
            new OcupacionAmbiente.Franja(T(12, 30), T(13), 80),
        };

        var pico = OcupacionAmbiente.PicoConcurrente(franjas, T(12), T(13));
        Assert.Equal(80, pico);
    }

    [Fact]
    public void PicoConcurrente_SolapesParciales_PicoEnInterseccion()
    {
        var franjas = new[]
        {
            new OcupacionAmbiente.Franja(T(12), T(12, 45), 50),
            new OcupacionAmbiente.Franja(T(12, 15), T(13), 50),
        };

        var pico = OcupacionAmbiente.PicoConcurrente(franjas, T(12), T(13));
        Assert.Equal(100, pico);
    }

    [Fact]
    public void PicoConcurrente_FranjaConsultaRecortaAlSolape()
    {
        var franjas = new[]
        {
            new OcupacionAmbiente.Franja(T(12), T(13), 70),
        };

        var pico = OcupacionAmbiente.PicoConcurrente(franjas, T(12, 30), T(13));
        Assert.Equal(70, pico);
    }
}