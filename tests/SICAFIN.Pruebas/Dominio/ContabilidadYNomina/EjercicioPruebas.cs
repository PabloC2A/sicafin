using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ContabilidadYNomina;

namespace SICAFIN.Pruebas.Dominio.ContabilidadYNomina;

[Trait("Historia", "SCRUM-114")]
public sealed class EjercicioPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-114/CA-1")]
    public void Cerrar_ConPeriodoAbiertoOFaltante_RetornaCon015()
    {
        var ejercicio = Ejercicio.Crear(2026).Valor;
        var onceCerrados = Enumerable.Range(1, 11)
            .Select(m => CrearPeriodoCerrado(ejercicio, m))
            .ToArray();

        var faltante = ejercicio.Cerrar(onceCerrados);
        Assert.True(faltante.EsFallo);
        Assert.Equal(CodigosError.Con015, faltante.Error.Codigo);

        var abierto = ejercicio.AbrirPeriodo(12).Valor;
        var conAbierto = onceCerrados.Append(abierto).ToArray();
        var rechazoAbierto = ejercicio.Cerrar(conAbierto);
        Assert.True(rechazoAbierto.EsFallo);
        Assert.Equal(CodigosError.Con015, rechazoAbierto.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-114/CA-1")]
    [Trait("Criterio", "SCRUM-114/CA-2")]
    public void CerrarYAbrirSiguiente_ConDocePeriodosCerrados_GeneraAsientoCierreYAperturaCuadrados()
    {
        var ejercicio = Ejercicio.Crear(2026).Valor;
        var doceCerrados = Enumerable.Range(1, 12)
            .Select(m => CrearPeriodoCerrado(ejercicio, m))
            .ToArray();

        Assert.True(ejercicio.Cerrar(doceCerrados).EsExito);
        Assert.Equal(EstadoEjercicio.Cerrado, ejercicio.Estado);

        var siguienteRes = ejercicio.AbrirSiguiente();
        Assert.True(siguienteRes.EsExito);
        var (siguiente, enero) = siguienteRes.Valor;
        Assert.Equal(2027, siguiente.Anio);
        Assert.Equal(EstadoEjercicio.Abierto, siguiente.Estado);
        Assert.Equal(1, enero.Mes);
        Assert.Equal(EstadoPeriodoContable.Abierto, enero.Estado);

        var cuentaIngreso = Guid.CreateVersion7();
        var cuentaGasto = Guid.CreateVersion7();
        var cuentaReserva = Guid.CreateVersion7();
        var cuentaResultado = Guid.CreateVersion7();
        var cuentaAcumulada = Guid.CreateVersion7();

        var cierreAsientoRes = ejercicio.GenerarAsientoCierreResultados(
            "ASI-202701-000001",
            enero,
            new DateOnly(2027, 1, 1),
            [
                new SaldoCuentaResultado(cuentaIngreso, "510450", "A", Dinero.DeDolares(1200m)),
                new SaldoCuentaResultado(cuentaGasto, "450705", "D", Dinero.DeDolares(200m)),
            ],
            cuentaResultado,
            cuentaReserva,
            Dinero.DeDolares(300m),
            cuentaAcumulada);

        Assert.True(cierreAsientoRes.EsExito);
        var asientoCierre = cierreAsientoRes.Valor;
        Assert.True(asientoCierre.Cuadra);
        Assert.Equal(EstadoAsiento.Aprobado, asientoCierre.Estado);
        Assert.Equal(TipoAsiento.Cierre, asientoCierre.Tipo);
        Assert.Equal(120_000L, asientoCierre.TotalDebe.Centavos);
        Assert.Equal(120_000L, asientoCierre.TotalHaber.Centavos);

        var cuentaCaja = Guid.CreateVersion7();
        var aperturaAsientoRes = ejercicio.GenerarAsientoAperturaSiguiente(
            "ASI-202701-000002",
            enero,
            [
                new SaldoCuentaPatrimonial(cuentaCaja, "110110", "D", Dinero.DeDolares(1000m)),
                new SaldoCuentaPatrimonial(cuentaReserva, "330105", "A", Dinero.DeDolares(300m)),
                new SaldoCuentaPatrimonial(cuentaAcumulada, "3601", "A", Dinero.DeDolares(700m)),
            ]);

        Assert.True(aperturaAsientoRes.EsExito);
        Assert.True(aperturaAsientoRes.Valor.Cuadra);
        Assert.Equal(EstadoAsiento.Aprobado, aperturaAsientoRes.Valor.Estado);
    }

    private static PeriodoContable CrearPeriodoCerrado(Ejercicio ejercicio, int mes)
    {
        var p = ejercicio.AbrirPeriodo(mes).Valor;
        var res = p.Cerrar(
            Guid.CreateVersion7(),
            new DateTimeOffset(ejercicio.Anio, mes, 28, 20, 0, 0, TimeSpan.Zero),
            asientosEnBorrador: 0,
            integridadAprobada: true,
            auxiliaresCuadrados: true);
        Assert.True(res.EsExito);
        return p;
    }
}
