using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Nivel 0 restante: moneda, fondo, impuestos, mora SEPS, calendario,
/// servicios externos, procesos y resumen anual.
/// </summary>
public sealed class Nivel0Tests
{
    [Fact]
    public void CrearMoneda_CodigoCorto_Lanza()
    {
        Assert.Throws<DomainException>(() => Moneda.Crear("US", "Dólar"));
    }

    [Fact]
    public void CrearMoneda_Ok()
    {
        var moneda = Moneda.Crear("usd", "Dólar de EE.UU.");
        Assert.Equal("USD", moneda.Codigo);
        Assert.Equal(2, moneda.Decimales);
        Assert.True(moneda.Activa);
    }

    [Fact]
    public void CrearFondo_NombreVacio_Lanza()
    {
        Assert.Throws<DomainException>(() => Fondo.Crear("  "));
    }

    [Fact]
    public void GrupoImpuesto_TramoTraslapado_Lanza()
    {
        var grupo = GrupoImpuesto.Crear("IVA", "Impuesto al valor agregado");
        grupo.AgregarTramo("IVA 12%", 12m, new DateOnly(2023, 1, 1), new DateOnly(2024, 3, 31), "1.1.01.05.05", "2.5.05.05");

        Assert.Throws<DomainException>(() =>
            grupo.AgregarTramo("IVA 15%", 15m, new DateOnly(2024, 1, 1), null, "1.1.01.05.05", "2.5.05.05"));
    }

    [Fact]
    public void GrupoImpuesto_TasaEn_DevuelveTramoVigente()
    {
        var grupo = GrupoImpuesto.Crear("IVA");
        grupo.AgregarTramo("IVA 12%", 12m, new DateOnly(2023, 1, 1), new DateOnly(2024, 3, 31), "1.1.01.05.05", "2.5.05.05");
        grupo.AgregarTramo("IVA 15%", 15m, new DateOnly(2024, 4, 1), null, "1.1.01.05.05", "2.5.05.05");

        Assert.Equal(12m, grupo.TasaEn(new DateOnly(2024, 3, 31)));
        Assert.Equal(15m, grupo.TasaEn(new DateOnly(2024, 4, 1)));
        Assert.Null(grupo.TasaEn(new DateOnly(2022, 6, 1)));

        var tramo = grupo.TramoEn(new DateOnly(2024, 5, 1));
        Assert.NotNull(tramo);
        Assert.Equal("2.5.05.05", tramo.CuentaHaberCodigo);
    }

    [Fact]
    public void GrupoImpuesto_TramoConCuentaInvalida_Lanza()
    {
        var grupo = GrupoImpuesto.Crear("IVA");

        Assert.Throws<DomainException>(() =>
            grupo.AgregarTramo("IVA 15%", 15m, new DateOnly(2024, 4, 1), null, "CAJA", "2.5.05.05"));
    }

    [Fact]
    public void CrearRangoMora_DesdeMayorQueHasta_Lanza()
    {
        Assert.Throws<DomainException>(() =>
            RangoMora.Crear("A2", "De 1 a 15", 15, 1, 2m, Guid.CreateVersion7()));
    }

    [Fact]
    public void RangoMora_Cubre_DiasDelPeldano()
    {
        var rango = RangoMora.Crear("A2", "De 1 a 15 días", 1, 15, 2m, Guid.CreateVersion7());
        Assert.True(rango.Cubre(10));
        Assert.False(rango.Cubre(16));

        var castigada = RangoMora.Crear("E", "Castigada", null, null, 100m, Guid.CreateVersion7());
        Assert.False(castigada.Cubre(500));
    }

    [Fact]
    public void CrearCalendario_SinDias_Lanza()
    {
        Assert.Throws<DomainException>(() =>
            CalendarioLaboral.Crear(false, false, false, false, false, false, false));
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
    public void CrearServicioExterno_SinEndpoint_Lanza()
    {
        Assert.Throws<DomainException>(() =>
            ServicioExterno.Crear("SMS-CLARO", TipoServicioExterno.Mensajeria, "  "));
    }

    [Fact]
    public void CrearProceso_CronInvalido_Lanza()
    {
        Assert.Throws<DomainException>(() =>
            ProcesoProgramado.Crear("MORA-DIARIA", "22:00"));
    }

    [Fact]
    public void Proceso_RegistraCorrida()
    {
        var proceso = ProcesoProgramado.Crear("MORA-DIARIA", "0 22 * * *", "Mora cada noche");
        var fecha = DateTime.UtcNow;
        proceso.RegistrarCorrida(fecha);
        Assert.Equal(fecha, proceso.UltimaEjecucion);
    }

    [Fact]
    public void Ejecucion_FalloSinError_Lanza()
    {
        var ejecucion = EjecucionProceso.Iniciar(Guid.CreateVersion7());
        Assert.Throws<DomainException>(() => ejecucion.Finalizar(false));
    }

    [Fact]
    public void Ejecucion_FinalizarDosVeces_Lanza()
    {
        var ejecucion = EjecucionProceso.Iniciar(Guid.CreateVersion7());
        ejecucion.Finalizar(true);
        Assert.Equal(EstadoEjecucion.Ok, ejecucion.Estado);
        Assert.NotNull(ejecucion.Fin);
        Assert.Throws<DomainException>(() => ejecucion.Finalizar(true));
    }

    [Fact]
    public void CrearResumen_AnioInvalido_Lanza()
    {
        Assert.Throws<DomainException>(() =>
            ResumenAnual.Crear(1999, "2.1.01", "01", "USD", 100m, 40m));
    }

    [Fact]
    public void CrearResumen_SaldoEsDebeMenosHaber()
    {
        var resumen = ResumenAnual.Crear(2025, "2.1.01.35.05", "01", "USD", 120000m, 30000m);
        Assert.Equal(90000m, resumen.SaldoCierre);
    }
}
