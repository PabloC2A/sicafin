using NSubstitute;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Handlers;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

/// <summary>
/// El turno de caja es de quien lo abrió: la ventanilla y los movimientos de caja
/// rechazan el turno de otro cajero, y la UI obtiene solo el turno propio.
/// </summary>
public sealed class TurnoDelOperadorTests
{
    [Fact]
    public async Task CerrarTurnoAjeno_NoModificaEstadoNiSaldo()
    {
        var turno = TurnoDe(OtroCajero);
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ObtenerPorIdAsync(turno.Id, Arg.Any<CancellationToken>()).Returns(turno);
        var uow = Substitute.For<IUnitOfWork>();
        var r = await new CerrarTurnoHandler(turnos, uow, Substitute.For<IFechaOperativa>())
            .Handle(new CerrarTurno(turno.Id, 100m, Cajero), CancellationToken.None);
        Assert.Contains(r.Errores, e => e.Codigo == "FORBIDDEN");
        Assert.True(turno.EstaAbierto);
        Assert.Equal(100m, turno.SaldoSistema);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }
    [Fact]
    public async Task TurnoAbiertoPorSupervisor_ExponeOperadorAsignadoEnConsulta()
    {
        var turno = TurnoCaja.Abrir(Guid.NewGuid(), Guid.NewGuid(), 100m, "supervisor", operadorUsuario: Cajero);
        var repositorio = Substitute.For<ITurnoCajaRepositorio>();
        repositorio.ListarAsync(null, true, Arg.Any<CancellationToken>()).Returns([turno]);
        var resultado = await new ObtenerTurnoDelOperadorHandler(repositorio, Sesion(Cajero))
            .Handle(new ObtenerTurnoDelOperador(), CancellationToken.None);
        Assert.True(resultado.EsExitoso);
        Assert.Equal(Cajero, resultado.Valor!.OperadorUsuario);
        Assert.Equal("supervisor", resultado.Valor.AbiertoPor);
    }
    private const string Cajero = "CAJERO1";
    private const string OtroCajero = "CAJERO2";

    private static TurnoCaja TurnoDe(string usuario) =>
        TurnoCaja.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), 100m, usuario);

    private static IUsuarioActual Sesion(string codigo)
    {
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.Autenticado.Returns(true);
        usuario.Codigo.Returns(codigo);
        return usuario;
    }

    [Theory]
    [InlineData("CAJERO1", true)]
    [InlineData(" cajero1 ", true)]
    [InlineData("CAJERO2", false)]
    public void PerteneceA_ComparaConQuienAbrioElTurno(string usuario, bool esperado)
    {
        Assert.Equal(esperado, TurnoDe(Cajero).PerteneceA(usuario));
    }

    [Fact]
    public async Task Ventanilla_EfectivoConTurnoDeOtroCajero_ForbiddenYNoMueveCaja()
    {
        var cargo = CargoCliente.Aplicar(Guid.CreateVersion7(), Guid.CreateVersion7(), "Inscripción", 5m, esMulta: false);
        var turno = TurnoDe(OtroCajero);
        var cargos = Substitute.For<ICargoClienteRepositorio>();
        cargos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(cargo);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(MedioPago.Crear("Efectivo", esEfectivo: true, orden: 1));
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(turno);
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new PagarCargoHandler(
            cargos, Substitute.For<ICargoRepositorio>(), medios, turnos,
            Substitute.For<IAsientoRepositorio>(),
            Substitute.For<ICuentaContableRepositorio>(),
            Substitute.For<IPeriodoRepositorio>(),
            Substitute.For<IMapeoActividadFinancieraRepositorio>(),
            uow, Substitute.For<IFechaOperativa>());

        var resultado = await handler.Handle(
            new PagarCargo(cargo.Id, 5m, Guid.CreateVersion7(), Cajero, turno.Id), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("FORBIDDEN", resultado.Errores[0].Codigo);
        Assert.Equal(100m, turno.SaldoSistema);
        Assert.Equal(EstadoCargoCliente.Pendiente, cargo.Estado);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegistrarMovimiento_EnTurnoDeOtroCajero_Forbidden()
    {
        var turno = TurnoDe(OtroCajero);
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(turno);
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new RegistrarMovimientoTurnoHandler(turnos, uow, Substitute.For<IFechaOperativa>());

        var resultado = await handler.Handle(
            new RegistrarMovimientoTurno(turno.Id, "Salida", 50m, Cajero), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("FORBIDDEN", resultado.Errores[0].Codigo);
        Assert.Equal(100m, turno.SaldoSistema);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegistrarMovimiento_EnTurnoPropio_Registra()
    {
        var turno = TurnoDe(Cajero);
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(turno);
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new RegistrarMovimientoTurnoHandler(turnos, uow, Substitute.For<IFechaOperativa>());

        var resultado = await handler.Handle(
            new RegistrarMovimientoTurno(turno.Id, "Entrada", 50m, Cajero), CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(150m, turno.SaldoSistema);
    }

    [Fact]
    public async Task ObtenerTurnoDelOperador_DevuelveSoloElTurnoPropio()
    {
        var ajeno = TurnoDe(OtroCajero);
        var propio = TurnoDe(Cajero);
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ListarAsync(null, true, Arg.Any<CancellationToken>()).Returns([ajeno, propio]);
        var handler = new ObtenerTurnoDelOperadorHandler(turnos, Sesion(Cajero));

        var resultado = await handler.Handle(new ObtenerTurnoDelOperador(), CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(propio.Id, resultado.Valor?.Id);
        Assert.True(resultado.Valor?.EstaAbierto);
    }

    [Fact]
    public async Task ObtenerTurnoDelOperador_SoloHayTurnosAjenos_DevuelveNull()
    {
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ListarAsync(null, true, Arg.Any<CancellationToken>()).Returns([TurnoDe(OtroCajero)]);
        var handler = new ObtenerTurnoDelOperadorHandler(turnos, Sesion(Cajero));

        var resultado = await handler.Handle(new ObtenerTurnoDelOperador(), CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.Null(resultado.Valor);
    }
}
