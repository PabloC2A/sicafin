using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Nivel 1: feriados (m_holiday).
/// </summary>
public sealed class FeriadoTests
{
    [Fact]
    public void Crear_RangoInvertido_Lanza()
    {
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            Feriado.Crear("Test", new DateOnly(2026, 1, 2), new DateOnly(2026, 1, 1)));
    }

    [Fact]
    public void Crear_TrasladoAnteriorAlFin_Lanza()
    {
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            Feriado.Crear("Test", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 2), new DateOnly(2026, 1, 2)));
    }

    [Fact]
    public void Contiene_RespetaRangoYEstado()
    {
        var feriado = Feriado.Crear("Navidad 2026", new DateOnly(2026, 12, 25), new DateOnly(2026, 12, 26));

        Assert.True(feriado.Contiene(new DateOnly(2026, 12, 25)));
        Assert.False(feriado.Contiene(new DateOnly(2026, 12, 27)));

        feriado.Desactivar();
        Assert.False(feriado.Contiene(new DateOnly(2026, 12, 25)));
    }
}
