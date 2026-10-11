using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Domain;

public sealed class CalendarioLaboralTests
{
    [Fact]
    public void CrearCalendario_SinDias_Lanza()
    {
        Assert.Contains("El calendario debe tener al menos un día laborable", Assert.Throws<DomainException>(() =>
            CalendarioLaboral.Crear(false, false, false, false, false, false, false)).Message);
    }

    [Fact]
    public void Calendario_PorDefecto_LunVie()
    {
        var calendario = CalendarioLaboral.Crear();
        Assert.True(calendario.EsLaborable(DayOfWeek.Monday));
        Assert.True(calendario.EsLaborable(DayOfWeek.Friday));
        Assert.False(calendario.EsLaborable(DayOfWeek.Saturday));
        Assert.True(calendario.TrasladaVencimiento);
    }

    [Fact]
    public void Calendario_EsInhabil_ConsideraFeriado()
    {
        var calendario = CalendarioLaboral.Crear();
        var lunes = new DateOnly(2026, 2, 9);
        var feriado = Feriado.Crear("Carnaval", lunes, lunes);

        Assert.False(calendario.EsInhabil(lunes));
        Assert.True(calendario.EsInhabil(lunes, [feriado]));
        Assert.True(calendario.EsInhabil(new DateOnly(2026, 2, 8)));
    }
}
