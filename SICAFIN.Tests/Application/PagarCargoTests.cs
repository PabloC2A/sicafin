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
        IUnitOfWork uow)
    {
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 1, 7));
        return new PagarCargoHandler(
            cargos, medios, turnos,
            ContabilidadPruebas.Asientos(),
            ContabilidadPruebas.Plan(),
            ContabilidadPruebas.Periodos(),
            ContabilidadPruebas.Mapeos(),
            uow, fecha);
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
        var handler = Handler(cargos, medios, turnos, uow);

        var resultado = await handler.Handle(
            new PagarCargo(cargo.Id, 5m, Guid.CreateVersion7(), UsuarioId, turno.Id), CancellationToken.None);

        Assert.True(resultado.EsExitoso, string.Join(" | ", resultado.Errores.Select(e => e.Mensaje)));
        Assert.Equal(EstadoCargoCliente.Pagado, cargo.Estado);
        Assert.Equal(105m, turno.SaldoSistema);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }
}
