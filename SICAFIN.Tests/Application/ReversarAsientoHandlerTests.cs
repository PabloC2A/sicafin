using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Handlers;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Reverso de asientos: solo asientos manuales, asentados en la fecha operativa con la referencia al original y
/// bloqueados por el cierre contable o el período de esa fecha operativa, no por los del asiento original.
/// </summary>
public sealed class ReversarAsientoHandlerTests
{
    private static readonly DateOnly FechaDelAsiento = new(2025, 10, 10);
    private static readonly DateOnly FechaOperativa = new(2025, 10, 20);

    private sealed class Entorno
    {
        public IAsientoRepositorio Asientos { get; } = Substitute.For<IAsientoRepositorio>();
        public IPeriodoRepositorio Periodos { get; } = Substitute.For<IPeriodoRepositorio>();
        public ICierreContableRepositorio Cierres { get; } = Substitute.For<ICierreContableRepositorio>();
        public ISucursalRepositorio Sucursales { get; } = Substitute.For<ISucursalRepositorio>();
        public IUnitOfWork Uow { get; } = Substitute.For<IUnitOfWork>();
        public Sucursal Matriz { get; } = Sucursal.Crear("Matriz", "01");

        public IFechaOperativa Fecha { get; } = Substitute.For<IFechaOperativa>();

        public Entorno(bool periodoAbierto = true)
        {
            Asientos.SiguienteNumeroAsync(Arg.Any<CancellationToken>()).Returns(2);
            Fecha.Hoy.Returns(FechaOperativa);

            var periodo = PeriodoContable.Crear(2025, 10);
            if (!periodoAbierto)
                periodo.Cerrar("admin");
            Periodos.ObtenerAsync(2025, 10, Arg.Any<CancellationToken>()).Returns(periodo);

            Sucursales.ObtenerTodasAsync(Arg.Any<CancellationToken>()).Returns(new List<Sucursal> { Matriz });
            Uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        }

        public ReversarAsientoHandler Handler() => new(Asientos, Periodos, Cierres, Sucursales, Uow, Fecha);

        public AsientoContable Publicado(string origen = AsientoContable.OrigenManual, Guid? agencia = null)
        {
            var asiento = AsientoContable.Crear(
                1, TipoAsiento.Diario, FechaDelAsiento, "Asiento", origen: origen, sucursalId: agencia);
            asiento.AgregarPartida("1.1.01.05.05", 100, 0);
            asiento.AgregarPartida("2.1.01.35.05", 0, 100);
            asiento.Publicar();
            Asientos.ObtenerPorIdAsync(asiento.Id, Arg.Any<CancellationToken>()).Returns(asiento);
            return asiento;
        }

        public void CerradoHasta(Guid agencia, DateOnly fecha) =>
            Cierres.UltimoCierreAsync(agencia, Arg.Any<CancellationToken>())
                .Returns(CierreContable.Crear(agencia, fecha, "admin"));
    }

    private static ReversarAsiento Comando(AsientoContable asiento) => new(asiento.Id, "Error de digitación", "contador");

    [Fact]
    public async Task Reversar_UnAsientoManual_SeAsientaEnLaFechaOperativaConLaReferenciaDelOriginal()
    {
        var e = new Entorno();
        var asiento = e.Publicado(agencia: e.Matriz.Id);

        var r = await e.Handler().Handle(Comando(asiento), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(x => x.Mensaje)));
        Assert.True(asiento.EsReversado);
        await e.Asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a => a.EsReverso && a.Fecha == FechaOperativa && a.AsientoOrigenId == asiento.Id
                && a.SucursalId == e.Matriz.Id),
            Arg.Any<CancellationToken>());
        Assert.Equal(FechaDelAsiento, asiento.Fecha);
    }

    [Fact]
    public async Task Reversar_UnAsientoDeUnDiaYaCerrado_SeAceptaPorqueElReversoVaEnLaFechaOperativa()
    {
        // El cierre protege el libro de ese día: la corrección se asienta en el día abierto, no lo reabre.
        var e = new Entorno();
        var asiento = e.Publicado(agencia: e.Matriz.Id);
        e.CerradoHasta(e.Matriz.Id, FechaDelAsiento.AddDays(3));

        var r = await e.Handler().Handle(Comando(asiento), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(x => x.Mensaje)));
        Assert.True(asiento.EsReversado);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reversar_UnAsientoDeOperacion_SeRechazaPorSuOrigenAunqueSuFechaEsteCerrada(bool conCierre)
    {
        var e = new Entorno();
        var deposito = e.Publicado(origen: "DEAH", agencia: e.Matriz.Id);
        if (conCierre)
            e.CerradoHasta(e.Matriz.Id, FechaDelAsiento);

        var r = await e.Handler().Handle(Comando(deposito), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.Contains("DEAH", r.Errores[0].Mensaje);
        Assert.Contains("solo se reversan los asientos manuales", r.Errores[0].Mensaje);
        Assert.False(deposito.EsReversado);
        await e.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Reversar_UnAsientoYaReversadoEnUnaFechaCerrada_DiceQueYaEstaReversado()
    {
        var e = new Entorno();
        var asiento = e.Publicado(agencia: e.Matriz.Id);
        asiento.Reversar(2, "Primero", asiento.Fecha);
        e.CerradoHasta(e.Matriz.Id, FechaOperativa);

        var r = await e.Handler().Handle(Comando(asiento), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("ya ha sido reversado", r.Errores[0].Mensaje);
    }

    [Theory]
    [InlineData(0)]  // el cierre es de la fecha operativa: la fecha de cierre está incluida
    [InlineData(5)]  // el cierre es posterior
    public async Task Reversar_ConUnCierreIgualOPosteriorALaFechaOperativa_SeRechaza(int diasDespuesDeLaFechaOperativa)
    {
        var e = new Entorno();
        var asiento = e.Publicado(agencia: e.Matriz.Id);
        e.CerradoHasta(e.Matriz.Id, FechaOperativa.AddDays(diasDespuesDeLaFechaOperativa));

        var r = await e.Handler().Handle(Comando(asiento), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("bloqueada por el cierre contable", r.Errores[0].Mensaje);
        Assert.False(asiento.EsReversado);
        await e.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Reversar_ConUnCierreAnteriorALaFechaOperativa_SeAcepta()
    {
        var e = new Entorno();
        var asiento = e.Publicado(agencia: e.Matriz.Id);
        e.CerradoHasta(e.Matriz.Id, FechaOperativa.AddDays(-1));

        var r = await e.Handler().Handle(Comando(asiento), CancellationToken.None);

        Assert.True(r.EsExitoso);
    }

    [Fact]
    public async Task Reversar_UnAsientoSinAgencia_UsaElCierreDeLaMatriz()
    {
        // Los asientos anteriores al dato de agencia se registraron en la única oficina que había.
        var e = new Entorno();
        var antiguo = e.Publicado(agencia: null);
        e.CerradoHasta(e.Matriz.Id, FechaOperativa);

        var r = await e.Handler().Handle(Comando(antiguo), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("bloqueada por el cierre contable", r.Errores[0].Mensaje);
    }

    [Fact]
    public async Task Reversar_ElCierreDeOtraAgencia_NoBloquea()
    {
        var e = new Entorno();
        var asiento = e.Publicado(agencia: e.Matriz.Id);
        e.CerradoHasta(Guid.CreateVersion7(), FechaOperativa.AddDays(10));

        var r = await e.Handler().Handle(Comando(asiento), CancellationToken.None);

        Assert.True(r.EsExitoso);
    }

    [Fact]
    public async Task Reversar_ConElPeriodoDeLaFechaOperativaCerrado_SeRechaza()
    {
        var e = new Entorno(periodoAbierto: false);
        var asiento = e.Publicado(agencia: e.Matriz.Id);

        var r = await e.Handler().Handle(Comando(asiento), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("2025-10", r.Errores[0].Mensaje);
    }

    [Fact]
    public async Task Reversar_AsientoInexistente_NoEncontrado()
    {
        var e = new Entorno();

        var r = await e.Handler().Handle(
            new ReversarAsiento(Guid.CreateVersion7(), "Motivo", "contador"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task Reversar_ElReversoDeUnAsiento_SeAcepta()
    {
        var e = new Entorno();
        var asiento = e.Publicado(agencia: e.Matriz.Id);
        var reverso = asiento.Reversar(2, "Primero", asiento.Fecha);
        e.Asientos.ObtenerPorIdAsync(reverso.Id, Arg.Any<CancellationToken>()).Returns(reverso);

        var r = await e.Handler().Handle(
            new ReversarAsiento(reverso.Id, "El reverso fue un error", "contador"), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(x => x.Mensaje)));
        Assert.True(reverso.EsReversado);
    }
}
