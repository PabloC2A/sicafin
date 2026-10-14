using SICAFIN.Domain.Contabilidad.Eventos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Domain;

/// <summary>Periodo contable: año y mes válidos, qué fechas contiene, cierre y reapertura.</summary>
public sealed class PeriodoContableTests
{

    [Fact]
    public void Periodo_Crear_AnioMesInvalido_Lanza()
    {
        Assert.Contains("El año del período no es válido", Assert.Throws<DomainException>(() => PeriodoContable.Crear(1999, 5)).Message);
        Assert.Contains("El mes del período no es válido", Assert.Throws<DomainException>(() => PeriodoContable.Crear(2026, 0)).Message);
        Assert.Contains("El mes del período no es válido", Assert.Throws<DomainException>(() => PeriodoContable.Crear(2026, 13)).Message);
    }

    [Fact]
    public void Periodo_Contiene_FiltraPorAnioMes()
    {
        var p = PeriodoContable.Crear(2026, 2);
        Assert.True(p.Contiene(new DateOnly(2026, 2, 1)));
        Assert.True(p.Contiene(new DateOnly(2026, 2, 28)));
        Assert.False(p.Contiene(new DateOnly(2026, 3, 1)));
        Assert.False(p.Contiene(new DateOnly(2025, 2, 1)));
    }

    [Fact]
    public void Periodo_Cerrar_SinUsuario_Lanza()
    {
        var p = PeriodoContable.Crear(2026, 2);
        Assert.Contains("El usuario que cierra es obligatorio", Assert.Throws<DomainException>(() => p.Cerrar("  ")).Message);
    }

    [Fact]
    public void Periodo_Reabrir_OkLimpiaCierre()
    {
        var p = PeriodoContable.Crear(2026, 2);
        p.Cerrar("CONTADOR1");
        Assert.False(p.Abierto);

        p.Reabrir("CONTADOR1");

        Assert.True(p.Abierto);
        Assert.Null(p.FechaCierre);
        Assert.Null(p.CerradoPor);
    }

    [Fact]
    public void Periodo_Reabrir_AbiertoOSinUsuario_Lanza()
    {
        var abierto = PeriodoContable.Crear(2026, 2);
        Assert.Contains("ya está abierto", Assert.Throws<DomainException>(() => abierto.Reabrir("CONTADOR1")).Message);

        var cerrado = PeriodoContable.Crear(2026, 2);
        cerrado.Cerrar("CONTADOR1");
        Assert.Contains("El usuario que reabre es obligatorio", Assert.Throws<DomainException>(() => cerrado.Reabrir("  ")).Message);
    }

    [Fact]
    public void Periodo_CerrarDosVecesLanzaExcepcion()
    {
        var periodo = PeriodoContable.Crear(2025, 10);

        periodo.Cerrar("admin");

        Assert.False(periodo.Abierto);
        Assert.Contains("ya está cerrado", Assert.Throws<DomainException>(() => periodo.Cerrar("admin")).Message);
    }
}
