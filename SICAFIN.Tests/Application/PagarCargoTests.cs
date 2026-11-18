using NSubstitute;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Regla de ventanilla: el efectivo exige turno abierto y lo mueve.
/// </summary>
public sealed class PagarCargoTests
{
    private static readonly Guid ClienteId = Guid.CreateVersion7();
    private static readonly Guid CargoId = Guid.CreateVersion7();
    private const string UsuarioId = "CAJERO1";

    private static CargoCliente CargoPendiente() =>
        CargoCliente.Aplicar(ClienteId, CargoId, "Inscripción", 5m, esMulta: false);

    private static MedioPago MedioEfectivo() =>
        MedioPago.Crear("Efectivo", esEfectivo: true, orden: 1);

    private static PagarCargoHandler Handler(
        ICargoClienteRepositorio cargos,
        IMedioPagoRepositorio medios,
        ITurnoCajaRepositorio turnos,
        IUnitOfWork uow,
        string? cuentaIngreso = "5.4.90.05.05",
        bool conFondoOrigen = true,
        IClienteRepositorio? clientes = null,
        ICierreContableRepositorio? cierres = null,
        IAsientoRepositorio? asientos = null)
    {
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 1, 7));
        var catalogo = Substitute.For<ICargoRepositorio>();
        catalogo.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(
            Cargo.Crear("Inscripción", 5m, AplicaCargoA.Cliente, MomentoCargo.Inscripcion,
                cuentaIngresoCodigo: cuentaIngreso));
        return new PagarCargoHandler(
            cargos, catalogo, medios, turnos,
            asientos ?? ContabilidadPruebas.Asientos(),
            ContabilidadPruebas.Plan(),
            ContabilidadPruebas.Periodos(),
            conFondoOrigen
                ? ContabilidadPruebas.Actividades(
                    MapeoActividadFinanciera.Crear(ActividadFinanciera.FondoOrigen, "1.1.01.05.05"))
                : ContabilidadPruebas.Actividades(),
            uow, fecha, clientes, cierres);
    }

    [Fact]
    public async Task Pagar_EfectivoSinTurno_Invalid()
    {
        var cargo = CargoPendiente();
        var cargos = Substitute.For<ICargoClienteRepositorio>();
        cargos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(cargo);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(MedioEfectivo());
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        var uow = Substitute.For<IUnitOfWork>();
        var handler = Handler(cargos, medios, turnos, uow);

        var resultado = await handler.Handle(
            new PagarCargo(cargo.Id, 5m, Guid.CreateVersion7(), UsuarioId), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("INVALID", resultado.Errores[0].Codigo);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Pagar_EfectivoConTurno_MueveCaja()
    {
        var cargo = CargoPendiente();
        var turno = TurnoCaja.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), 100m, UsuarioId);
        var cargos = Substitute.For<ICargoClienteRepositorio>();
        cargos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(cargo);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(MedioEfectivo());
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(turno);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var asientos = ContabilidadPruebas.Asientos();
        var handler = Handler(cargos, medios, turnos, uow, asientos: asientos);

        var resultado = await handler.Handle(
            new PagarCargo(cargo.Id, 5m, Guid.CreateVersion7(), UsuarioId, turno.Id), CancellationToken.None);

        Assert.True(resultado.EsExitoso, string.Join(" | ", resultado.Errores.Select(e => e.Mensaje)));
        Assert.Equal(EstadoCargoCliente.Pagado, cargo.Estado);
        Assert.Equal(105m, turno.SaldoSistema);
        await asientos.Received(1).AgregarAsync(
            Arg.Is<SICAFIN.Domain.Contabilidad.AsientoContable>(a =>
                a.Origen == "CARGO_CLIENTE_PAGO"
                && a.EstaBalanceado
                && a.TotalDebe == 5m
                && a.TotalHaber == 5m),
            Arg.Any<CancellationToken>());
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    private static (CargoCliente Cargo, MedioPago Medio, TurnoCaja Turno, IUnitOfWork Uow,
        ICargoClienteRepositorio Cargos, IMedioPagoRepositorio Medios, ITurnoCajaRepositorio Turnos) Escenario()
    {
        var cargo = CargoPendiente();
        var medio = MedioEfectivo();
        var turno = TurnoCaja.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), 100m, UsuarioId);
        var cargos = Substitute.For<ICargoClienteRepositorio>();
        cargos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(cargo);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(medio);
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(turno);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        return (cargo, medio, turno, uow, cargos, medios, turnos);
    }

    [Fact]
    public async Task Pagar_CargoSinCuentaDeIngreso_RechazaNombrandoElCargo_SinGuardar()
    {
        var e = Escenario();
        var handler = Handler(e.Cargos, e.Medios, e.Turnos, e.Uow, cuentaIngreso: null);

        var resultado = await handler.Handle(
            new PagarCargo(e.Cargo.Id, 5m, e.Medio.Id, UsuarioId, e.Turno.Id), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Contains("no tiene cuenta de ingreso", resultado.Errores[0].Mensaje);
        await e.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Pagar_SinFuenteDeFondosConfigurada_RechazaNombrandoLaActividad_SinGuardar()
    {
        var e = Escenario();
        var handler = Handler(e.Cargos, e.Medios, e.Turnos, e.Uow, conFondoOrigen: false);

        var resultado = await handler.Handle(
            new PagarCargo(e.Cargo.Id, 5m, e.Medio.Id, UsuarioId, e.Turno.Id), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Contains("FondoOrigen", resultado.Errores[0].Mensaje);
        await e.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Pagar_EnUnDiaCerradoContablementeParaLaAgenciaDelSocio_RechazaSinGuardar()
    {
        var e = Escenario();
        var sucursal = Guid.CreateVersion7();
        var cliente = Cliente.Crear("CLI-01-000001", "1101010104", TipoDocumento.Cedula, "Ana", "Prueba",
            sucursal, new DateOnly(2026, 1, 1), "T");
        var clientes = Substitute.For<IClienteRepositorio>();
        clientes.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(cliente);
        var cierres = Substitute.For<ICierreContableRepositorio>();
        cierres.UltimoCierreAsync(sucursal, Arg.Any<CancellationToken>())
            .Returns(CierreContable.Crear(sucursal, new DateOnly(2026, 1, 7), "CONTADOR"));
        var handler = Handler(e.Cargos, e.Medios, e.Turnos, e.Uow, clientes: clientes, cierres: cierres);

        var resultado = await handler.Handle(
            new PagarCargo(e.Cargo.Id, 5m, e.Medio.Id, UsuarioId, e.Turno.Id), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Contains("bloqueada por el cierre contable", resultado.Errores[0].Mensaje);
        await e.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Pagar_ConFuenteDeFondosYCuentaDeIngreso_Cobra()
    {
        var e = Escenario();
        var handler = Handler(e.Cargos, e.Medios, e.Turnos, e.Uow);

        var resultado = await handler.Handle(
            new PagarCargo(e.Cargo.Id, 5m, e.Medio.Id, UsuarioId, e.Turno.Id), CancellationToken.None);

        Assert.True(resultado.EsExitoso, string.Join(" | ", resultado.Errores.Select(x => x.Mensaje)));
        Assert.Equal(EstadoCargoCliente.Pagado, e.Cargo.Estado);
    }
}
