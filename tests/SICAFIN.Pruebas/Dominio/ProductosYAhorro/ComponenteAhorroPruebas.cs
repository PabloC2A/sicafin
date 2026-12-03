using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ProductosYAhorro;

namespace SICAFIN.Pruebas.Dominio.ProductosYAhorro;

[Trait("Historia", "SCRUM-38")]
public sealed class ComponenteAhorroPruebas
{
    private static readonly DateOnly FechaInicio = new(2026, 11, 1);

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-5")]
    public void Crear_SaldoMinimoYAportePeriodicoNuloEnVista_CumpleDec99()
    {
        var resultado = ComponenteAhorro.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "AHORRO_VISTA",
            activo: true,
            retirable: true,
            saldoMinimo: Dinero.DeCentavos(500),
            aportePeriodico: null,
            periodicidad: null,
            resolucionId: Guid.CreateVersion7());

        Assert.True(resultado.EsExito);
        Assert.Equal(500L, resultado.Valor.SaldoMinimo.Centavos);
        Assert.Null(resultado.Valor.AportePeriodico);
        Assert.Null(resultado.Valor.Periodicidad);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-5")]
    public void Crear_AporteSinPeriodicidadOSaldoMinimoNegativo_Rechaza()
    {
        var saldoNegativo = ComponenteAhorro.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "AHORRO_VISTA",
            true,
            true,
            Dinero.DeCentavos(-1),
            null,
            null,
            Guid.CreateVersion7());
        Assert.True(saldoNegativo.EsFallo);
        Assert.Equal("E-AHO-SALDO-MINIMO", saldoNegativo.Error.Codigo);

        var periodicidadIncoherente = ComponenteAhorro.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "AHORRO_VISTA",
            true,
            true,
            Dinero.Cero,
            Dinero.DeCentavos(1000),
            null,
            Guid.CreateVersion7());
        Assert.True(periodicidadIncoherente.EsFallo);
        Assert.Equal("E-AHO-APORTE-PERIODICO", periodicidadIncoherente.Error.Codigo);

        var soloPeriodicidad = ComponenteAhorro.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "AHORRO_VISTA",
            true,
            true,
            Dinero.Cero,
            null,
            "MENSUAL",
            Guid.CreateVersion7());
        Assert.True(soloPeriodicidad.EsFallo);
        Assert.Equal("E-AHO-APORTE-PERIODICO", soloPeriodicidad.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-6")]
    public void Crear_FondoSolidarioYEncajeObligatorio_Rechaza()
    {
        var fondoSolidario = ComponenteAhorro.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "FONDO_SOLIDARIO",
            true,
            true,
            Dinero.Cero,
            null,
            null,
            Guid.CreateVersion7());
        Assert.True(fondoSolidario.EsFallo);
        Assert.Equal("E-AHO-FUERA-ALCANCE", fondoSolidario.Error.Codigo);

        var encaje = ComponenteAhorro.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "ENCAJE",
            true,
            false,
            Dinero.Cero,
            null,
            null,
            Guid.CreateVersion7());
        Assert.True(encaje.EsFallo);
        Assert.Equal("E-AHO-COMPONENTE-INVALIDO", encaje.Error.Codigo);

        var obligatorio = ComponenteAhorro.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "OBLIGATORIO",
            true,
            false,
            Dinero.Cero,
            null,
            null,
            Guid.CreateVersion7());
        Assert.True(obligatorio.EsFallo);
        Assert.Equal("E-AHO-COMPONENTE-INVALIDO", obligatorio.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-5")]
    public void FijarTasa_PermiteCeroCierraAnteriorYRechazaSolape()
    {
        var componente = ComponenteAhorro.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "AHORRO_VISTA",
            true,
            true,
            Dinero.DeCentavos(500),
            null,
            null,
            Guid.CreateVersion7()).Valor;

        var tasaNegativa = componente.FijarTasa(Guid.CreateVersion7(), Tasa.DeMillonesimas(-1), FechaInicio, Guid.CreateVersion7());
        Assert.True(tasaNegativa.EsFallo);
        Assert.Equal("E-AHO-TASA-INVALIDA", tasaNegativa.Error.Codigo);

        // Libre contratación >= 0 (tasa cero admitida por DEC-99).
        var primera = componente.FijarTasa(Guid.CreateVersion7(), Tasa.Cero, FechaInicio, Guid.CreateVersion7());
        Assert.True(primera.EsExito);
        Assert.Null(primera.Valor.TasaAnteriorCerrada);
        Assert.Equal(0L, primera.Valor.NuevaTasa.TasaNominalAnual.Millonesimas);

        // Solape con misma fecha o anterior debe rechazarse.
        var solape = componente.FijarTasa(Guid.CreateVersion7(), Tasa.DePorcentaje(2m), FechaInicio, Guid.CreateVersion7());
        Assert.True(solape.EsFallo);
        Assert.Equal(CodigosError.Dat006, solape.Error.Codigo);

        // Nueva tasa posterior cierra la anterior el día previo.
        var fechaCambio = FechaInicio.AddDays(30);
        var segunda = componente.FijarTasa(Guid.CreateVersion7(), Tasa.DePorcentaje(3.5m), fechaCambio, Guid.CreateVersion7());
        Assert.True(segunda.EsExito);
        Assert.NotNull(segunda.Valor.TasaAnteriorCerrada);
        Assert.Equal(fechaCambio.AddDays(-1), segunda.Valor.TasaAnteriorCerrada!.VigenteHasta);
        Assert.Equal(0L, componente.TasaVigente(FechaInicio.AddDays(5))!.TasaNominalAnual.Millonesimas);
        Assert.Equal(35_000L, componente.TasaVigente(fechaCambio)!.TasaNominalAnual.Millonesimas);
    }
}
