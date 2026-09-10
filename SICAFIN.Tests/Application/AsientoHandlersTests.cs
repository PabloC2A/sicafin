using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Contabilidad.Handlers;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

public class AsientoHandlersTests
{
    private static CuentaContable Cuenta(string codigo) =>
        CuentaContable.Crear(codigo, "Prueba", true);

    private static (IAsientoRepositorio Asientos, ICuentaContableRepositorio Cuentas, IPeriodoRepositorio Periodos, IUnitOfWork Uow)
        Mocks(bool periodoAbierto = true, bool cuentaExiste = true)
    {
        var asientos = Substitute.For<IAsientoRepositorio>();
        asientos.SiguienteNumeroAsync(Arg.Any<CancellationToken>()).Returns(1);

        var cuentas = Substitute.For<ICuentaContableRepositorio>();
        cuentas.ObtenerPorCodigoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => cuentaExiste ? Cuenta(call.Arg<string>()) : null);

        var periodo = PeriodoContable.Crear(2025, 10);
        if (!periodoAbierto)
            periodo.Cerrar("admin");

        var periodos = Substitute.For<IPeriodoRepositorio>();
        periodos.ObtenerAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(periodo);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);

        return (asientos, cuentas, periodos, uow);
    }

    private static RegistrarAsientoManual Comando() => new(
        "Ingresos",
        new DateOnly(2025, 10, 26),
        "Depósito de prueba",
        null,
        "cajero1",
        [
            new PartidaDto("1.1.01.05.05", 100, 0),
            new PartidaDto("2.1.01.35.05", 0, 100)
        ]);

    [Fact]
    public async Task RegistrarAsiento_Balanceado_PublicaYRetornaNumero()
    {
        var (asientos, cuentas, periodos, uow) = Mocks();
        var fecha = Substitute.For<IFechaOperativa>();
        var handler = new RegistrarAsientoManualHandler(asientos, cuentas, periodos, uow, fecha);

        var resultado = await handler.Handle(Comando(), CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(1, resultado.Valor);
        await asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a => a.Estado == EstadoAsiento.Publicado),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegistrarAsiento_PeriodoCerrado_BusinessRule()
    {
        var (asientos, cuentas, periodos, uow) = Mocks(periodoAbierto: false);
        var fecha = Substitute.For<IFechaOperativa>();
        var handler = new RegistrarAsientoManualHandler(asientos, cuentas, periodos, uow, fecha);

        var resultado = await handler.Handle(Comando(), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("BUSINESS_RULE", resultado.Errores[0].Codigo);
        await asientos.DidNotReceive().AgregarAsync(
            Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegistrarAsiento_CuentaInexistente_Invalid()
    {
        var (asientos, cuentas, periodos, uow) = Mocks(cuentaExiste: false);
        var fecha = Substitute.For<IFechaOperativa>();
        var handler = new RegistrarAsientoManualHandler(asientos, cuentas, periodos, uow, fecha);

        var resultado = await handler.Handle(Comando(), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("INVALID", resultado.Errores[0].Codigo);
    }

    [Fact]
    public async Task ConsultarLibro_TraeAsientoIdParaReverso()
    {
        var asiento = AsientoContable.Crear(7, TipoAsiento.Diario, new DateOnly(2025, 10, 5), "Prueba");
        asiento.AgregarPartida("1.1.01.05.05", 100, 0);
        asiento.AgregarPartida("2.1.01.35.05", 0, 100);
        asiento.Publicar();

        var asientos = Substitute.For<IAsientoRepositorio>();
        asientos.ListarPublicadosAsync(Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(new List<AsientoContable> { asiento });
        var cuentas = Substitute.For<ICuentaContableRepositorio>();
        cuentas.ListarAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new List<CuentaContable>
            {
                Cuenta("1.1.01.05.05"),
                Cuenta("2.1.01.35.05")
            });
        var handler = new ConsultarLibroDiarioHandler(asientos, cuentas);

        var r = await handler.Handle(
            new ConsultarLibroDiario(new DateOnly(2025, 10, 1), new DateOnly(2025, 10, 31)),
            CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(2, r.Valor.Count);
        Assert.All(r.Valor, l => Assert.Equal(asiento.Id, l.AsientoId));
    }
}
