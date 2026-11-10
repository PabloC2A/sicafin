using NSubstitute;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Aportes.Handlers;
using SICAFIN.Application.Aportes.Validadores;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

/// <summary>
/// El excedente de los aportes del socio pagado a su cuenta de ahorro: sin caja, un asiento (dividendos por pagar contra el
/// control del ahorro), solo a una cuenta del mismo socio, todo o nada.
/// </summary>
public sealed class PagarDividendoACuentaAhorroHandlerTests
{
    private static readonly DateOnly Hoy = new(2026, 10, 14);
    private const string Usuario = "CONTADOR1";
    private const string PorPagar = "2.5.90.90.30";

    private sealed class Mundo
    {
        public CuentaAporte Aporte { get; }
        public CuentaAhorro Ahorro { get; }
        public IAsientoRepositorio Asientos { get; } = ContabilidadPruebas.Asientos();
        public IUnitOfWork Uow { get; } = Substitute.For<IUnitOfWork>();
        public PagarDividendoACuentaAhorroHandler Handler { get; }

        public Mundo(bool mismoSocio = true, bool conExcedente = true, bool conActividad = true)
        {
            var socio = Guid.CreateVersion7();
            Aporte = CuentaAporte.Abrir("APO-01-000501", socio, Guid.CreateVersion7(), Guid.CreateVersion7(), 10m, Hoy);
            Aporte.Comprar(10, Usuario);
            if (conExcedente)
                Aporte.AcreditarDividendo(35.25m, Usuario, 2025, Hoy);

            Ahorro = CuentaAhorro.Abrir("AHO-01-000502", mismoSocio ? socio : Guid.CreateVersion7(),
                Guid.CreateVersion7(), Guid.CreateVersion7(), 2m, Hoy);

            var aportes = Substitute.For<ICuentaAporteRepositorio>();
            aportes.ObtenerPorIdAsync(Aporte.Id, Arg.Any<CancellationToken>()).Returns(Aporte);
            var ahorros = Substitute.For<ICuentaAhorroRepositorio>();
            ahorros.ObtenerPorIdAsync(Ahorro.Id, Arg.Any<CancellationToken>()).Returns(Ahorro);
            Uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
            var fecha = Substitute.For<IFechaOperativa>();
            fecha.Hoy.Returns(Hoy);
            var actividades = conActividad
                ? ContabilidadPruebas.Actividades(
                    MapeoActividadFinanciera.Crear(ActividadFinanciera.DividendosPorPagar, PorPagar))
                : ContabilidadPruebas.Actividades();

            Handler = new PagarDividendoACuentaAhorroHandler(aportes, ahorros, Asientos, ContabilidadPruebas.Plan(),
                ContabilidadPruebas.Periodos(), ContabilidadPruebas.RolesDeAhorroCompletos(), actividades,
                Substitute.For<ICierreContableRepositorio>(), Uow, fecha);
        }

        public Task<Resultado<decimal>> Pagar() =>
            Handler.Handle(new PagarDividendoACuentaAhorro(Aporte.Id, Ahorro.Id, Usuario), CancellationToken.None);
    }

    private static string Mensajes<T>(Resultado<T> r) => string.Join(" | ", r.Errores.Select(e => e.Mensaje));

    [Fact]
    public async Task Pagar_AcreditaElExcedenteALaLibreta_YLoSacaDeLosPorPagarDeLosAportes()
    {
        var m = new Mundo();

        var r = await m.Pagar();

        Assert.True(r.EsExitoso, Mensajes(r));
        Assert.Equal(35.25m, r.Valor);
        Assert.Equal(35.25m, m.Ahorro.Saldo);
        Assert.Equal(0m, m.Aporte.ExcedentePorPagar);
        Assert.Contains(m.Ahorro.Movimientos, x => x.Tipo == TipoMovimientoAhorro.Dividendo && x.Monto == 35.25m);
        await m.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Pagar_AsientaLosDividendosPorPagarContraElControlDelAhorro()
    {
        var m = new Mundo();

        await m.Pagar();

        var asiento = m.Asientos.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(IAsientoRepositorio.AgregarAsync))
            .Select(c => (AsientoContable)c.GetArguments()[0]!)
            .Single();
        Assert.Equal("AHORRO_DIVIDENDO", asiento.Origen);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == PorPagar && p.Debe == 35.25m);
        Assert.Contains(asiento.Partidas, p => p.CuentaCodigo == "2.1.01.35.05" && p.Haber == 35.25m);
    }

    [Fact]
    public async Task Pagar_ALaCuentaDeOtroSocio_SeRechaza()
    {
        var m = new Mundo(mismoSocio: false);

        var r = await m.Pagar();

        Assert.False(r.EsExitoso);
        Assert.Contains("mismo socio", Mensajes(r));
        Assert.Equal(35.25m, m.Aporte.ExcedentePorPagar);
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Pagar_SinExcedente_SeRechaza()
    {
        var m = new Mundo(conExcedente: false);

        var r = await m.Pagar();

        Assert.False(r.EsExitoso);
        Assert.Contains("no tiene excedentes por pagar", Mensajes(r));
    }

    [Fact]
    public async Task Pagar_SinLaActividadDeDividendosPorPagar_NoMueveNada()
    {
        var m = new Mundo(conActividad: false);

        var r = await m.Pagar();

        Assert.False(r.EsExitoso);
        Assert.Contains("DividendosPorPagar", Mensajes(r));
        Assert.Equal(35.25m, m.Aporte.ExcedentePorPagar);
        Assert.Equal(0m, m.Ahorro.Saldo);
    }

    [Fact]
    public async Task Pagar_ACuentaConCreditosBloqueados_SeRechazaYElExcedenteSigueSiendoDelSocio()
    {
        var m = new Mundo();
        m.Ahorro.Bloquear(AlcanceDeBloqueo.Creditos, "Orden judicial", "GERENTE1");

        var r = await m.Pagar();

        Assert.False(r.EsExitoso);
        Assert.Contains("créditos bloqueados", Mensajes(r));
        Assert.Equal(35.25m, m.Aporte.ExcedentePorPagar);
        await m.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Validador_ExigeLasDosCuentasYElUsuario()
    {
        var validador = new PagarDividendoACuentaAhorroValidator();

        Assert.True(validador.Validate(
            new PagarDividendoACuentaAhorro(Guid.CreateVersion7(), Guid.CreateVersion7(), Usuario)).IsValid);
        Assert.False(validador.Validate(
            new PagarDividendoACuentaAhorro(Guid.Empty, Guid.CreateVersion7(), Usuario)).IsValid);
        Assert.False(validador.Validate(
            new PagarDividendoACuentaAhorro(Guid.CreateVersion7(), Guid.Empty, Usuario)).IsValid);
        Assert.False(validador.Validate(
            new PagarDividendoACuentaAhorro(Guid.CreateVersion7(), Guid.CreateVersion7(), "")).IsValid);
    }
}
