using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Handlers;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Tests.Application;

/// <summary>
/// El desembolso en efectivo sale de la ventanilla.
/// </summary>
public sealed class DesembolsarCreditoTests
{
    private const string UsuarioId = "CAJERO1";

    private static Credito CreditoAprobado()
    {
        var credito = Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 18m, 6m, 100m, 5000m, 24, requiereGarante: false,
            1200m, 12, new DateOnly(2026, 1, 5));
        credito.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        return credito;
    }

    [Fact]
    public async Task Desembolsar_Efectivo_MueveCaja()
    {
        var credito = CreditoAprobado();
        var turno = TurnoCaja.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), 5000m, UsuarioId);
        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(credito);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(MedioPago.Crear("Efectivo", esEfectivo: true, orden: 1));
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(turno);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 1, 7));
        var asientos = ContabilidadPruebas.Asientos();
        var handler = new DesembolsarCreditoHandler(
            creditos, medios, turnos,
            asientos,
            ContabilidadPruebas.Plan(),
            ContabilidadPruebas.Periodos(),
            ContabilidadPruebas.RolesDeCreditoCompletos(),
            uow, fecha);

        var resultado = await handler.Handle(
            new DesembolsarCredito(credito.Id, Guid.CreateVersion7(), UsuarioId, turno.Id), CancellationToken.None);

        Assert.True(resultado.EsExitoso, string.Join(" | ", resultado.Errores.Select(e => e.Mensaje)));
        Assert.Equal(EstadoCredito.Activo, credito.Estado);
        Assert.Equal(3800m, turno.SaldoSistema);
        await asientos.Received(1).AgregarAsync(
            Arg.Is<SICAFIN.Domain.Contabilidad.AsientoContable>(a =>
                a.Origen == "CREDITO_DESEMBOLSO"
                && a.EstaBalanceado
                && a.TotalDebe == 1200m
                && a.TotalHaber == 1200m),
            Arg.Any<CancellationToken>());
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Desembolsar_ProductoSinRolesDeCredito_RechazaNombrandoElRol_SinGuardar()
    {
        var credito = CreditoAprobado();
        var turno = TurnoCaja.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), 5000m, UsuarioId);
        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(credito);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(MedioPago.Crear("Efectivo", esEfectivo: true, orden: 1));
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(turno);
        var uow = Substitute.For<IUnitOfWork>();
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 1, 7));
        var asientos = ContabilidadPruebas.Asientos();
        var handler = new DesembolsarCreditoHandler(
            creditos, medios, turnos, asientos,
            ContabilidadPruebas.Plan(),
            ContabilidadPruebas.Periodos(),
            ContabilidadPruebas.MapeosRolCredito(), // el producto no tiene ningún rol
            uow, fecha);

        var resultado = await handler.Handle(
            new DesembolsarCredito(credito.Id, Guid.CreateVersion7(), UsuarioId, turno.Id), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Contains("El producto de crédito no tiene cuenta contable", resultado.Errores[0].Mensaje);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
        await asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Desembolsar_FechaBloqueadaPorCierreContable_RechazaYNoGuarda()
    {
        var credito = CreditoAprobado();
        var fechaDesembolso = new DateOnly(2026, 1, 7);
        var turno = TurnoCaja.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), 5000m, UsuarioId);
        var creditos = Substitute.For<ICreditoRepositorio>();
        creditos.ObtenerPorIdAsync(credito.Id, Arg.Any<CancellationToken>()).Returns(credito);
        var medios = Substitute.For<IMedioPagoRepositorio>();
        medios.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(MedioPago.Crear("Efectivo", esEfectivo: true, orden: 1));
        var turnos = Substitute.For<ITurnoCajaRepositorio>();
        turnos.ObtenerPorIdAsync(turno.Id, Arg.Any<CancellationToken>()).Returns(turno);
        var uow = Substitute.For<IUnitOfWork>();
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(fechaDesembolso);
        var cierres = Substitute.For<ICierreContableRepositorio>();
        cierres.UltimoCierreAsync(credito.SucursalId, Arg.Any<CancellationToken>())
            .Returns(CierreContable.Crear(credito.SucursalId, fechaDesembolso, "CONTADOR1"));

        var handler = new DesembolsarCreditoHandler(
            creditos, medios, turnos, ContabilidadPruebas.Asientos(), ContabilidadPruebas.Plan(),
            ContabilidadPruebas.Periodos(), ContabilidadPruebas.RolesDeCreditoCompletos(), uow, fecha, cierres);

        var resultado = await handler.Handle(
            new DesembolsarCredito(credito.Id, Guid.CreateVersion7(), UsuarioId, turno.Id), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Contains("bloqueada por el cierre contable", resultado.Errores[0].Mensaje);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }
}
