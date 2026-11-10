using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Cortes de los periodos de abono: el abono cae el día siguiente
/// al corte; de calendario, el último día del mes, del trimestre, del semestre o del año; de aniversario, el día antes del
/// aniversario de la apertura.
/// </summary>
public sealed class PeriodosDeAbonoTests
{
    private static readonly DateOnly Apertura = new(2025, 12, 1);

    [Theory]
    [InlineData(2026, 1, 15, 2026, 1, 31)]
    [InlineData(2026, 1, 31, 2026, 2, 28)]   // el último día ya corta: el periodo siguiente es el de febrero
    [InlineData(2028, 1, 31, 2028, 2, 29)]   // bisiesto
    [InlineData(2026, 2, 28, 2026, 3, 31)]
    public void Mensual_CierraElUltimoDiaDelMes(int y, int m, int d, int ey, int em, int ed) =>
        Assert.Equal(new DateOnly(ey, em, ed),
            PeriodosDeAbono.ProximoCorte(PeriodoAbono.Mensual, new DateOnly(y, m, d), Apertura));

    [Theory]
    [InlineData(2026, 1, 15, 2026, 3, 31)]
    [InlineData(2026, 3, 31, 2026, 6, 30)]
    [InlineData(2026, 4, 1, 2026, 6, 30)]
    [InlineData(2026, 12, 31, 2027, 3, 31)]
    public void Trimestral_CierraElFinDeTrimestreDeCalendario(int y, int m, int d, int ey, int em, int ed) =>
        Assert.Equal(new DateOnly(ey, em, ed),
            PeriodosDeAbono.ProximoCorte(PeriodoAbono.Trimestral, new DateOnly(y, m, d), Apertura));

    [Theory]
    [InlineData(2026, 1, 15, 2026, 6, 30)]
    [InlineData(2026, 6, 30, 2026, 12, 31)]
    [InlineData(2026, 7, 1, 2026, 12, 31)]
    public void Semestral_CierraElFinDeSemestreDeCalendario(int y, int m, int d, int ey, int em, int ed) =>
        Assert.Equal(new DateOnly(ey, em, ed),
            PeriodosDeAbono.ProximoCorte(PeriodoAbono.Semestral, new DateOnly(y, m, d), Apertura));

    [Theory]
    [InlineData(2026, 1, 15, 2026, 12, 31)]
    [InlineData(2026, 12, 31, 2027, 12, 31)]
    public void Anual_CierraElFinDeAnio(int y, int m, int d, int ey, int em, int ed) =>
        Assert.Equal(new DateOnly(ey, em, ed),
            PeriodosDeAbono.ProximoCorte(PeriodoAbono.Anual, new DateOnly(y, m, d), Apertura));

    [Fact]
    public void Diario_CadaDiaCorta() =>
        Assert.Equal(new DateOnly(2026, 1, 6), PeriodosDeAbono.ProximoCorte(PeriodoAbono.Diario, new DateOnly(2026, 1, 5), Apertura));

    [Theory]
    [InlineData(2026, 1, 15, 2026, 2, 14)]   // abre el 15: abona el 15 de febrero, corte el 14
    [InlineData(2026, 2, 14, 2026, 3, 14)]
    [InlineData(2026, 2, 13, 2026, 2, 14)]
    public void AniversarioMensual_CorteEsElDiaAntesDelAniversario(int y, int m, int d, int ey, int em, int ed) =>
        Assert.Equal(new DateOnly(ey, em, ed),
            PeriodosDeAbono.ProximoCorte(PeriodoAbono.AniversarioMensual, new DateOnly(y, m, d), new DateOnly(2026, 1, 15)));

    [Fact]
    public void AniversarioMensual_DiaQueNoExisteSeAjustaAlUltimoDelMes()
    {
        // Abre el 31: en febrero el aniversario es el 28 (corte el 27); en marzo vuelve al 31 (corte el 30).
        var apertura = new DateOnly(2026, 1, 31);
        Assert.Equal(new DateOnly(2026, 2, 27),
            PeriodosDeAbono.ProximoCorte(PeriodoAbono.AniversarioMensual, apertura, apertura));
        Assert.Equal(new DateOnly(2026, 3, 30),
            PeriodosDeAbono.ProximoCorte(PeriodoAbono.AniversarioMensual, new DateOnly(2026, 2, 27), apertura));
    }

    [Fact]
    public void AniversarioMensual_CuentaDesdeHaceAnios_SaltaElHistorialSinPerderElCorte()
    {
        // Abierta en enero de 2020: el siguiente corte después del 12 de octubre de 2026 es el 9 de noviembre.
        Assert.Equal(new DateOnly(2026, 11, 9),
            PeriodosDeAbono.ProximoCorte(PeriodoAbono.AniversarioMensual, new DateOnly(2026, 10, 12), new DateOnly(2020, 1, 10)));
    }

    [Fact]
    public void AniversarioTrimestral_CorteCadaTresMeses()
    {
        var apertura = new DateOnly(2026, 1, 15);
        Assert.Equal(new DateOnly(2026, 4, 14),
            PeriodosDeAbono.ProximoCorte(PeriodoAbono.AniversarioTrimestral, apertura, apertura));
        Assert.Equal(new DateOnly(2026, 7, 14),
            PeriodosDeAbono.ProximoCorte(PeriodoAbono.AniversarioTrimestral, new DateOnly(2026, 4, 14), apertura));
    }
}
